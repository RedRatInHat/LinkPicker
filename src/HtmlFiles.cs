using System;
using System.IO;

// Explorer passes one filesystem path. Keep this separate from URL parsing
// so rules, protocols and agent requests remain strictly HTTP(S).
internal static class HtmlFiles
{
    internal static bool Supports(string extension)
    {
        return String.Equals(extension, ".html", StringComparison.OrdinalIgnoreCase) ||
               String.Equals(extension, ".htm", StringComparison.OrdinalIgnoreCase);
    }

    internal static bool TryPath(string path, out Uri destination)
    {
        destination = null;
        if (!Browsers.IsLocalPath(path) || path.IndexOf(':', 2) >= 0) return false;
        try
        {
            if (!Supports(Path.GetExtension(path))) return false;
            string full = Path.GetFullPath(path);
            if (new DriveInfo(Path.GetPathRoot(full)).DriveType == DriveType.Network || !File.Exists(full))
                return false;

            // A literal '%' (including "%20") and '#' belong to the filename.
            // Escape each component once, preserving the drive and separators.
            string[] parts = full.Substring(3).Split('\\');
            string escaped = String.Join("/", Array.ConvertAll(parts, Uri.EscapeDataString));
            var target = new Uri("file:///" + full.Substring(0, 2) + "/" + escaped);
            if (!String.Equals(target.LocalPath, full, StringComparison.OrdinalIgnoreCase)) return false;
            destination = target;
            return true;
        }
        catch (ArgumentException) { return false; }
        catch (IOException) { return false; }
        catch (NotSupportedException) { return false; }
        catch (UriFormatException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }
}
