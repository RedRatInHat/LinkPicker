using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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
[assembly: AssemblyVersion("1.4.4.0")]

internal sealed partial class LinkPicker : Window
{
    private const string AppTitle = "LinkPicker";
    private readonly List<Button> choices = new List<Button>();
    private readonly bool dark = !SystemParameters.HighContrast &&
        (int)Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) == 0;
    private readonly Brush text, muted, tile, hover, active, border, accent, primaryFill;
    private readonly string url, association;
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

    internal static bool TryRequest(string[] args, out Uri destination, out string source)
    {
        destination = null;
        source = null;
        if (args != null && args.Length == 1 && HtmlFiles.TryPath(args[0], out destination)) return true;
        if (args != null && args.Length == 3 && args[0] == "--source")
        {
            source = SourceApp.Normalize(args[1]);
            if (source == null) return false;
            args = new[] { args[2] };
        }
        return TryLink(args, out destination);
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
        : this(link, destination, initial, darkMode, path, null, null) { }

    internal LinkPicker(string link, Uri destination, List<Browser> initial, bool? darkMode, string path,
        string source, Preferences loaded)
    {
        url = destination != null && destination.IsFile ? destination.LocalPath : link;
        sourceApp = destination != null && destination.IsFile ? null : SourceApp.Normalize(source);
        address = destination;
        settingsPath = path;
        prefs = loaded ?? (settingsPath == null ? new Preferences() : Preferences.Load(settingsPath));
        if (prefs.Language != null) Strings.Use(prefs.Language);
        association = destination == null ? null : Browsers.Association(destination);
        if (darkMode.HasValue && !SystemParameters.HighContrast) dark = darkMode.Value;
        Title = AppTitle;
        FontFamily = new FontFamily("Segoe UI");
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        SizeToContent = SizeToContent.WidthAndHeight;
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        Background = Paint("#080A0D", "#F7F3ED", SystemColors.WindowBrush);
        text = Paint("#F1ECE1", "#101318", SystemColors.WindowTextBrush);
        muted = Paint("#B8C2CC", "#495361", SystemColors.WindowTextBrush);
        tile = Paint("#101318", "#FFFFFF", SystemColors.ControlBrush);
        hover = Paint("#1B1F25", "#F8F7F5", SystemColors.ControlBrush);
        active = Paint("#20242B", "#ECE9E5", SystemColors.ControlBrush);
        border = Paint("#343941", "#D7D1CB", SystemColors.ControlTextBrush);
        accent = Paint(Palette.Red, Palette.Red, SystemColors.HotTrackBrush);
        primaryFill = SystemParameters.HighContrast ? SystemColors.HighlightBrush : accent;
        Foreground = text;
        StyleWindow(this, false);
        ContentRendered += delegate { Activate(); };
        PreviewKeyDown += KeyHandler;
        if (address != null && prefs.NearCursor) PickerPlacement.Attach(this);
        Closed += delegate { if (reset != null) reset.Stop(); };
        if (address != null) RenderPicker(initial);
        else browsers = initial;
    }

    private void RenderPicker(List<Browser> initial)
    {
        var savedScope = scope;
        string search = SearchOpen ? pickerSearch.Text : null;
        if (reset != null) reset.Stop();
        if (scroll.Parent is Panel) ((Panel)scroll.Parent).Children.Remove(scroll);
        var root = Frame();
        AddressBar(root);
        PickerSearchField(root);
        scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        ResizeChoices(38);
        scroll.Focusable = false;
        scroll.Content = rows;
        root.Children.Add(scroll);
        PickerFooter(root);
        Content = root;
        if (initial == null) Refresh(); else Fill(initial);
        if (savedScope != null) SetScope(savedScope);
        if (search != null) { BeginSearch(); pickerSearch.Text = search; }
    }

    private void Manage(Button owner)
    {
        List<string> extras = Browsers.Extras();
        if (extras.Count == 0) { AddExecutable(); return; }
        var menu = DropMenu(owner);
        menu.Items.Add(Option(T("Добавить браузер из файла…", "Add browser from file…"), null, NewBrowser, false, AddExecutable));
        foreach (string file in extras)
        {
            string path = file;
            menu.Items.Add(Option(T("Убрать из списка", "Remove from list"), path, Trash, false, delegate { ChangeExtra(path, false); }));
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
            if (add) ClearSearch();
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
        Fill(Browsers.Find(association));
    }

    internal void Fill(List<Browser> list)
    {
        browsers = list;
        destinations = prefs.Choices(list);
        FilterChoices();
    }

    private void FilterChoices()
    {
        choices.Clear();
        rows.Children.Clear();
        scroll.ScrollToTop();
        string query = pickerSearch.Text.Trim();
        foreach (Destination item in destinations)
            if (!item.Entry.Hidden && item.Contains(query)) AddChoice(item);
        if (choices.Count == 0)
            rows.Children.Add(new TextBlock { Text = query.Length > 0 ?
                T("Совпадений нет.", "No matches.") : browsers.Count == 0 ?
                T("Браузеры не найдены.", "No browsers found.") :
                T("Все профили скрыты.", "All profiles are hidden."),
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

    private FrameworkElement BrowserIcon(Browser browser, double size, double gap)
    {
        ImageSource icon;
        if (!icons.TryGetValue(browser.FileName, out icon))
        {
            icon = browser.Packaged != null ? null : AppIcon(browser.FileName);
            icons[browser.FileName] = icon;
        }
        FrameworkElement element;
        if (icon == null) element = Symbol(SiteIcon, muted, size);
        else
        {
            var image = new Image { Source = icon, Width = size, Height = size };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            element = image;
        }
        element.Margin = new Thickness(0,0,gap,0);
        element.VerticalAlignment = VerticalAlignment.Center;
        return element;
    }

    private void AddChoice(Destination item)
    {
        Browser browser = item.Browser;
        string number = choices.Count < 9 ? (choices.Count + 1).ToString(CultureInfo.InvariantCulture) : null;
        string label = item.Title;
        var button = new Button { Cursor = Cursors.Hand, Margin = new Thickness(0,6,0,0), Height = item.Subtitle ? 62 : 54,
            HorizontalContentAlignment = HorizontalAlignment.Stretch, FocusVisualStyle = null, Tag = browser.FileName,
            BorderThickness = new Thickness(1) };
        string tip = label + (number == null ? "" : "   ·   " + number);
        if (browser.PrivateSwitch != null) tip += Environment.NewLine + T("Инкогнито   ·   Alt + клик", "Private window   ·   Alt + click");
        button.ToolTip = tip + Environment.NewLine + browser.FileName;
        HoverHint(button);
        AutomationProperties.SetName(button, label);
        if (number != null) AutomationProperties.SetAcceleratorKey(button, number);
        var row = new DockPanel { Margin = new Thickness(14,0,14,0), VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(BrowserIcon(browser,28,14));
        if (number != null)
        {
            var key = new Border { Name = "ShortcutNumber", BorderBrush = border, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5),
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
        if (e.Key == Key.Escape && SearchOpen)
        {
            ClearSearch();
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Escape) { e.Handled = true; Close(); return; }
        if (choices.Count == 0) return;
        if (pickerSearch.IsKeyboardFocused)
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                if (!e.IsRepeat) choices[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                return;
            }
            if (e.Key != Key.Down && e.Key != Key.Up) return;
        }
        int index = e.Key >= Key.NumPad1 && e.Key <= Key.NumPad9 ? e.Key - Key.NumPad1 :
            (e.Key >= Key.D1 && e.Key <= Key.D9 ? e.Key - Key.D1 : -1);
        if (index >= 0 && index < choices.Count)
        {
            e.Handled = true;
            if (!e.IsRepeat) choices[index].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        else if (fullUrl != null && fullUrl.IsKeyboardFocusWithin) return;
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
        if (scope != null) SaveSettings(Remember(item,incognito), this);
        Close();
    }

    private Preferences Remember(Destination item,bool incognito)
    {
        scope.Target = item.Entry.Id;
        scope.Private = incognito;
        var draft = prefs.Draft();
        draft.SetOrder(draft.Choices(browsers));
        draft.Put(scope);
        return draft;
    }

    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Length==1 && args[0]=="--agent-status") return AgentLinks.PrintStatus();
        if (args.Length==1 && args[0]=="--configure-defaults")
        {
            if (!Installation.Installed || Packaged) return 1;
            try { return ConfigureDefaults(EffectiveDefaults(),LaunchDefaultPage); }
            catch (Exception) { return 1; }
        }
        AgentLinks.WatchRemoval();
        try { return Start(args); }
        finally { AgentLinks.FinishRemoval(); }
    }

    private static int Start(string[] args)
    {
        if (args.Length>0 && args[0]=="--mcp") return AgentServer.Run(args);
        if (args.Length==1 && args[0]=="--uninstall" && Installation.Installed && !Packaged)
        {
            var owner=new LinkPicker(null,null);
            owner.ConfirmRemoval(owner).ShowDialog();
            return 0;
        }
        if (args.Length==1 && (args[0]=="--disconnect-agents" || args[0]=="--cleanup-uninstall"))
        {
            try { return AgentLinks.Current.Value.Cleanup(null,args[0]=="--cleanup-uninstall") ? 0 : 1; }
            catch (Exception) { return 1; }
        }
        if (args.Length==0 || (args.Length==1 && args[0]=="--setup"))
        {
            new LinkPicker(null,null).RunSettings(args.Length==0);
            return 0;
        }
        bool force=args.Length==3 && args[0]=="--pick";
        if (force) args[0]="--source";
        Uri destination;
        string supplied;
        bool valid = TryRequest(args, out destination, out supplied);
        bool showPicker = force || (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
        string source = valid && !destination.IsFile ? SourceApp.Detect(supplied) : null;
        var saved = Preferences.Load(Preferences.FilePath);
        if (saved.Language != null) Strings.Use(saved.Language);
        if (!valid)
        {
            MessageBox.Show(T("Откройте ссылку HTTP или HTTPS либо локальный файл HTML.", "Open an HTTP or HTTPS link or a local HTML file."), AppTitle, MessageBoxButton.OK, MessageBoxImage.Information);
            return 1;
        }
        Route rule = showPicker ? null : saved.Match(destination, source);
        var available = Browsers.Find(Browsers.Association(destination));
        bool automatic = rule != null && !rule.Ask;
        string raw = destination.OriginalString;
        if (automatic && TryOpenRule(raw, rule, saved.Choices(available))) return 0;
        var picker = new LinkPicker(raw, destination, available, null, Preferences.FilePath, source, saved);
        if (automatic) picker.Unavailable(rule);
        picker.RunWindow();
        return 0;
    }
}
