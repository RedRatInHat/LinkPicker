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
    [DataMember(EmitDefaultValue=false)] internal bool Ask;
    [DataMember(EmitDefaultValue=false)] internal string Source;
    // A profile directory (such as "Default") is not a portable identity.
    [DataMember(EmitDefaultValue=false)] internal string PendingProfile;

    internal bool AllLinks { get { return Host == ""; } }
    internal string Address { get { return Host + (Path == "/" && !Exact ? "" : Path); } }
    // Keep an explicit HTTP :443 intact when a rule is edited without changing its address.
    internal string EditAddress { get { return Host.EndsWith(":443", StringComparison.Ordinal) ? "http://" + Address : Address; } }
    internal string DisplayAddress
    {
        get
        {
            if (AllLinks) return Strings.T("Все ссылки", "All links");
            Uri uri;
            if (!Uri.TryCreate("https://" + Address, UriKind.Absolute, out uri)) return Address;
            return Host + (Path == "/" && !Exact ? "" : uri.GetComponents(UriComponents.Path | UriComponents.KeepDelimiter, UriFormat.SafeUnescaped));
        }
    }
    internal string Label
    {
        get
        {
            if (AllLinks) return DisplayAddress;
            if (Exact) return Strings.T("Страница  ·  ", "Page  ·  ") + DisplayAddress;
            if (Path == "/") return Strings.T("Весь сайт  ·  ", "Site  ·  ") + Host;
            return Strings.T("Раздел  ·  ", "Section  ·  ") + DisplayAddress;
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
            int scheme = address.IndexOf("://", StringComparison.Ordinal);
            if (scheme >= 0 && scheme < address.IndexOf('/')) return null;
            address = "https://" + address;
        }
        Uri uri;
        if (!LinkPicker.TryLink(new[] { address }, out uri) || uri.UserInfo.Length != 0 ||
            uri.Query.Length != 0 || uri.Fragment.Length != 0 || uri.Host.Contains("*")) return null;
        return Create(uri, uri.AbsolutePath, exact);
    }

    internal static IEnumerable<Route> Scopes(Uri uri)
    {
        if (uri.IsFile || uri.UserInfo.Length != 0) yield break;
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
        return Host == other.Host && Path == other.Path && Exact == other.Exact &&
            String.Equals(Source, other.Source, StringComparison.OrdinalIgnoreCase);
    }

    internal bool Matches(string host, string path)
    {
        return AllLinks || Host == host && (path == Path || (!Exact &&
            (Path == "/" || path.StartsWith(Path + "/", StringComparison.Ordinal))));
    }
}

[DataContract]
internal sealed class Entry
{
    [DataMember] internal string Id;
    [DataMember] internal string Alias;
    [DataMember] internal bool Hidden;
    [DataMember(EmitDefaultValue=false)] internal string ProfileLabel;

    internal string ImportLabel
    {
        get { return (String.IsNullOrEmpty(Alias) ? "" : Alias + "  ·  ") + (ProfileLabel ?? Id); }
    }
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
    internal string LocalLabel
    {
        get
        {
            if (Profile == null) return Browser.Name;
            string label = Browser.Name + "  ·  " + Original;
            return Original.EndsWith(" · " + Profile.Id, StringComparison.OrdinalIgnoreCase) || Original == Profile.Id ?
                label : label + "  ·  " + Profile.Id;
        }
    }

    internal bool Contains(string query)
    {
        string labels = Browser.Name + " " + Original + " " + Name;
        return query.Split((char[])null, StringSplitOptions.RemoveEmptyEntries)
            .All(word => labels.IndexOf(word, StringComparison.CurrentCultureIgnoreCase) >= 0);
    }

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
    [DataMember(EmitDefaultValue=false)] internal bool NearCursor;
    [DataMember(EmitDefaultValue=false)] internal string Language;
    internal bool LoadFailed;
    private string snapshot;
    internal static string FilePath
    {
        get { return Path.Combine(Installation.AppData, Installation.Portable ? "portable.json" : "settings.json"); }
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
        var order = new List<Entry>();
        foreach (var choice in choices)
        {
            choice.Entry.ProfileLabel = choice.LocalLabel;
            order.Add(choice.Entry);
        }
        Entries = order.Concat(Entries.Except(order)).ToList();
    }

    internal Route Match(Uri uri, string source)
    {
        source = SourceApp.Normalize(source);
        // A blank source on a saved rule means any known app. A blank caller always asks.
        if (source == null || uri.IsFile || uri.UserInfo.Length != 0) return null;
        string host = Route.Authority(uri);
        return Routes.Where(r => (r.Source == null || String.Equals(source, r.Source, StringComparison.OrdinalIgnoreCase)) &&
                r.Matches(host, uri.AbsolutePath))
            .OrderByDescending(r => r.AllLinks ? 0 : r.Path.Length).ThenByDescending(r => r.Exact)
            .ThenByDescending(r => r.Source != null).FirstOrDefault();
    }

