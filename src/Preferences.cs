using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;

[DataContract]
internal sealed class Route
{
    [DataMember] internal string Host;
    [DataMember] internal string Path;
    [DataMember] internal bool Exact;
    [DataMember] internal string Target;
    [DataMember] internal bool Private;

    internal string Address { get { return Host + (Path == "/" && !Exact ? "" : Path); } }
    internal string Label
    {
        get
        {
            if (Exact) return Strings.T("Страница  ·  ", "Page  ·  ") + Address;
            if (Path == "/") return Strings.T("Весь сайт  ·  ", "Site  ·  ") + Host;
            return Strings.T("Раздел  ·  ", "Section  ·  ") + Address;
        }
    }

    internal static string Authority(Uri uri)
    {
        string host = uri.IdnHost.ToLowerInvariant();
        if (uri.HostNameType == UriHostNameType.IPv6) host = "[" + host.Trim('[', ']') + "]";
        return host + (uri.IsDefaultPort ? "" : ":" + uri.Port);
    }

    internal static Route Create(Uri uri, string path, bool exact)
    {
        // Keep escaped separators and case. A branch matches the node itself and descendants.
        if (!exact)
        {
            path = path.TrimEnd('/');
            if (path.Length == 0) path = "/";
        }
        return new Route { Host = Authority(uri), Path = path, Exact = exact };
    }

    internal static Route Parse(string input, bool exact)
    {
        string address = input.Trim();
        if (!address.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
            !address.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
        {
            if (address.Contains("://")) return null;
            address = "https://" + address;
        }
        Uri uri;
        if (!LinkPicker.TryLink(new[] { address }, out uri) || uri.UserInfo.Length != 0 ||
            uri.Query.Length != 0 || uri.Fragment.Length != 0 || address.Contains("*")) return null;
        return Create(uri, uri.AbsolutePath, exact);
    }

    internal static IEnumerable<Route> Scopes(Uri uri)
    {
        if (uri.UserInfo.Length != 0) yield break;
        yield return Create(uri, "/", false);
        string path = uri.AbsolutePath;
        for (int i = 1; i <= path.Length; ++i)
        {
            if (i < path.Length && path[i] != '/') continue;
            if (path[i - 1] != '/') yield return Create(uri, path.Substring(0, i), false);
        }
        yield return Create(uri, path, true);
    }

    internal bool SameScope(Route other)
    {
        return Host == other.Host && Path == other.Path && Exact == other.Exact;
    }

    internal bool Matches(string host, string path)
    {
        return Host == host && (path == Path || (!Exact &&
            (Path == "/" || path.StartsWith(Path + "/", StringComparison.Ordinal))));
    }
}

[DataContract]
internal sealed class Entry
{
    [DataMember] internal string Id;
    [DataMember] internal string Alias;
    [DataMember] internal bool Hidden;
}

// Only bind saved identifiers to currently discovered choices. Never launch paths from JSON.
internal sealed class Destination
{
    internal Browser Browser;
    internal BrowserProfile Profile;
    internal Entry Entry;
    internal string Original { get { return Profile == null ? Browser.Name : Profile.Name; } }
    internal string Name { get { return String.IsNullOrEmpty(Entry.Alias) ? Original : Entry.Alias; } }
    internal bool Subtitle { get { return Browser.Profiles.Count > 1 || Name != Original; } }
    public string Title { get { return Subtitle ? Browser.Name + " · " + Name : Browser.Name; } }
    internal string Primary { get { return Subtitle ? Name : Browser.Name; } }

    internal BrowserProfile LaunchProfile(bool pinned)
    {
        return Browser.Profiles.Count > 1 || pinned ? Profile : null;
    }
}

[DataContract]
internal sealed class Preferences
{
    [DataMember] internal List<Entry> Entries = new List<Entry>();
    [DataMember] internal List<Route> Routes = new List<Route>();
    internal bool LoadFailed;
    private string snapshot;
    internal static string FilePath
    {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LinkPicker", "settings.json"); }
    }

