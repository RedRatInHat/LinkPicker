using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly: AssemblyTitle("LinkPicker")]
[assembly: AssemblyDescription("Choose a browser and profile for each web link")]
[assembly: AssemblyProduct("LinkPicker")]
[assembly: AssemblyCompany("Red Rat in Hat")]
[assembly: AssemblyCopyright("Copyright 2026 Red Rat in Hat")]
[assembly: AssemblyVersion("1.3.0.0")]

internal sealed partial class LinkPicker : Window
{
    private const string AppTitle = "LinkPicker";
    private readonly List<Button> choices = new List<Button>();
    private readonly bool dark = !SystemParameters.HighContrast &&
        (int)Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) == 0;
    private readonly Brush text, muted, tile, hover, active, border, accent;
    private readonly string url, scheme;
    private readonly StackPanel rows = new StackPanel();
    private readonly ScrollViewer scroll = new ScrollViewer();
    private readonly Dictionary<string, ImageSource> icons = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
    private List<Browser> browsers;
    private bool launching;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int bytes);

    private Brush Paint(string night, string day, Brush accessible)
    {
        if (SystemParameters.HighContrast) return accessible;
        var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(dark ? night : day);
        brush.Freeze();
        return brush;
    }

    internal static bool TryLink(string[] args, out Uri result)
    {
        result = null;
        if (args == null || args.Length != 1 || String.IsNullOrEmpty(args[0])) return false;
        string raw = args[0];
        if (!(raw.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
              raw.StartsWith("http://", StringComparison.OrdinalIgnoreCase))) return false;
        foreach (char ch in raw)
            if (ch == '"' || ch == '\\' || char.IsControl(ch)) return false;
        if (!Uri.TryCreate(raw, UriKind.Absolute, out result) || string.IsNullOrEmpty(result.Host)) return false;
        try { return result.IdnHost.Length > 0 && result.HostNameType != UriHostNameType.Unknown; }
        catch (UriFormatException) { return false; }
    }

    private static string DisplayOrigin(Uri uri)
    {
        return uri.Scheme + "://" + Route.Authority(uri);
    }

    private static ImageSource AppIcon(string path)
    {
        try
        {
            using (var icon = System.Drawing.Icon.ExtractAssociatedIcon(path))
            {
                if (icon == null) return null;
                var src = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                src.Freeze();
                return src;
            }
        }
        catch (Exception) { return null; }
    }

    internal LinkPicker(string link, Uri destination, List<Browser> initial = null, bool? darkMode = null)
        : this(link, destination, initial, darkMode, initial == null ? Preferences.FilePath : null) { }

    internal LinkPicker(string link, Uri destination, List<Browser> initial, bool? darkMode, string path)
    {
        url = link;
        address = destination;
        settingsPath = path;
        prefs = settingsPath == null ? new Preferences() : Preferences.Load(settingsPath);
        scheme = destination == null ? null : destination.Scheme;
        if (darkMode.HasValue && !SystemParameters.HighContrast) dark = darkMode.Value;
        Title = AppTitle;
        FontFamily = new FontFamily("Segoe UI");
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        SizeToContent = SizeToContent.WidthAndHeight;
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        Background = Paint("#080A0D", "#F7F3ED", SystemColors.WindowBrush);
        text = Paint("#F1ECE1", "#101318", SystemColors.WindowTextBrush);
        muted = Paint("#B8C2CC", "#495361", SystemColors.WindowTextBrush);
        tile = Paint("#101318", "#FFFFFF", SystemColors.ControlBrush);
        hover = Paint("#1F1A21", "#FFF0F0", SystemColors.ControlBrush);
        active = Paint("#38151C", "#FBE1E2", SystemColors.ControlBrush);
        border = Paint("#343941", "#D7D1CB", SystemColors.ControlTextBrush);
        accent = Paint("#FF4051", "#C80A1B", SystemColors.HotTrackBrush);
        Foreground = text;
        SourceInitialized += delegate {
            int useDark = dark ? 1 : 0;
            DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref useDark, sizeof(int));
        };
        ContentRendered += delegate { Activate(); };
        PreviewKeyDown += KeyHandler;
        var root = Frame();
        if (destination == null) { Setup(root); return; }
        root.Children.Add(Heading(T("Где открыть ссылку?", "Open link in")));
        AddressBar(root);
        scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        ResizeChoices();
        scroll.Focusable = false;
        scroll.Content = rows;
        root.Children.Add(scroll);
        PickerFooter(root);
        Content = root;
        if (initial == null) Refresh(); else Fill(initial);
    }

    private void Manage(Button owner)
    {
        List<string> extras = Browsers.Extras();
        if (extras.Count == 0) { AddExecutable(); return; }
        var menu = new ContextMenu { PlacementTarget = owner, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        var add = new MenuItem { Header = T("Добавить браузер из файла…", "Add browser from file…") };
        add.Click += delegate { AddExecutable(); };
        menu.Items.Add(add);
        menu.Items.Add(new Separator());
        foreach (string file in extras)
        {
            string path = file;
            var remove = new MenuItem { Header = new TextBlock { Text = T("Убрать из списка  ·  ", "Remove from list  ·  ") + path,
                MaxWidth = 500, TextTrimming = TextTrimming.CharacterEllipsis }, ToolTip = path };
            remove.Click += delegate { ChangeExtra(path, false); };
            menu.Items.Add(remove);
        }
        menu.IsOpen = true;
    }

    private void AddExecutable()
    {
        var dialog = new OpenFileDialog { Filter = T("Приложение браузера (*.exe)|*.exe", "Browser application (*.exe)|*.exe"),
            Title = T("Выбери программу браузера", "Select a browser executable"), CheckFileExists = true, Multiselect = false };
        if (dialog.ShowDialog(this) != true) return;
        string path = Browsers.Executable(dialog.FileName);
        if (path == null)
        {
            MessageBox.Show(this, T("Выбери локальный .exe браузера.", "Choose a local browser executable."), AppTitle);
            return;
        }
        if (browsers.Exists(b => String.Equals(b.FileName, path, StringComparison.OrdinalIgnoreCase)))
        {
            MessageBox.Show(this, T("Этот браузер уже есть в списке.", "That browser is already listed."), AppTitle);
            return;
        }
        ChangeExtra(path, true);
    }

    private void ChangeExtra(string path, bool add)
    {
        try
        {
            Browsers.ChangeExtra(path, add);
            Refresh();
            if (add)
            {
                Button selected = choices.Find(b => String.Equals((string)b.Tag, path, StringComparison.OrdinalIgnoreCase));
                if (selected != null) { selected.Focus(); selected.BringIntoView(); }
            }
        }
        catch (Exception)
        {
            MessageBox.Show(this, T("Не удалось обновить список браузеров.", "Could not update the browser list."), AppTitle, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Refresh()
    {
        Fill(Browsers.Find(scheme));
    }

    internal void Fill(List<Browser> list)
    {
        choices.Clear();
        rows.Children.Clear();
        browsers = list;
        destinations = prefs.Choices(list);
        foreach (Destination item in destinations)
            if (!item.Entry.Hidden) AddChoice(item);
        if (choices.Count == 0)
            rows.Children.Add(new TextBlock { Text = list.Count == 0 ?
                T("Браузеры не найдены. Добавьте файл .exe.", "No browsers found. Add an .exe file.") :
                T("Все профили скрыты. Включите их в настройках.", "All profiles are hidden. Show them in Settings."),
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,10,0,10) });
    }

    private static ControlTemplate ButtonTemplate(double radius)
    {
        var frame = new FrameworkElementFactory(typeof(Border));
        frame.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
        frame.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        frame.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        frame.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        frame.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        return new ControlTemplate(typeof(Button)) { VisualTree = frame };
    }

    private void AddChoice(Destination item)
    {
        Browser browser = item.Browser;
        string number = choices.Count < 9 ? (choices.Count + 1).ToString(CultureInfo.InvariantCulture) : null;
        string label = item.Title;
        var button = new Button { Cursor = Cursors.Hand, Margin = new Thickness(0,6,0,0), Height = item.Subtitle ? 62 : 54,
            HorizontalContentAlignment = HorizontalAlignment.Stretch, FocusVisualStyle = null, Tag = browser.FileName,
            ToolTip = label + Environment.NewLine + browser.FileName + Environment.NewLine +
                (browser.PrivateSwitch != null ? T("Alt + клик для инкогнито", "Alt + click for private browsing") :
                    T("Приватный режим недоступен", "Private mode unavailable")), BorderThickness = new Thickness(1) };
        AutomationProperties.SetName(button, label);
        if (number != null) AutomationProperties.SetAcceleratorKey(button, number);
        var row = new DockPanel { Margin = new Thickness(14,0,14,0), VerticalAlignment = VerticalAlignment.Center };
        ImageSource icon;
        if (!icons.TryGetValue(browser.FileName, out icon))
        {
            icon = browser.Packaged != null ? null : AppIcon(browser.FileName);
            icons[browser.FileName] = icon;
        }
        if (icon != null)
        {
            var image = new Image { Source = icon, Width = 28, Height = 28, Margin = new Thickness(0,0,14,0) };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            row.Children.Add(image);
        }
        else row.Children.Add(new TextBlock { Text = "\uE774", Foreground = accent, FontFamily = new FontFamily("Segoe MDL2 Assets"),
            FontSize = 24, Width = 28, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0,0,14,0) });
        if (number != null)
        {
            var key = new Border { BorderBrush = border, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5),
                Width = 27, Height = 26, Margin = new Thickness(10,0,0,0), Background = tile, Child = new TextBlock { Text = number,
                FontSize = 13, Foreground = text, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center } };
            DockPanel.SetDock(key, Dock.Right);
            row.Children.Add(key);
        }
        var labels = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        labels.Children.Add(new TextBlock { Text = item.Primary,
            FontWeight = FontWeights.SemiBold, FontSize = 15, Foreground = text, TextTrimming = TextTrimming.CharacterEllipsis });
        if (item.Subtitle)
            labels.Children.Add(new TextBlock { Text = browser.Name, Foreground = muted, FontSize = 12,
                Margin = new Thickness(0,1,0,0), TextTrimming = TextTrimming.CharacterEllipsis });
        row.Children.Add(labels);
        button.Content = row;
        button.Template = ButtonTemplate(9);
        Action refresh = delegate {
            button.Background = button.IsPressed ? active : button.IsMouseOver || button.IsKeyboardFocused ? hover : tile;
            button.BorderBrush = button.IsKeyboardFocused || button.IsMouseOver ? accent : border;
        };
        refresh();
        button.MouseEnter += delegate { refresh(); };
        button.MouseLeave += delegate { refresh(); };
        button.GotKeyboardFocus += delegate { refresh(); button.BringIntoView(); };
        button.LostKeyboardFocus += delegate { refresh(); };
        button.PreviewMouseDown += delegate { button.Background = active; };
        button.PreviewMouseUp += delegate { refresh(); };
        button.Click += delegate { Open(item, (Keyboard.Modifiers & ModifierKeys.Alt) != 0); };
        choices.Add(button);
        rows.Children.Add(button);
    }

    private void KeyHandler(object sender, KeyEventArgs e)
    {
        if (Shortcut(e.Key, Keyboard.Modifiers)) { e.Handled = true; return; }
        if (Keyboard.Modifiers != ModifierKeys.None) return;
        if (e.Key == Key.Escape) { e.Handled = true; Close(); return; }
        if (choices.Count == 0 || (fullUrl != null && fullUrl.IsKeyboardFocusWithin)) return;
        int index = e.Key >= Key.NumPad1 && e.Key <= Key.NumPad9 ? e.Key - Key.NumPad1 :
            (e.Key >= Key.D1 && e.Key <= Key.D9 ? e.Key - Key.D1 : -1);
        if (index >= 0 && index < choices.Count)
        {
            e.Handled = true;
            if (!e.IsRepeat) choices[index].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        else if (e.Key == Key.Down || e.Key == Key.Up || e.Key == Key.Home || e.Key == Key.End)
        {
            int i = choices.FindIndex(b => b.IsKeyboardFocused);
            int next = e.Key == Key.Home ? 0 : e.Key == Key.End ? choices.Count - 1 :
                e.Key == Key.Down ? (i + 1) % choices.Count : (i <= 0 ? choices.Count - 1 : i - 1);
            choices[next].Focus();
            e.Handled = true;
        }
    }

    internal void Open(Destination item, bool incognito)
    {
        if (launching) return;
        if (incognito && item.Browser.PrivateSwitch == null)
        {
            Notice(T("Инкогнито недоступен. Ссылка не открыта.", "Private mode unavailable. Link not opened."));
            return;
        }
        launching = true;
        try
        {
            item.Browser.Open(url, item.LaunchProfile(scope != null), incognito);
        }
        catch (Exception)
        {
            launching = false;
            MessageBox.Show(this, T("Не удалось открыть выбранный браузер или профиль. Список будет обновлён.", "The selected browser or profile could not open. Refreshing the list."),
                AppTitle, MessageBoxButton.OK, MessageBoxImage.Warning);
            Refresh();
            return;
        }
        if (scope != null)
        {
            scope.Target = item.Entry.Id;
            scope.Private = incognito;
            var draft = prefs.Draft();
            draft.Put(scope);
            SaveSettings(draft, this);
        }
        Close();
    }

    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Length == 0) { new LinkPicker(null, null).ShowDialog(); return 0; }
        Uri destination;
        if (!TryLink(args, out destination))
        {
            MessageBox.Show(T("Открой ссылку HTTP или HTTPS из приложения.", "Open an HTTP or HTTPS link from an app."), AppTitle, MessageBoxButton.OK, MessageBoxImage.Information);
            return 1;
        }
        bool showPicker = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
        var picker = new LinkPicker(args[0], destination);
        if (showPicker || !picker.TryAutoOpen()) picker.ShowDialog();
        return 0;
    }
}