    internal static Destination Resolve(Route route, List<Destination> choices)
    {
        if (route == null || route.Ask || route.PendingProfile != null) return null;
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

    private static Preferences ParseSettings(string json)
    {
        Preferences data = Decode(json);
        if (data == null || data.Entries == null || data.Routes == null ||
            data.Entries.Any(e => e == null || String.IsNullOrWhiteSpace(e.Id) ||
                (e.Alias != null && (e.Alias.Length > 100 || e.Alias.Any(Char.IsControl)))) ||
            data.Entries.Select(e => e.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() != data.Entries.Count)
            throw new InvalidDataException();
        var scopes = new HashSet<Tuple<string,string,bool,string>>();
        foreach (Route rule in data.Routes)
        {
            if (rule == null || rule.Host == null || String.IsNullOrEmpty(rule.Path) || rule.Path[0] != '/' ||
                (rule.Ask ? rule.Target != null || rule.Private || rule.PendingProfile != null : String.IsNullOrWhiteSpace(rule.Target)) ||
                (rule.Source != null && SourceApp.Normalize(rule.Source) != rule.Source) ||
                !scopes.Add(Tuple.Create(rule.Host, rule.Path, rule.Exact, rule.Source))) throw new InvalidDataException();
            if (rule.AllLinks)
            {
                if (rule.Source == null || rule.Path != "/" || rule.Exact) throw new InvalidDataException();
            }
            else
            {
                Route parsed = Route.Parse(rule.EditAddress, rule.Exact);
                if (parsed == null || parsed.Host != rule.Host || parsed.Path != rule.Path)
                    throw new InvalidDataException();
            }
        }
        return data;
    }

    // Export the draft, never the active file. Browser registrations are machine-local.
    internal void Export(string path)
    {
        if (LoadFailed || String.Equals(Path.GetFullPath(path), FilePath, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException();
        string json = Encode();
        ParseSettings(json);
        WriteAtomic(path, json);
    }

    internal List<Entry> Import(string path)
    {
        if (new FileInfo(path).Length > 8 * 1024 * 1024) throw new InvalidDataException();
        return ImportJson(File.ReadAllText(path, new UTF8Encoding(false, true)));
    }

    internal List<Entry> ImportJson(string json)
    {
        var data = ParseSettings(json);
        var candidates = data.Entries.ToDictionary(e => e.Id, StringComparer.OrdinalIgnoreCase);
        foreach (var rule in data.Routes.Where(r => !r.Ask))
        {
            Entry entry;
            if (!candidates.TryGetValue(rule.Target, out entry))
            {
                entry = new Entry { Id = rule.Target, ProfileLabel = rule.PendingProfile };
                data.Entries.Add(entry);
                candidates.Add(entry.Id, entry);
            }
            if (rule.PendingProfile == null) rule.PendingProfile = entry.ImportLabel;
        }
        // Keep this draft's original snapshot for the concurrent-edit check at Save.
        Entries = new List<Entry>();
        Routes = data.Routes;
        NearCursor = data.NearCursor;
        return data.Entries;
    }

    // Remap in a single pass so swaps cannot cascade. Never apply aliases or
    // visibility to a local profile unless the user explicitly assigned it.
    internal void BindImported(List<Entry> candidates, Dictionary<Entry, Destination> selected)
    {
        var mapped = new Dictionary<string,Entry>(StringComparer.OrdinalIgnoreCase);
        var entries = new List<Entry>();
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var previous in candidates)
        {
            Destination local;
            if (!selected.TryGetValue(previous, out local)) continue;
            if (!used.Add(local.Entry.Id)) throw new InvalidDataException();
            var entry = new Entry { Id = local.Entry.Id, ProfileLabel = local.LocalLabel,
                Alias = previous.Alias, Hidden = previous.Hidden };
            entries.Add(entry);
            mapped.Add(previous.Id, entry);
        }
        var skipped = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rule in Routes.Where(r => r.PendingProfile != null))
        {
            Entry local;
            if (!mapped.TryGetValue(rule.Target, out local))
            {
                // A skipped profile's old path can now identify a different, mapped
                // destination. Keep the two separate on the next export/import.
                string key;
                if (!skipped.TryGetValue(rule.Target, out key))
                    skipped.Add(rule.Target, key = "unmatched:" + Guid.NewGuid().ToString("N"));
                rule.Target = key;
                continue;
            }
            rule.Target = local.Id;
            rule.PendingProfile = null;
        }
        Entries = entries;
    }

    internal void ApplyImport(Preferences reviewed)
    {
        Entries = reviewed.Entries;
        Routes = reviewed.Routes;
        NearCursor = reviewed.NearCursor;
    }

    internal static void WriteAtomic(string path, string json)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, json, new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    internal static Preferences Load(string path)
    {
        try
        {
            if (!File.Exists(path)) return new Preferences();
            string json = File.ReadAllText(path);
            Preferences prefs = ParseSettings(json);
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
                ParseSettings(json);
                WriteAtomic(path, json);
                snapshot = json;
            }
            finally { gate.ReleaseMutex(); }
        }
    }
}