    internal List<Destination> Choices(IEnumerable<Browser> browsers)
    {
        var result = new List<Destination>();
        foreach (Browser b in browsers)
        {
            foreach (BrowserProfile p in b.Profiles.DefaultIfEmpty())
            {
                string id = b.FileName + "|" + (p == null ? "" : p.Id);
                Entry entry = Entries.Find(x => String.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase)) ?? new Entry { Id = id };
                result.Add(new Destination { Browser = b, Profile = p, Entry = entry });
            }
        }
        return result.OrderBy(x => Entries.Contains(x.Entry) ? Entries.IndexOf(x.Entry) : Int32.MaxValue).ToList();
    }

    internal void SetOrder(IEnumerable<Destination> choices)
    {
        // Preserve preferences for temporarily uninstalled browsers.
        var order = choices.Select(x => x.Entry).ToList();
        Entries = order.Concat(Entries.Except(order)).ToList();
    }

    internal Route Match(Uri uri)
    {
        if (uri.UserInfo.Length != 0) return null;
        string host = Route.Authority(uri);
        return Routes.Where(r => r.Matches(host, uri.AbsolutePath))
            .OrderByDescending(r => r.Path.Length).ThenByDescending(r => r.Exact).FirstOrDefault();
    }

    internal static Destination Resolve(Route route, List<Destination> choices)
    {
        if (route == null) return null;
        return choices.Find(x => !x.Entry.Hidden && String.Equals(x.Entry.Id, route.Target, StringComparison.OrdinalIgnoreCase)
            && (!route.Private || x.Browser.PrivateSwitch != null));
    }

    internal void Put(Route route)
    {
        Routes.RemoveAll(r => r.SameScope(route));
        Routes.Add(route);
    }

    private string Encode()
    {
        using (var buffer = new MemoryStream())
        {
            new DataContractJsonSerializer(typeof(Preferences)).WriteObject(buffer, this);
            return Encoding.UTF8.GetString(buffer.ToArray());
        }
    }

    private static Preferences Decode(string json)
    {
        using (var buffer = new MemoryStream(Encoding.UTF8.GetBytes(json)))
            return (Preferences)new DataContractJsonSerializer(typeof(Preferences)).ReadObject(buffer);
    }

    internal Preferences Draft()
    {
        var copy = Decode(Encode());
        copy.snapshot = snapshot;
        copy.LoadFailed = LoadFailed;
        return copy;
    }

    internal static Preferences Load(string path)
    {
        try
        {
            if (!File.Exists(path)) return new Preferences();
            string json = File.ReadAllText(path);
            Preferences prefs = Decode(json);
            if (prefs == null || prefs.Entries == null || prefs.Routes == null ||
                prefs.Entries.Any(e => e == null || String.IsNullOrEmpty(e.Id)) ||
                prefs.Routes.Any(r => r == null || String.IsNullOrEmpty(r.Host) || String.IsNullOrEmpty(r.Path) ||
                    r.Path[0] != '/' || String.IsNullOrEmpty(r.Target))) throw new SerializationException();
            prefs.snapshot = json;
            return prefs;
        }
        catch (Exception) { return new Preferences { LoadFailed = true }; }
    }

    // Separate links can have separate picker processes. Do not overwrite a newer edit.
    internal void Save(string path)
    {
        if (LoadFailed) throw new InvalidDataException();
        using (var gate = new Mutex(false, @"Local\RedRatInHat.LinkPicker.Settings"))
        {
            try { if (!gate.WaitOne(2000)) throw new IOException(); }
            catch (AbandonedMutexException) { }
            try
            {
                if ((File.Exists(path) ? File.ReadAllText(path) : null) != snapshot) throw new InvalidOperationException();
                string json = Encode();
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    File.WriteAllText(temp, json, new UTF8Encoding(false));
                    if (File.Exists(path)) File.Replace(temp, path, null);
                    else File.Move(temp, path);
                    snapshot = json;
                }
                finally { if (File.Exists(temp)) File.Delete(temp); }
            }
            finally { gate.ReleaseMutex(); }
        }
    }
}
