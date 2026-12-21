using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Shapes;

internal sealed partial class LinkPicker
{
    // All icons share a 24 x 24 view box. No font or external assets required.
    private const string Gear = "M 9.4,4 L 10,2 14,2 14.6,4 16.2,4.7 18.1,3.8 20.2,5.9 19.3,7.8 20,9.4 22,10 22,14 20,14.6 19.3,16.2 20.2,18.1 18.1,20.2 16.2,19.3 14.6,20 14,22 10,22 9.4,20 7.8,19.3 5.9,20.2 3.8,18.1 4.7,16.2 4,14.6 2,14 2,10 4,9.4 4.7,7.8 3.8,5.9 5.9,3.8 7.8,4.7 Z M 15.5,12 A 3.5,3.5 0 1 1 8.5,12 A 3.5,3.5 0 1 1 15.5,12";
    private const string Cross = "M5,5 L19,19 M19,5 L5,19";
    private const string CopySymbol = "M8,8 H19 Q21,8 21,10 V19 Q21,21 19,21 H10 Q8,21 8,19 Z M16,5 Q16,3 14,3 H5 Q3,3 3,5 V14 Q3,16 5,16";
    private const string NewBrowser = "M12,20 H4 Q2,20 2,18 V6 Q2,4 4,4 H20 Q22,4 22,6 V11 M2,9 H22 M6,6.6 H6.1 M9,6.6 H9.1 M18,13 V21 M14,17 H22";
    private const string Pencil = "M4,16 L16,4 Q18,2 20,4 Q22,6 20,8 L8,20 3,21 Z M14,6 L18,10";
    private const string Trash = "M3,6 H21 M9,6 V3 H15 V6 M6,6 L7,21 H17 L18,6 M10,10 V17 M14,10 V17";
    private const string Plus = "M5,12 H19 M12,5 V19";
    private const string Tick = "M4,12 L10,18 20,6";
    private const string Up = "M5,15 L12,8 19,15";
    private const string Down = "M5,9 L12,16 19,9";
    private const string Bookmark = "M5,21 V5 Q5,3 7,3 H17 Q19,3 19,5 V21 L12,16 Z";
    private const string SiteIcon = "M22,12 A10,10 0 1 1 2,12 A10,10 0 1 1 22,12 M2,12 H22 M12,2 C6,7 6,17 12,22 C18,17 18,7 12,2";
    private const string SectionIcon = "M2,7 Q2,5 4,5 H10 L13,8 H20 Q22,8 22,10 V18 Q22,20 20,20 H4 Q2,20 2,18 Z";
    private const string PageIcon = "M5,3 H14 L19,8 V21 H5 Z M14,3 V8 H19 M9,12 H15 M9,16 H14";
    private const string OnceIcon = "M22,12 A10,10 0 1 1 2,12 A10,10 0 1 1 22,12 M12,6 V12 L16,14";
    private const string SearchIcon = "M17,10 A7,7 0 1 1 3,10 A7,7 0 1 1 17,10 M15,15 L21,21";
    private const string AppIconShape = "M4,4 H20 Q22,4 22,6 V18 Q22,20 20,20 H4 Q2,20 2,18 V6 Q2,4 4,4 Z M2,9 H22 M6,6.6 H6.1 M9,6.6 H9.1";
    private const string AskIcon = "M22,12 A10,10 0 1 1 2,12 A10,10 0 1 1 22,12 M9,9 C9,5 16,5 15,9 C15,11 12,11 12,14 M12,17 L12,17.2";
    private const string DragIcon = "M8,5 H9 M15,5 H16 M8,12 H9 M15,12 H16 M8,19 H9 M15,19 H16";
    private const string ImportIcon = "M12,3 V15 M7,10 L12,15 17,10 M4,15 V20 H20 V15";
    private const string ExportIcon = "M12,15 V3 M7,8 L12,3 17,8 M4,15 V20 H20 V15";

