using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Win32;

// Windows already knows which applications can handle each protocol. Never
// execute a registry command template, and never fall back to the default
// handler (which may be LinkPicker itself).
internal sealed class Browser
{
    internal string Name, FileName;
    internal bool Added;
    internal WindowsBrowsers.IHandler Packaged, PackagedFile;
    internal string ProfileRoot;
    internal bool Gecko;
    internal readonly List<BrowserProfile> Profiles = new List<BrowserProfile>();

    internal string PrivateSwitch
    {
        get
        {
            if (Packaged != null) return null;
            switch (Path.GetFileName(FileName).ToLowerInvariant())
            {
                case "msedge.exe": return "--inprivate";
                case "chrome.exe": case "chromium.exe": case "brave.exe": case "vivaldi.exe": return "--incognito";
                case "browser.exe":
                    return FileName.IndexOf("Yandex", StringComparison.OrdinalIgnoreCase) >= 0 ? "--incognito" : null;
                case "opera.exe": return "--private";
                case "launcher.exe":
                    return FileName.IndexOf("Opera", StringComparison.OrdinalIgnoreCase) >= 0 ? "--private" : null;
                case "firefox.exe": case "librewolf.exe": case "zen.exe": case "waterfox.exe": case "floorp.exe":
                    return "--private-window";
                default: return null;
            }
        }
    }

    internal ProcessStartInfo Command(string url, BrowserProfile profile, bool incognito = false)
    {
        Uri parsed;
        if (!LinkPicker.TryLink(new[] { url }, out parsed))
        {
            if (!HtmlFiles.TryPath(url, out parsed)) throw new ArgumentException("URL");
            url = parsed.AbsoluteUri;
        }
        string flag = incognito ? PrivateSwitch : "";
        if (flag == null) throw new NotSupportedException();
        string args = incognito ? flag + " " : "";
        if (profile != null)
        {
            if (!Profiles.Contains(profile)) throw new ArgumentException("Profile");
            if (profile.OperaMain)
            {
                if (!Directory.Exists(ProfileRoot)) throw new DirectoryNotFoundException();
            }
            else if (profile.OperaSide)
            {
                if (!ProfileReader.ValidFolder(profile.Id) ||
                    !Directory.Exists(Path.Combine(ProfileRoot, "_side_profiles", profile.Id)))
                    throw new DirectoryNotFoundException();
                args += "--side-profile-name=\"" + profile.Id + "\" --with-feature:side-profiles -- ";
            }
            else if (Gecko)
            {
                if (!Browsers.IsLocalPath(profile.Id) || !Directory.Exists(profile.Id))
                    throw new DirectoryNotFoundException();
                args = "--profile \"" + profile.Id + "\" " + (incognito ? args : "-url ");
            }
            else
            {
                if (!ProfileReader.ValidFolder(profile.Id) ||
                    !File.Exists(Path.Combine(ProfileRoot, profile.Id, "Preferences")))
                    throw new DirectoryNotFoundException();
                args += "--profile-directory=\"" + profile.Id + "\" -- ";
            }
        }
        // Only a validated URL is supplied to a browser with unknown CLI syntax.
        return new ProcessStartInfo(FileName, args + "\"" + url + "\"") {
            UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(FileName)
        };
    }

    internal void Open(string url, BrowserProfile profile, bool incognito = false)
    {
        if (incognito && PrivateSwitch == null) throw new NotSupportedException();
        if (Packaged != null)
        {
            WindowsBrowsers.Activate(Packaged, PackagedFile, url);
            return;
        }
        using (Process child = Process.Start(Command(url, profile, incognito))) { }
    }
}

