using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

// Windows supplies a URL, not a reliable caller ID. Read the foreground process once,
// before the picker takes focus. This is only a routing hint.
internal static class SourceApp
{
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr handle, out int id);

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

    internal static string Foreground()
    {
        try
        {
            int id;
            if (GetWindowThreadProcessId(GetForegroundWindow(), out id) == 0 || id <= 0) return null;
            using (var app = Process.GetProcessById(id))
            {
                string name = Normalize(app.ProcessName);
                switch (name)
                {
                    case "linkpicker": case "linkpicker.portable": case "runtimebroker": case "applicationframehost":
                    case "shellexperiencehost": case "dllhost": return null;
                    default: return name;
                }
            }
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
