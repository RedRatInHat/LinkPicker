using System;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

internal static class Strings
{
    internal static bool Russian { get { return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru"; } }
    internal static string T(string ru, string en) { return Russian ? ru : en; }
}

internal sealed partial class LinkPicker
{
    private static string T(string ru, string en) { return Strings.T(ru, en); }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetCurrentApplicationUserModelId(ref uint length, StringBuilder modelId);

    internal static string DefaultSettings()
    {
        const string page = "ms-settings:defaultapps";
        uint size = 0;
        if (GetCurrentApplicationUserModelId(ref size, null) == 122 && size > 1 && size < 4096)
        {
            var id = new StringBuilder((int)size);
            if (GetCurrentApplicationUserModelId(ref size, id) == 0)
                return page + "?registeredAUMID=" + Uri.EscapeDataString(id.ToString());
        }
        foreach (string name in new[] { "LinkPicker", "Выбор браузера" })
        {
            string key = Registry.GetValue(@"HKEY_CURRENT_USER\Software\RegisteredApplications", name, null) as string;
            if (String.Equals(key, @"Software\LinkPicker\Capabilities", StringComparison.OrdinalIgnoreCase))
                return page + "?registeredAppUser=" + Uri.EscapeDataString(name);
        }
        return page;
    }

    private static ImageSource PublisherMark()
    {
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("RRH.png"))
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
        var head = new DockPanel { LastChildFill = false, Margin = new Thickness(0,0,0,13) };
        var publisher = new Image { Width = 54, Height = 42, Source = PublisherMark(), ToolTip = "Red Rat in Hat" };
        AutomationProperties.SetName(publisher,"Red Rat in Hat");
        RenderOptions.SetBitmapScalingMode(publisher, BitmapScalingMode.HighQuality);
        var stamp = new Border { Child = publisher, CornerRadius = new CornerRadius(5),
            Background = dark ? Brushes.Transparent : Paint("#101318", "#101318", SystemColors.WindowBrush) };
        DockPanel.SetDock(stamp,Dock.Right);
        head.Children.Add(stamp);
        var settings = SmallButton("Settings", T("Настройки", "Settings"), ShowSettings);
        settings.Margin = new Thickness(0,0,12,0);
        settings.ToolTip = T("Браузеры и правила", "Browsers and rules") + "  ·  Ctrl+,";
        AutomationProperties.SetAcceleratorKey(settings, "Ctrl+,");
        DockPanel.SetDock(settings, Dock.Right);
        head.Children.Add(settings);
        var wordmark = new TextBlock { FontSize = 23, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center };
        wordmark.Inlines.Add(new System.Windows.Documents.Run("Link") { Foreground = text });
        wordmark.Inlines.Add(new System.Windows.Documents.Run("Picker") { Foreground = accent });
        head.Children.Add(wordmark);
        root.Children.Add(head);
        root.Children.Add(new Border { Background = border, Height = 1, Margin = new Thickness(0,0,0,16) });
        return root;
    }

    private TextBlock Heading(string label)
    {
        return new TextBlock { Text = label, FontSize = 21, FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap, Foreground = text };
    }

    private void Setup(StackPanel root)
    {
        root.Children.Add(Heading(T("Выбор браузера для ссылок", "Choose where links open")));
        root.Children.Add(new TextBlock {
            Text = T("Выберите LinkPicker для HTTP и HTTPS в настройках Windows. Открывайте ссылки в нужном профиле и задавайте правила для сайтов и отдельных страниц.",
                     "Set LinkPicker as the default for HTTP and HTTPS in Windows Settings. Choose a profile for each link or set rules for sites and pages."),
            FontSize = 14, Foreground = muted, LineHeight = 21, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,7,0,18) });
        var primary = new Button { Name = "WindowsSettings", Height = 46, Cursor = Cursors.Hand, FontSize = 14, FontWeight = FontWeights.SemiBold,
            Foreground = SystemParameters.HighContrast ? SystemColors.HighlightTextBrush : Brushes.White,
            BorderThickness = new Thickness(1), Template = ButtonTemplate(7), FocusVisualStyle = null };
        var label = T("Открыть настройки Windows", "Open Windows Settings");
        primary.Content = new TextBlock { Text = label, HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(primary,label);
        Action refresh = delegate {
            primary.Background = primary.IsMouseOver ? Paint("#C80A1B","#B50C1A",SystemColors.HighlightBrush) :
                Paint("#E10F21","#C80A1B",SystemColors.HighlightBrush);
            primary.BorderBrush = primary.IsKeyboardFocused ? text : primary.Background;
        };
        refresh();
        primary.MouseEnter += delegate { refresh(); };
        primary.MouseLeave += delegate { refresh(); };
        primary.GotKeyboardFocus += delegate { refresh(); };
        primary.LostKeyboardFocus += delegate { refresh(); };
        primary.Click += delegate {
            try { using (Process p = Process.Start(new ProcessStartInfo(DefaultSettings()) { UseShellExecute = true })) { } }
            catch (Exception) { MessageBox.Show(this,T("Откройте «Параметры» → «Приложения» → «Приложения по умолчанию».","Open Settings → Apps → Default apps."),AppTitle); }
        };
        root.Children.Add(primary);
        root.Children.Add(new TextBlock { Text = "Red Rat in Hat   /   Apache 2.0", FontSize = 12,
            Foreground = muted, Margin = new Thickness(0,16,0,1) });
        Content = root;
    }
}