internal static class WindowsBrowsers
{
    [ComImport, Guid("973810AE-9599-4B88-9E4D-6EE98C9552DA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IHandlers
    {
        [PreserveSig] int Next(uint n, out IHandler item, out uint fetched);
    }

    [ComImport, Guid("F04061AC-1659-4A3F-A954-775AA57FC083"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IHandler
    {
        [PreserveSig] int GetName([MarshalAs(UnmanagedType.LPWStr)] out string name);
        [PreserveSig] int GetUIName([MarshalAs(UnmanagedType.LPWStr)] out string name);
        [PreserveSig] int GetIconLocation([MarshalAs(UnmanagedType.LPWStr)] out string icon, out int index);
        [PreserveSig] int IsRecommended();
        [PreserveSig] int MakeDefault([MarshalAs(UnmanagedType.LPWStr)] string description);
        [PreserveSig] int Invoke([MarshalAs(UnmanagedType.Interface)] System.Runtime.InteropServices.ComTypes.IDataObject data);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SHAssocEnumHandlersForProtocolByApplication(string scheme, ref Guid iid, out IHandlers handlers);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SHAssocEnumHandlers(string extension, uint filter, out IHandlers handlers);

    internal static void Enumerate(string association, Action<string, string, IHandler> add)
    {
        IHandlers handlers = null;
        try
        {
            Guid id = typeof(IHandlers).GUID;
            int hr = HtmlFiles.Supports(association) ? SHAssocEnumHandlers(association, 0, out handlers) :
                SHAssocEnumHandlersForProtocolByApplication(association, ref id, out handlers);
            if (hr != 0 || handlers == null) return;
            IHandler item;
            uint n;
            while (handlers.Next(1, out item, out n) == 0 && n == 1)
            {
                try
                {
                    string path, name;
                    if (item.GetName(out path) != 0 || String.IsNullOrWhiteSpace(path)) continue;
                    item.GetUIName(out name);
                    if (Browsers.IsLocalPath(path)) add(path, name, null);
                    else if (path.IndexOf("LinkPicker", StringComparison.OrdinalIgnoreCase) < 0 && path.IndexOf('!') > 0 && path.IndexOfAny(new[] {'\\', '/', ':'}) < 0)
                        add(path, name, item); // Packaged app with an AppUserModelID.
                }
                catch (COMException) { }
            }
        }
        catch (COMException) { }
        catch (EntryPointNotFoundException) { }
        finally { if (handlers != null) Marshal.ReleaseComObject(handlers); }
    }

    // Give the selected app the URL directly through its Windows handler.
    internal static void Activate(IHandler item, IHandler fileHandler, string url)
    {
        Uri valid;
        var data = new System.Windows.DataObject();
        if (LinkPicker.TryLink(new[] { url }, out valid))
        {
            data.SetData("UniformResourceLocatorW", new MemoryStream(System.Text.Encoding.Unicode.GetBytes(url + "\0")));
            data.SetText(url);
        }
        else
        {
            if (fileHandler == null || !HtmlFiles.TryPath(url, out valid)) throw new ArgumentException("URL");
            item = fileHandler;
            data.SetFileDropList(new System.Collections.Specialized.StringCollection { valid.LocalPath });
        }
        int hr = item.Invoke((System.Runtime.InteropServices.ComTypes.IDataObject)data);
        if (hr != 0) throw new COMException("Open URL", hr);
    }
}

internal static class Browsers
{
    private const string RegistryPath = @"Software\LinkPicker";
    private const string PortableValue = "ExtraBrowsers";
    private static readonly string self = Path.GetFileName(Assembly.GetExecutingAssembly().Location);
    internal static bool IsLocalPath(string path)
    {
        return !String.IsNullOrEmpty(path) && path.Length > 3 && Char.IsLetter(path[0]) &&
            path[1] == ':' && (path[2] == '\\' || path[2] == '/') &&
            path.IndexOfAny(new char[] {'"', '\r', '\n', '\0'}) < 0;
    }

    internal static string Executable(string input)
    {
        if (!IsLocalPath(input) || !input.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return null;
        try
        {
            string path = Path.GetFullPath(input);
            string file = Path.GetFileName(path).ToLowerInvariant();
            if (file == "linkpicker.exe" || file == "linkpicker.portable.exe" || file == "iexplore.exe" ||
                file.Equals(self, StringComparison.OrdinalIgnoreCase) || !File.Exists(path)) return null;
            return path;
        }
        catch (Exception) { return null; }
    }

    private static int Rank(Browser b)
    {
        string file = Path.GetFileName(b.FileName).ToLowerInvariant();
        if (file == "chrome.exe") return 0;
        if (file == "browser.exe" && b.FileName.IndexOf("Yandex", StringComparison.OrdinalIgnoreCase) >= 0) return 1;
        if (file == "msedge.exe") return 2;
        return 3;
    }

    private static string ExtraName(string path)
    {
        try
        {
            string product = FileVersionInfo.GetVersionInfo(path).ProductName;
            if (!String.IsNullOrWhiteSpace(product)) return product;
        }
        catch (Exception) { }
        return Path.GetFileNameWithoutExtension(path);
    }

    internal static List<string> Extras()
    {
        try
        {
            if (Installation.Portable) return ReadPortable();
            string[] paths = Registry.GetValue(@"HKEY_CURRENT_USER\" + RegistryPath, PortableValue, null) as string[];
            if (paths != null) return new List<string>(paths);
        }
        catch (Exception) { }
        return new List<string>();
    }

    internal static void ChangeExtra(string path, bool add)
    {
        List<string> paths = Installation.Portable ? ReadPortable() : Extras();
        paths.RemoveAll(p => String.Equals(p, path, StringComparison.OrdinalIgnoreCase));
        if (add)
        {
            if (Executable(path) == null) throw new ArgumentException("Invalid browser");
            paths.Add(path);
        }
        if (Installation.Portable)
        {
            string file = Path.Combine(Installation.AppData,"portable-browsers.txt");
            if (paths.Count == 0) File.Delete(file);
            else Preferences.WriteAtomic(file,String.Join(Environment.NewLine,paths));
            return;
        }
        using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RegistryPath))
        {
            if (paths.Count == 0) key.DeleteValue(PortableValue, false);
            else key.SetValue(PortableValue, paths.ToArray(), RegistryValueKind.MultiString);
        }
    }

    private static List<string> ReadPortable()
    {
        string path = Path.Combine(Installation.AppData,"portable-browsers.txt");
        return File.Exists(path) ? new List<string>(File.ReadAllLines(path)) : new List<string>();
    }

    // Also cover classic StartMenuInternet registrations that haven't yet
    // appeared in the shell's association list.
    private static void Classic(Action<string, string, WindowsBrowsers.IHandler> add)
    {
        foreach (RegistryView view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        foreach (RegistryHive hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
        try
        {
            using (var root = RegistryKey.OpenBaseKey(hive, view))
            using (var clients = root.OpenSubKey(@"Software\Clients\StartMenuInternet"))
            {
                if (clients == null) continue;
                foreach (string key in clients.GetSubKeyNames())
                try
                {
                    using (var client = clients.OpenSubKey(key))
                    using (var command = client.OpenSubKey(@"shell\open\command"))
                    {
                        if (command == null) continue;
                        string value = (command.GetValue("") as string ?? "").TrimStart().TrimStart('"');
                        int end = value.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
                        if (end < 0) continue;
                        add(value.Substring(0, end + 4), client.GetValue("") as string ?? key, null);
                    }
                }
                catch (Exception) { }
            }
        }
        catch (Exception) { }
    }

    internal static string Association(Uri address)
    {
        return address.IsFile ? Path.GetExtension(address.LocalPath).ToLowerInvariant() : address.Scheme;
    }

    internal static List<Browser> Find(string association)
    {
        var entries = new Dictionary<string, Browser>(StringComparer.OrdinalIgnoreCase);
        Action<string, string, WindowsBrowsers.IHandler> add = delegate(string candidate, string title, WindowsBrowsers.IHandler handler)
        {
            string path = handler != null ? candidate : Executable(candidate);
            if (path == null || entries.ContainsKey(path)) return;
            if (String.IsNullOrWhiteSpace(title) || title.StartsWith("@")) title = handler == null ? ExtraName(path) : path;
            var browser = new Browser { Name = title, FileName = path, Packaged = handler };
            if (Rank(browser) == 1 && title.Equals("Yandex", StringComparison.OrdinalIgnoreCase))
                browser.Name = Strings.T("Яндекс Браузер", "Yandex Browser");
            entries.Add(path, browser);
        };
        bool html = HtmlFiles.Supports(association);
        WindowsBrowsers.Enumerate(html ? "https" : association, add);
        // A file handler may also be an editor or LinkPicker itself. Only
        // attach handlers to known packaged browsers, by exact application ID.
        if (html)
        {
            WindowsBrowsers.Enumerate(association, delegate(string id, string title, WindowsBrowsers.IHandler handler) {
                Browser browser;
                if (handler != null && entries.TryGetValue(id, out browser)) browser.PackagedFile = handler;
            });
        }
        Classic(add);
        foreach (string file in Extras())
        {
            string path = Executable(file);
            if (path == null || entries.ContainsKey(path)) continue;
            add(path, null, null);
            entries[path].Added = true;
        }
        var result = new List<Browser>(entries.Values);
        if (html) result.RemoveAll(b => b.Packaged != null && b.PackagedFile == null);
        result.Sort(delegate(Browser a, Browser b) {
            int diff = Rank(a).CompareTo(Rank(b));
            if (diff == 0) diff = StringComparer.CurrentCultureIgnoreCase.Compare(a.Name, b.Name);
            return diff != 0 ? diff : StringComparer.OrdinalIgnoreCase.Compare(a.FileName, b.FileName);
        });
        foreach (Browser b in result)
        {
            if (b.Packaged != null) continue;
            try { ProfileReader.Populate(b); }
            catch (Exception) { b.Profiles.Clear(); } // Still usable while metadata is busy or incomplete.
        }
        return result;
    }
}
