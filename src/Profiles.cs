using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

internal sealed class BrowserProfile
{
    internal string Id, Name;
    internal bool OperaSide, OperaMain;
}

internal static class ProfileReader
{
    // Only the profile index is deserialized, never a browser's history or login database.
    [DataContract] private sealed class State
    {
        [DataMember(Name = "profile")] public ProfileIndex Profile { get; set; }
    }
    [DataContract] private sealed class ProfileIndex
    {
        [DataMember(Name = "info_cache")] public Dictionary<string, Entry> Cache { get; set; }
        [DataMember(Name = "profiles_order")] public string[] Order { get; set; }
    }
    [DataContract] private sealed class Entry
    {
        [DataMember(Name = "name")] public string Name { get; set; }
        [DataMember(Name = "is_ephemeral")] public bool Ephemeral { get; set; }
        [DataMember(Name = "is_omitted")] public bool Omitted { get; set; }
        [DataMember(Name = "is_guest")] public bool Guest { get; set; }
    }

    private static readonly string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    private static readonly string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    private static readonly Dictionary<string, string> firefoxRoots = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
        { "firefox.exe", @"Mozilla\Firefox" }, { "librewolf.exe", "librewolf" },
        { "zen.exe", "zen" }, { "waterfox.exe", "Waterfox" }, { "floorp.exe", "Floorp" },
        { "palemoon.exe", @"Moonchild Productions\Pale Moon" }, { "seamonkey.exe", @"Mozilla\SeaMonkey" }
    };

    internal static void Populate(Browser b)
    {
        string exe = Path.GetFileName(b.FileName).ToLowerInvariant();
        string profilePath;
        if (firefoxRoots.TryGetValue(exe, out profilePath))
        {
            // A portable installation with its own local profiles takes priority.
            string home = Path.GetDirectoryName(b.FileName);
            if (!File.Exists(Path.Combine(home, "profiles.ini")))
            {
                if (b.Added) return;
                home = Path.Combine(roaming, profilePath);
                if (exe == "firefox.exe" && b.FileName.IndexOf(@"\WindowsApps\Mozilla.Firefox_", StringComparison.OrdinalIgnoreCase) >= 0)
                    home = Path.Combine(local, @"Packages\Mozilla.Firefox_n80bbvh6b1yt2\LocalCache\Roaming\Mozilla\Firefox");
            }
            ReadFirefox(b, home);
            return;
        }

        string root = ChromiumRoot(b);
        if (root == null) return;
        if ((exe == "opera.exe" || exe == "launcher.exe") && Directory.Exists(Path.Combine(root, "_side_profiles")))
        {
            ReadOpera(b, root);
            if (b.Profiles.Count > 1) return;
            b.Profiles.Clear();
        }
        ReadChromium(b, root);
    }

    private static string ChromiumRoot(Browser browser)
    {
        string app = Path.GetDirectoryName(browser.FileName);
        string file = Path.GetFileName(browser.FileName).ToLowerInvariant();
        string parent = Path.GetFileName(app).Equals("Application", StringComparison.OrdinalIgnoreCase)
            ? Path.GetDirectoryName(app) : app;
        if (String.IsNullOrEmpty(parent)) return null;
        var candidates = new List<string>();
        candidates.Add(Path.Combine(parent, "User Data"));
        if (!browser.Added)
        {
            // Keep the channel suffix (Beta, Dev, SxS, Nightly, etc.) and
            // vendor directory for Chromium derivatives with the standard layout.
            foreach (var special in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 })
            {
                string prefix = Environment.GetFolderPath(special) + @"\";
                if (prefix.Length > 1 && parent.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    candidates.Add(Path.Combine(local, parent.Substring(prefix.Length), "User Data"));
            }
            string path = browser.FileName.ToLowerInvariant();
            if (file == "opera.exe" || (file == "launcher.exe" && path.Contains("opera")))
            {
                string edition = path.Contains("opera gx") ? "Opera GX Stable" :
                    path.Contains("developer") ? "Opera Developer" : path.Contains("beta") ? "Opera Next" : "Opera Stable";
                candidates.Add(Path.Combine(roaming, "Opera Software", edition));
            }
            if (file == "msedge.exe" && path.Contains(@"\edge\")) candidates.Add(Path.Combine(local, @"Microsoft\Edge\User Data"));
            if (file == "browser.exe" && path.Contains(@"\yandexbrowser\"))
                candidates.Add(Path.Combine(local, @"Yandex\YandexBrowser\User Data"));
            if (file == "chrome.exe" && path.Contains(@"\google\chrome\"))
                candidates.Add(Path.Combine(local, @"Google\Chrome\User Data"));
            if (file == "brave.exe" && path.Contains(@"\brave-browser\"))
                candidates.Add(Path.Combine(local, @"BraveSoftware\Brave-Browser\User Data"));
            if (file == "vivaldi.exe" && path.Contains(@"\vivaldi\")) candidates.Add(Path.Combine(local, @"Vivaldi\User Data"));
            if (file == "chromium.exe" || (file == "chrome.exe" && path.Contains(@"\chromium\")))
                candidates.Add(Path.Combine(local, @"Chromium\User Data"));
        }
        foreach (string dir in candidates)
            if (File.Exists(Path.Combine(dir, "Local State"))) return dir;
        return null;
    }

    internal static bool ValidFolder(string id)
    {
        return !String.IsNullOrWhiteSpace(id) && id.Length <= 255 && !id.StartsWith(".") &&
            id == id.Trim() && !id.EndsWith(".") && id.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 &&
            !id.Equals("System Profile", StringComparison.OrdinalIgnoreCase) &&
            !id.Equals("Guest Profile", StringComparison.OrdinalIgnoreCase);
    }

    private static string Label(string label, string fallback)
    {
        if (String.IsNullOrWhiteSpace(label)) return fallback;
        var s = new StringBuilder();
        foreach (char ch in label)
            if (!Char.IsControl(ch) && !(ch >= '\u202A' && ch <= '\u202E') &&
                !(ch >= '\u2066' && ch <= '\u2069')) s.Append(ch);
        string result = s.ToString().Trim();
        return result.Length > 0 ? result : fallback;
    }

    internal static void ReadChromium(Browser browser, string root)
    {
        ProfileIndex index;
        using (var stream = new FileStream(Path.Combine(root, "Local State"), FileMode.Open, FileAccess.Read,
                                          FileShare.ReadWrite | FileShare.Delete))
        {
            if (stream.Length > 32 * 1024 * 1024) return;
            var parser = new DataContractJsonSerializer(typeof(State),
                new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true });
            State state = (State)parser.ReadObject(stream);
            if (state == null || state.Profile == null || state.Profile.Cache == null) return;
            index = state.Profile;
        }
        browser.ProfileRoot = root;
        var ids = new List<string>(index.Cache.Keys);
        ids.Sort(delegate(string a, string b) {
            if (a == b) return 0;
            if (a == "Default") return -1;
            if (b == "Default") return 1;
            return StringComparer.OrdinalIgnoreCase.Compare(a,b);
        });
        if (index.Order != null) ids.InsertRange(0, index.Order);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string id in ids)
        {
            Entry item;
            if (!ValidFolder(id) || !index.Cache.TryGetValue(id, out item) || item == null ||
                item.Ephemeral || item.Omitted || item.Guest || !seen.Add(id)) continue;
            if (!File.Exists(Path.Combine(root, id, "Preferences"))) continue;
            browser.Profiles.Add(new BrowserProfile { Id = id, Name = Label(item.Name, id) });
        }
        DistinguishNames(browser);
    }

    private static void DistinguishNames(Browser browser)
    {
        var seen = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
        var repeated = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
        foreach (BrowserProfile p in browser.Profiles)
            if (!seen.Add(p.Name)) repeated.Add(p.Name);
        foreach (BrowserProfile p in browser.Profiles)
            if (repeated.Contains(p.Name)) p.Name += " · " + Path.GetFileName(p.Id);
    }

    [DataContract] private sealed class OperaInfo
    {
        [DataMember(Name = "name")] public string Name { get; set; }
        [DataMember(Name = "profile_name")] public string ProfileName { get; set; }
    }

    internal static void ReadOpera(Browser browser, string root)
    {
        browser.ProfileRoot = root;
        browser.Profiles.Add(new BrowserProfile { Id = "Default", Name = Strings.T("Основной", "Main"), OperaMain = true });
        string[] dirs = Directory.GetDirectories(Path.Combine(root, "_side_profiles"));
        Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
        foreach (string dir in dirs)
        {
            string id = Path.GetFileName(dir);
            if (!ValidFolder(id)) continue;
            string[] configs = Directory.GetFiles(dir, "*_sideprofile.json");
            if (configs.Length == 0 && !File.Exists(Path.Combine(dir, "Local State"))) continue;
            string label = null;
            if (configs.Length != 0)
            try
            {
                using (var stream = new FileStream(configs[0], FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (stream.Length < 1024 * 1024)
                    {
                        var info = (OperaInfo)new DataContractJsonSerializer(typeof(OperaInfo)).ReadObject(stream);
                        label = info.Name ?? info.ProfileName;
                    }
                }
            }
            catch (Exception) { }
            browser.Profiles.Add(new BrowserProfile { Id = id, Name = Label(label, id), OperaSide = true });
        }
        DistinguishNames(browser);
    }

    internal static void ReadFirefox(Browser browser, string root)
    {
        string ini = Path.Combine(root, "profiles.ini");
        if (!File.Exists(ini)) return;
        browser.Gecko = true;
        browser.ProfileRoot = root;
        var profiles = new List<Dictionary<string, string>>();
        Dictionary<string, string> fields = null;
        using (var file = new FileStream(ini, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var reader = new StreamReader(file, Encoding.UTF8, true))
        {
            if (file.Length > 2 * 1024 * 1024) return;
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                line = line.Trim();
                if (line.StartsWith("["))
                {
                    fields = null;
                    int number;
                    if (line.Length > 9 && line.StartsWith("[Profile", StringComparison.OrdinalIgnoreCase) &&
                        line.EndsWith("]") && Int32.TryParse(line.Substring(8, line.Length - 9), out number))
                    {
                        fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        profiles.Add(fields);
                    }
                }
                else if (fields != null && line.IndexOf('=') > 0)
                {
                    int eq = line.IndexOf('=');
                    fields[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                }
            }
        }
        var groups = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Action<string, string, bool> add = delegate(string id, string name, bool relative)
        {
            if (String.IsNullOrWhiteSpace(id)) return;
            try
            {
                if (relative ? Path.IsPathRooted(id) : !Browsers.IsLocalPath(id)) return;
                string path = Path.GetFullPath(relative ? Path.Combine(root, id) : id).TrimEnd('\\', '/');
                if (!Browsers.IsLocalPath(path) || !Directory.Exists(path) || !found.Add(path)) return;
                browser.Profiles.Add(new BrowserProfile { Id = path, Name = Label(name, Path.GetFileName(path)) });
            }
            catch (Exception) { }
        };
        foreach (var values in profiles)
        {
            string store, path, name, relative;
            // Each group in recent Firefox releases can contain several
            // selectable profiles. profiles.ini names only its last active one.
            if (values.TryGetValue("StoreID", out store) && ValidFolder(store) && groups.Add(store))
                FirefoxGroups.Read(Path.Combine(root, "Profile Groups", store + ".sqlite"), add);
            if (values.TryGetValue("Path", out path))
            {
                values.TryGetValue("Name", out name);
                add(path, name, !values.TryGetValue("IsRelative", out relative) || relative != "0");
            }
        }
        DistinguishNames(browser);
    }
}

// Read only the name and directory columns of Firefox's profile index. The
// native SQLite library ships with Windows 10/11. Legacy profiles still work
// when the file is absent, busy, or has an unfamiliar schema.
internal static class FirefoxGroups
{
    private const string SQLite = "winsqlite3.dll";
    [DllImport(SQLite, CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_open_v2(byte[] file, out IntPtr db, int flags, IntPtr vfs);
    [DllImport(SQLite, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int sqlite3_prepare16_v2(IntPtr db, string query, int length, out IntPtr statement, IntPtr end);
    [DllImport(SQLite, CallingConvention = CallingConvention.Cdecl)] private static extern int sqlite3_step(IntPtr statement);
    [DllImport(SQLite, CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr sqlite3_column_text16(IntPtr statement, int i);
    [DllImport(SQLite, CallingConvention = CallingConvention.Cdecl)] private static extern int sqlite3_finalize(IntPtr statement);
    [DllImport(SQLite, CallingConvention = CallingConvention.Cdecl)] private static extern int sqlite3_close(IntPtr db);

    internal static void Read(string file, Action<string, string, bool> add)
    {
        if (!File.Exists(file)) return;
        IntPtr db = IntPtr.Zero, stmt = IntPtr.Zero;
        try
        {
            if (sqlite3_open_v2(Encoding.UTF8.GetBytes(file + "\0"), out db, 1, IntPtr.Zero) != 0) return;
            if (sqlite3_prepare16_v2(db, "SELECT path, name FROM Profiles ORDER BY id", -1, out stmt, IntPtr.Zero) != 0) return;
            while (sqlite3_step(stmt) == 100)
            {
                string path = Marshal.PtrToStringUni(sqlite3_column_text16(stmt, 0));
                string name = Marshal.PtrToStringUni(sqlite3_column_text16(stmt, 1));
                add(path, name, true);
            }
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
        finally
        {
            if (stmt != IntPtr.Zero) sqlite3_finalize(stmt);
            if (db != IntPtr.Zero) sqlite3_close(db);
        }
    }
}