    private static Viewbox Symbol(string data, Brush color, double size)
    {
        var path = new Path { Data = Geometry.Parse(data), Stroke = color, StrokeThickness = 1.8,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round };
        var canvas = new Canvas { Width = 24, Height = 24 };
        canvas.Children.Add(path);
        return new Viewbox { Child = canvas, Width = size, Height = size,
            VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
    }

    private Button IconButton(string id, string label, string data, Action handler)
    {
        var button = SmallButton(id, label, handler);
        button.Width = button.Height = 34;
        button.Content = Symbol(data, text, 19);
        button.ToolTip = label;
        return button;
    }

    private void StyleWindow(Window window, bool resize)
    {
        window.WindowStyle = WindowStyle.None;
        window.ResizeMode = resize ? ResizeMode.CanResize : ResizeMode.NoResize;
        if (resize)
            WindowChrome.SetWindowChrome(window, new WindowChrome { CaptionHeight = 0, CornerRadius = new CornerRadius(0),
                ResizeBorderThickness = new Thickness(5), GlassFrameThickness = new Thickness(0), UseAeroCaptionButtons = false });
        window.SourceInitialized += delegate {
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            int round = 2, noBorder = -2;
            DwmSetWindowAttribute(hwnd, 33, ref round, sizeof(int));
            if (!SystemParameters.HighContrast) DwmSetWindowAttribute(hwnd, 34, ref noBorder, sizeof(int));
        };
        window.Resources[typeof(ToolTip)] = HintStyle();
        window.Resources[typeof(ScrollBar)] = ScrollStyle();
        window.Resources[typeof(TextBox)] = FieldStyle();
    }

    private Style HintStyle()
    {
        var style = new Style(typeof(ToolTip));
        var shell = new FrameworkElementFactory(typeof(Border));
        shell.SetValue(Border.CornerRadiusProperty,new CornerRadius(7));
        shell.SetValue(Border.PaddingProperty,new Thickness(10,6,10,6));
        shell.SetValue(Border.BackgroundProperty,tile);
        shell.SetValue(Border.BorderBrushProperty,border);
        shell.SetValue(Border.BorderThicknessProperty,new Thickness(1));
        var label = new FrameworkElementFactory(typeof(TextBlock));
        label.SetValue(TextBlock.TextWrappingProperty,TextWrapping.Wrap);
        label.SetValue(TextBlock.TextProperty,new TemplateBindingExtension(ContentControl.ContentProperty));
        shell.AppendChild(label);
        style.Setters.Add(new Setter(Control.TemplateProperty,new ControlTemplate(typeof(ToolTip)) { VisualTree=shell }));
        style.Setters.Add(new Setter(Control.ForegroundProperty, text));
        style.Setters.Add(new Setter(Control.BackgroundProperty, tile));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, border));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(10,6,10,6)));
        style.Setters.Add(new Setter(Control.FontSizeProperty, 13.0));
        style.Setters.Add(new Setter(FrameworkElement.MaxWidthProperty, 380.0));
        return style;
    }

    private DockPanel Header(Window window, string title, Action<string> changeLanguage = null)
    {
        var head = new DockPanel { LastChildFill = true, Margin = new Thickness(0,0,0,12), Background = Brushes.Transparent };
        head.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e) {
            if (e.ButtonState == MouseButtonState.Pressed) { e.Handled = true; window.DragMove(); }
        };
        var mark = new Image { Width = 54, Height = 42, Source = PublisherMark(), Cursor = Cursors.Hand,
            Focusable = true, ToolTip = "Red Rat in Hat  ·  redratinhat.com" };
        AutomationProperties.SetName(mark, T("Сайт Red Rat in Hat", "Red Rat in Hat website"));
        RenderOptions.SetBitmapScalingMode(mark, BitmapScalingMode.HighQuality);
        mark.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e) {
            e.Handled = true;
            mark.CaptureMouse();
        };
        mark.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e) {
            if (!mark.IsMouseCaptured) return;
            e.Handled = true;
            mark.ReleaseMouseCapture();
            Point point = e.GetPosition(mark);
            if (new Rect(mark.RenderSize).Contains(point)) VisitPublisher(window);
        };
        mark.KeyDown += delegate(object sender, KeyEventArgs e) {
            if (e.Key != Key.Enter && e.Key != Key.Space) return;
            e.Handled = true;
            if (!e.IsRepeat) VisitPublisher(window);
        };
        mark.Name = "Publisher";
        HoverHint(mark);
        var stamp = new Border { Child = mark, Margin = new Thickness(14,0,0,0), CornerRadius = new CornerRadius(5),
            Background = dark ? Brushes.Transparent : Paint("#101318", "#101318", SystemColors.WindowBrush) };
        DockPanel.SetDock(stamp,Dock.Right);
        head.Children.Add(stamp);
        var close = IconButton("CloseWindow", T("Закрыть", "Close"), Cross, window.Close);
        close.ToolTip = T("Закрыть", "Close") + "   ·   Esc";
        AutomationProperties.SetAcceleratorKey(close, "Esc");
        DockPanel.SetDock(close, Dock.Right);
        head.Children.Add(close);
        if (window == this)
        {
            var settings = IconButton("Settings", T("Настройки", "Settings"), Gear, ShowSettings);
            settings.Margin = new Thickness(0,0,5,0);
            settings.ToolTip = T("Настройки", "Settings") + "   ·   Ctrl+,";
            AutomationProperties.SetAcceleratorKey(settings, "Ctrl+,");
            DockPanel.SetDock(settings, Dock.Right);
            head.Children.Add(settings);
            changeLanguage = SwitchLanguage;
        }
        if (changeLanguage != null)
        {
            var languages = LanguageButton(changeLanguage);
            DockPanel.SetDock(languages, Dock.Right);
            head.Children.Add(languages);
        }
        if (window == this)
        {
            var search = SearchButton();
            DockPanel.SetDock(search,Dock.Right);
            head.Children.Add(search);
        }
        var wordmark = new TextBlock { FontSize = title == null ? 23 : 19, FontWeight = FontWeights.Bold,
            VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        wordmark.Inlines.Add(new System.Windows.Documents.Run("Link") { Foreground = text });
        wordmark.Inlines.Add(new System.Windows.Documents.Run("Picker") { Foreground = accent });
        if (title != null)
            wordmark.Inlines.Add(new System.Windows.Documents.Run("   /   " + title) { Foreground = muted, FontSize = 15, FontWeight = FontWeights.Normal });
        head.Children.Add(wordmark);
        return head;
    }

    private void DialogHead(Window window, DockPanel root, Action<string> changeLanguage = null)
    {
        Above(root, Header(window, AutomationProperties.GetName(window), changeLanguage));
        Above(root, new Border { Background = border, Height = 1, Margin = new Thickness(0,0,0,14) });
    }

    internal static string PublisherUrl { get { return T("https://redratinhat.com/ru/", "https://redratinhat.com/"); } }

    internal void VisitPublisher(Window owner)
    {
        // Calling the system HTTP handler here could open a second copy of this chooser.
        var list = prefs.Choices(browsers ?? Browsers.Find("https"));
        Route rule = prefs.Match(new Uri(PublisherUrl), "linkpicker");
        if (rule != null && (rule.Ask || rule.PendingProfile != null))
        {
            if (sourceApp == "linkpicker" && url == PublisherUrl) return;
            var chooser = new LinkPicker(PublisherUrl, new Uri(PublisherUrl), browsers, dark, settingsPath, "linkpicker", prefs);
            if (owner.IsVisible) chooser.Owner = owner;
            chooser.ShowDialog();
            return;
        }
        Destination item = rule == null ? list.Find(x => !x.Entry.Hidden) : Preferences.Resolve(rule, list);
        if (item != null)
        {
            try { item.Browser.Open(PublisherUrl, item.LaunchProfile(true), rule != null && rule.Private); return; }
            catch (Exception) { }
        }
        MessageBox.Show(owner, T("Выберите доступный браузер для сайта RRH в настройках.", "Choose an available browser for RRH in Settings."), AppTitle);
    }

    private void TextActions(TextBox field)
    {
        var menu = DropMenu(field);
        menu.Placement = PlacementMode.MousePoint;
        menu.Width = 210;
        if (!field.IsReadOnly) menu.Items.Add(Option(T("Вырезать", "Cut"), null, Pencil, false, field.Cut));
        menu.Items.Add(Option(T("Копировать", "Copy"), null, CopySymbol, false, delegate {
            if (field == fullUrl) CopyLink(); else field.Copy();
        }));
        if (!field.IsReadOnly) menu.Items.Add(Option(T("Вставить", "Paste"), null, PageIcon, false, field.Paste));
        menu.Items.Add(Option(T("Выделить всё", "Select all"), null, Tick, false, field.SelectAll));
        field.ContextMenu = menu;
    }

    private ContextMenu DropMenu(FrameworkElement owner)
    {
        var menu = new ContextMenu { PlacementTarget = owner, Placement = PlacementMode.Bottom, VerticalOffset = 4,
            Background = tile, Foreground = text, BorderBrush = border, BorderThickness = new Thickness(1),
            FontFamily = FontFamily, FontSize = 13, HasDropShadow = false, MaxHeight = Math.Min(420,SystemParameters.WorkArea.Height*.65),
            Width = Math.Min(SystemParameters.WorkArea.Width - 40, Math.Max(340,owner.ActualWidth)) };
        var shell = new FrameworkElementFactory(typeof(Border));
        shell.SetValue(Border.BackgroundProperty, tile);
        shell.SetValue(Border.BorderBrushProperty, border);
        shell.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        shell.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
        shell.SetValue(Border.PaddingProperty, new Thickness(5));
        var viewer = new FrameworkElementFactory(typeof(ScrollViewer));
        viewer.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Auto);
        viewer.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled);
        viewer.SetValue(UIElement.FocusableProperty, false);
        viewer.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));
        shell.AppendChild(viewer);
        menu.Template = new ControlTemplate(typeof(ContextMenu)) { VisualTree = shell };
        menu.Resources[typeof(ToolTip)] = HintStyle();
        menu.Resources[typeof(ScrollBar)] = ScrollStyle();
        return menu;
    }

    private MenuItem Option(string name, string detail, string icon, bool selected, Action choose, Browser browser = null)
    {
        var frame = new FrameworkElementFactory(typeof(Border));
        frame.SetValue(Border.CornerRadiusProperty, new CornerRadius(5));
        frame.SetValue(Border.PaddingProperty, new Thickness(10,8,10,8));
        frame.Name = "Surface";
        frame.SetValue(Border.BackgroundProperty, selected ? active : Brushes.Transparent);
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(ContentPresenter.ContentProperty, new TemplateBindingExtension(HeaderedItemsControl.HeaderProperty));
        frame.AppendChild(presenter);
        var template = new ControlTemplate(typeof(MenuItem)) { VisualTree = frame };
        var highlighted = new Trigger { Property = MenuItem.IsHighlightedProperty, Value = true };
        highlighted.Setters.Add(new Setter(Border.BackgroundProperty, hover, "Surface"));
        template.Triggers.Add(highlighted);
        var row = new DockPanel();
        FrameworkElement glyph = browser == null ? Symbol(icon, selected ? accent : muted, 18) : BrowserIcon(browser,21,10);
        glyph.Margin = new Thickness(0,0,10,0);
        row.Children.Add(glyph);
        if (selected)
        {
            var check = Symbol(Tick,accent,18);
            check.Margin = new Thickness(8,0,0,0);
            DockPanel.SetDock(check,Dock.Right);
            row.Children.Add(check);
        }
        var labels = new StackPanel();
        labels.Children.Add(new TextBlock { Text = name, Foreground = text, FontSize = 13,
            FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
        if (detail != null) labels.Children.Add(new TextBlock { Text = detail, Foreground = muted, FontSize = 12.5,
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,2,0,0) });
        row.Children.Add(labels);
        var entry = new MenuItem { Header = row, Template = template, IsChecked = selected,
            FocusVisualStyle = null, Margin = new Thickness(0,1,0,1) };
        AutomationProperties.SetName(entry, name + (detail == null ? "" : " " + detail));
        entry.Click += delegate { choose(); };
        return entry;
    }
}
