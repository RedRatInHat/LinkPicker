using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

internal sealed partial class LinkPicker
{
    private readonly Uri address;
    private readonly string sourceApp;
    private readonly string settingsPath;
    private Preferences prefs;
    private List<Destination> destinations;
    private Route scope;
    private Button scopeButton, copyButton;
    private TextBlock scopeLabel;
    private TextBox fullUrl;
    private TextBlock status;
    private DispatcherTimer reset;
    internal Action<string> CopyText = Clipboard.SetText;

    private Button SmallButton(string id, string caption, Action handler)
    {
        var label = new TextBlock { Text = caption, Margin = new Thickness(9,0,9,0), VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        var button = new Button { Name = id, Content = label, Height = 30, Foreground = text, Cursor = Cursors.Hand,
            FontSize = 13, Template = ButtonTemplate(6), FocusVisualStyle = null, BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(button, caption);
        HoverHint(button);
        Action refresh = delegate {
            bool hot = button.IsKeyboardFocused || button.IsMouseOver;
            bool primary = id == "Save";
            bool selected = button.Tag is bool && (bool)button.Tag;
            button.Background = primary ? primaryFill : selected ? active : hot ? hover : tile;
            button.BorderBrush = primary ? (hot ? text : button.Background) : hot || selected ? accent : border;
            button.Opacity = button.IsEnabled ? 1 : .45;
        };
        button.MouseEnter += delegate { refresh(); };
        button.MouseLeave += delegate { refresh(); };
        button.GotKeyboardFocus += delegate { refresh(); };
        button.LostKeyboardFocus += delegate { refresh(); };
        button.IsEnabledChanged += delegate { refresh(); };
        button.Click += delegate { handler(); };
        refresh();
        return button;
    }

    private void AddressBar(StackPanel root)
    {
        var bar = new DockPanel { Margin = new Thickness(0,10,0,6) };
        string label = address.IsFile ? T("Копировать путь", "Copy path") : T("Копировать ссылку", "Copy link");
        copyButton = IconButton("CopyLink", label, CopySymbol, CopyLink);
        copyButton.ToolTip = label + "   ·   Ctrl+C";
        AutomationProperties.SetAcceleratorKey(copyButton, "Ctrl+C");
        copyButton.Margin = new Thickness(8,0,0,0);
        copyButton.Height = copyButton.Width = 38;
        copyButton.VerticalAlignment = VerticalAlignment.Top;
        DockPanel.SetDock(copyButton, Dock.Right);
        bar.Children.Add(copyButton);
        fullUrl = new TextBox { Name = "FullUrl", IsReadOnly = true, Text = url, Foreground = text,
            Background = Brushes.Transparent, BorderThickness = new Thickness(0), FocusVisualStyle = null,
            FontFamily = new FontFamily("Consolas"), FontSize = 14, VerticalContentAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 108 };
        TextActions(fullUrl);
        AutomationProperties.SetName(fullUrl, address.IsFile ? T("Путь к файлу", "File path") : T("Полный адрес", "Full URL"));
        var field = new Border { Background = tile, BorderBrush = border, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7), Padding = new Thickness(8,5,6,5), MinHeight = 38, Child = fullUrl };
        fullUrl.GotKeyboardFocus += delegate { field.BorderBrush = accent; };
        fullUrl.LostKeyboardFocus += delegate { field.BorderBrush = border; };
        bar.SizeChanged += delegate { ResizeChoices(bar.ActualHeight); };
        bar.Children.Add(field);
        root.Children.Add(bar);
    }

    private void ResizeChoices(double barHeight)
    {
        scroll.MaxHeight = Math.Max(72, Math.Min(SystemParameters.WorkArea.Height - 244 - barHeight, 420 - barHeight));
    }

    private Button Selector(string id, string label, string icon, Action handler, out TextBlock value)
    {
        var button = SmallButton(id, label, handler);
        button.Height = 36;
        var body = new DockPanel { Margin = new Thickness(11,0,11,0) };
        var marker = Symbol(icon, muted, 17);
        marker.Margin = new Thickness(0,0,10,0);
        body.Children.Add(marker);
        var arrow = Symbol(Down, muted, 16);
        arrow.Margin = new Thickness(6,0,0,0);
        DockPanel.SetDock(arrow, Dock.Right);
        body.Children.Add(arrow);
        value = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis };
        body.Children.Add(value);
        button.Content = body;
        return button;
    }

