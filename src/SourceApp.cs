using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

// The source is a routing hint. A Windows protocol activation may go through a broker.
internal static class SourceApp
{
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr handle, out int id);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ProcessEntry
    {
        internal uint Size, Usage;
        internal int Id;
        internal UIntPtr DefaultHeap;
        internal uint Module, Threads;
        internal int ParentId, Priority;
        internal uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] internal string ExeFile;
    }

    [DllImport("kernel32.dll")] private static extern SafeFileHandle CreateToolhelp32Snapshot(uint flags, uint id);
    [DllImport("kernel32.dll", ExactSpelling = true)] private static extern bool Process32FirstW(SafeFileHandle snapshot, ref ProcessEntry entry);
    [DllImport("kernel32.dll", ExactSpelling = true)] private static extern bool Process32NextW(SafeFileHandle snapshot, ref ProcessEntry entry);

    internal static string Normalize(string name)
    {
        if (String.IsNullOrWhiteSpace(name)) return null;
        name = name.Trim();
        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 4);
        if (name.Length == 0 || name.Length > 255 || name.EndsWith(".", StringComparison.Ordinal) ||
            name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
            name.Trim() != name || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
        return name.ToLowerInvariant();
    }

    internal static string Detect(string supplied)
    {
        if (supplied != null) return Normalize(supplied);
        // Capture the window before enumerating parents or displaying any UI.
        int foreground;
        if (GetWindowThreadProcessId(GetForegroundWindow(), out foreground) == 0) foreground = 0;
        return Resolve(Parents(), delegate {
            if (foreground <= 0) return null;
            using (var app = Process.GetProcessById(foreground)) return app.ProcessName;
        });
    }

    private static IEnumerable<string> Parents()
    {
        const uint Processes = 0x2;
        var parents = new Dictionary<int, int>();
        using (var snapshot = CreateToolhelp32Snapshot(Processes, 0))
        {
            var row = new ProcessEntry { Size = (uint)Marshal.SizeOf(typeof(ProcessEntry)) };
            if (snapshot.IsInvalid || !Process32FirstW(snapshot, ref row)) yield break;
            do { parents[row.Id] = row.ParentId; } while (Process32NextW(snapshot, ref row));
        }

        using (var self = Process.GetCurrentProcess())
        {
            int id = self.Id, session = self.SessionId;
            DateTime started = self.StartTime.ToUniversalTime();
            for (int i = 0; i < 8; i++)
            {
                int parent;
                if (!parents.TryGetValue(id, out parent) || parent <= 0 || parent == id) yield break;
                using (var app = Process.GetProcessById(parent))
                {
                    // A departed parent's PID may already belong to a newer process.
                    DateTime created = app.StartTime.ToUniversalTime();
                    if (created > started || app.SessionId != session) yield break;
                    yield return app.ProcessName;
                    started = created;
                    id = parent;
                }
            }
        }
    }

    private static bool Broker(string name)
    {
        switch (name)
        {
            case null: case "system": case "services": case "svchost": case "winlogon":
            case "explorer": case "sihost": case "runtimebroker": case "applicationframehost":
            case "shellexperiencehost": case "startmenuexperiencehost": case "dwm": return true;
            default: return false;
        }
    }

    private static bool Wrapper(string name)
    {
        return name == "linkpicker" || name == "linkpicker.portable" || name == "rundll32" ||
            name == "conhost" || name == "dllhost";
    }

    internal static string Resolve(IEnumerable<string> parents, Func<string> foreground)
    {
        // Stop at shared Windows services. Their parent does not identify this request.
        try
        {
            foreach (string process in parents)
            {
                string name = Normalize(process);
                if (Broker(name)) break;
                if (!Wrapper(name)) return name;
            }
        }
        catch (ArgumentException) { }
        catch (InvalidOperationException) { }
        catch (System.ComponentModel.Win32Exception) { }
        catch (NotSupportedException) { }

        try
        {
            string name = Normalize(foreground());
            return Broker(name) || Wrapper(name) ? null : name;
        }
        catch (ArgumentException) { return null; }
        catch (InvalidOperationException) { return null; }
        catch (System.ComponentModel.Win32Exception) { return null; }
        catch (NotSupportedException) { return null; }
    }

    internal static string Label(string source)
    {
        switch (source)
        {
            case null: return Strings.T("Все приложения", "All apps");
            case "telegram": return "Telegram";
            case "discord": return "Discord";
            case "slack": return "Slack";
            case "outlook": return Strings.T("Outlook (классический)", "Outlook (classic)");
            case "olk": return Strings.T("Outlook (новый)", "Outlook (new)");
            case "ms-teams": return "Microsoft Teams";
            case "teams": return "Teams (classic)";
            default: return source + ".exe";
        }
    }
}
