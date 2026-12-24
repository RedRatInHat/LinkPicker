using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

internal sealed partial class LinkPicker
{
    private static string T(string ru, string en) { return Strings.T(ru, en); }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetCurrentApplicationUserModelId(ref uint length, StringBuilder modelId);

    private static string CurrentAppId()
    {
        uint size = 0;
        if (GetCurrentApplicationUserModelId(ref size, null) != 122 || size <= 1 || size >= 4096) return null;
        var id = new StringBuilder((int)size);
        return GetCurrentApplicationUserModelId(ref size, id) == 0 ? id.ToString() : null;
    }

    internal static string DefaultSettings()
    {
        const string page = "ms-settings:defaultapps";
        string id = CurrentAppId();
        if (!String.IsNullOrEmpty(id)) return page + "?registeredAUMID=" + Uri.EscapeDataString(id);
        if (Installation.Portable)
            return Installation.RegisteredHere(Registry.CurrentUser,Installation.Exe) ?
                page + "?registeredAppUser=" + Uri.EscapeDataString(Installation.PortableName) : page;
        if (!Installation.Installed) return page;
        foreach (string name in new[] { "LinkPicker", "Выбор браузера" })
        {
            string key = Registry.GetValue(@"HKEY_CURRENT_USER\Software\RegisteredApplications", name, null) as string;
            if (String.Equals(key, @"Software\LinkPicker\Capabilities", StringComparison.OrdinalIgnoreCase))
                return page + "?registeredAppUser=" + Uri.EscapeDataString(name);
        }
        return page;
    }

    private ImageSource PublisherMark()
    {
        // High contrast can override the app theme with a different window color.
        var background = ((SolidColorBrush)Background).Color;
        bool onDark = 299 * background.R + 587 * background.G + 114 * background.B < 128000;
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(onDark ? "RRH.png" : "RRH.Light.png"))
        {
            if (stream == null) return null;
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = 160;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return image;
        }
    }

    private StackPanel Frame()
    {
        var root = new StackPanel { Width = Math.Min(386, Math.Max(220, SystemParameters.WorkArea.Width - 64)),
            Margin = new Thickness(22,16,22,14) };
        root.Children.Add(Header(this,null));
        root.Children.Add(new Border { Background = border, Height = 1 });
        return root;
    }
}