    private void PickerFooter(StackPanel root)
    {
        var footer = new DockPanel { Margin = new Thickness(0,12,0,0), LastChildFill = !address.IsFile };
        Button add = null;
        add = IconButton("AddBrowser", T("Добавить браузер", "Add browser"), NewBrowser, delegate { Manage(add); });
        add.ToolTip = T("Добавить браузер или убрать добавленный вручную", "Add or remove a browser executable");
        add.Width = add.Height = 36;
        add.Margin = new Thickness(8,0,0,0);
        DockPanel.SetDock(add, Dock.Right);
        footer.Children.Add(add);
        if (!address.IsFile)
        {
            scopeButton = Selector("Scope", "", Bookmark, ChooseScope, out scopeLabel);
            scopeButton.IsEnabled = address.UserInfo.Length == 0;
            SetScope(null);
            footer.Children.Add(scopeButton);
        }
        root.Children.Add(footer);
        status = new TextBlock { Foreground = text, FontSize = 13, TextWrapping = TextWrapping.Wrap,
            Visibility = Visibility.Collapsed, Margin = new Thickness(0,9,0,0) };
        root.Children.Add(status);
        reset = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        reset.Tick += delegate {
            reset.Stop();
            status.Visibility = Visibility.Collapsed;
            copyButton.Content = Symbol(CopySymbol, text, 19);
        };
    }

    private void Notice(string message)
    {
        reset.Stop();
        status.Text = message;
        status.Visibility = Visibility.Visible;
        reset.Start();
    }

    private void CopyLink()
    {
        try
        {
            CopyText(url);
            reset.Stop();
            status.Visibility = Visibility.Collapsed;
            copyButton.Content = Symbol(Tick, accent, 20);
            reset.Start();
        }
        catch (Exception) { Notice(T("Буфер обмена занят. Повторите.", "Clipboard busy. Try again.")); }
    }

    internal bool Shortcut(Key key, ModifierKeys modifiers)
    {
        if (modifiers != ModifierKeys.Control) return false;
        if (key == Key.F && pickerSearch != null) { BeginSearch(); return true; }
        if (key == Key.C && url != null) { CopyLink(); return true; }
        if (key == Key.OemComma) { ShowSettings(); return true; }
        return false;
    }

    private void SetScope(Route value)
    {
        scope = value;
        string label = value == null ? T("Запомнить выбор для…", "Remember choice for…") :
            (sourceApp == null ? "" : SourceApp.Label(value.Source) + "  ·  ") + value.Label;
        scopeLabel.Text = label;
        scopeLabel.Foreground = text;
        scopeButton.Tag = value != null;
        scopeButton.BorderBrush = value == null ? border : accent;
        scopeButton.Background = value == null ? tile : active;
        AutomationProperties.SetName(scopeButton, label);
        scopeButton.ToolTip = value == null ? T("Запомнить выбор для сайта, раздела или страницы", "Remember a site, section or page") : label;
    }

    internal ContextMenu ScopeMenu()
    {
        var menu = DropMenu(scopeButton);
        menu.Items.Add(Option(T("Только сейчас", "Just once"), null, OnceIcon, scope == null, delegate { SetScope(null); }));
        if (sourceApp != null) AddScopes(menu,sourceApp);
        AddScopes(menu,null);
        return menu;
    }

    private void AddScopes(ContextMenu menu, string source)
    {
        foreach (Route value in Route.Scopes(address))
        {
            value.Source = source;
            string kind = value.Exact ? T("Только эта страница", "This page only") :
                value.Path == "/" ? T("Весь сайт", "Entire site") : T("Раздел и вложенные страницы", "Section and child pages");
            if (sourceApp != null)
            {
                if (!value.Exact && value.Path != "/") kind = T("Весь раздел", "Entire section");
                kind = SourceApp.Label(source) + "  ·  " + kind;
            }
            string icon = value.Exact ? PageIcon : value.Path == "/" ? SiteIcon : SectionIcon;
            Route existing = prefs.Routes.Find(r => r.SameScope(value));
            Destination target = Preferences.Resolve(existing, destinations);
            string detail = value.DisplayAddress + (existing != null && existing.Ask ? "   →   " + AskLabel :
                existing != null && existing.PendingProfile != null ? "   →   " + PendingLabel :
                target == null ? "" : "   →   " + target.Title +
                (existing.Private ? T("  ·  Инкогнито", "  ·  Private") : ""));
            menu.Items.Add(Option(kind, detail, icon, scope != null && scope.SameScope(value), delegate { SetScope(value); }));
        }
    }

    private void ChooseScope() { ScopeMenu().IsOpen = true; }

    private static bool TryOpenRule(string link, Route rule, List<Destination> options)
    {
        Destination item = Preferences.Resolve(rule, options);
        if (item != null)
        {
            try
            {
                item.Browser.Open(link, item.LaunchProfile(true), rule.Private);
                return true;
            }
            catch (Exception) { }
        }
        return false;
    }

    private void Unavailable(Route rule)
    {
        Notice(rule.PendingProfile != null ? PendingLabel : T("Профиль правила недоступен", "Rule destination unavailable"));
    }

    internal bool TryAutoOpen()
    {
        Route rule = prefs.Match(address, sourceApp);
        if (rule == null || rule.Ask) return false;
        if (TryOpenRule(url, rule, destinations)) return true;
        Unavailable(rule);
        return false;
    }
}
