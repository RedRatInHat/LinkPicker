using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

internal sealed partial class LinkPicker
{
    private readonly Uri address;
    private readonly string settingsPath;
    private Preferences prefs;
    private List<Destination> destinations;
    private Route scope;
    private Button scopeButton, expandButton;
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
        Action refresh = delegate {
            bool hot = button.IsKeyboardFocused || button.IsMouseOver;
            button.Background = hot ? hover : tile;
            button.BorderBrush = hot ? accent : border;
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

    private static void Caption(Button button, string caption)
    {
        ((TextBlock)button.Content).Text = caption;
        AutomationProperties.SetName(button, caption);
    }

    private void AddressBar(StackPanel root)
    {
        var bar = new DockPanel { Margin = new Thickness(0,9,0,4) };
        var copy = SmallButton("CopyLink", T("Копировать", "Copy link"), CopyLink);
        copy.ToolTip = T("Копировать всю ссылку", "Copy full URL") + "  ·  Ctrl+C";
        AutomationProperties.SetAcceleratorKey(copy, "Ctrl+C");
        copy.Margin = new Thickness(6,0,0,0);
        DockPanel.SetDock(copy, Dock.Right);
        bar.Children.Add(copy);
        expandButton = SmallButton("ShowUrl", T("Весь URL", "Full URL"), ToggleUrl);
        DockPanel.SetDock(expandButton, Dock.Right);
        bar.Children.Add(expandButton);
        string origin = DisplayOrigin(address);
        bar.Children.Add(new TextBlock { Text = origin, Foreground = muted, FontFamily = new FontFamily("Consolas"),
            FontSize = 14, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = origin, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0,0,6,0) });
        root.Children.Add(bar);
        fullUrl = new TextBox { Name = "FullUrl", IsReadOnly = true, Text = url, Foreground = text, Background = tile,
            BorderBrush = border, FontFamily = new FontFamily("Consolas"), FontSize = 14, Padding = new Thickness(7),
            TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 100,
            Visibility = Visibility.Collapsed, Margin = new Thickness(0,4,0,1) };
        AutomationProperties.SetName(fullUrl, T("Полный адрес", "Full URL"));
        root.Children.Add(fullUrl);
    }

    private void ResizeChoices()
    {
        double extra = fullUrl.Visibility == Visibility.Visible ? 105 : 0;
        scroll.MaxHeight = Math.Max(72, Math.Min(SystemParameters.WorkArea.Height - 334 - extra, 408 - extra));
    }

    private void ToggleUrl()
    {
        bool expand = fullUrl.Visibility != Visibility.Visible;
        fullUrl.Visibility = expand ? Visibility.Visible : Visibility.Collapsed;
        Caption(expandButton,
            expand ? T("Свернуть", "Hide URL") : T("Весь URL", "Full URL"));
        ResizeChoices();
    }

    private void PickerFooter(StackPanel root)
    {
        scopeButton = SmallButton("Scope", "", ChooseScope);
        scopeButton.Margin = new Thickness(0,12,0,0);
        scopeButton.IsEnabled = address.UserInfo.Length == 0;
        ((TextBlock)scopeButton.Content).HorizontalAlignment = HorizontalAlignment.Left;
        SetScope(null);
        root.Children.Add(scopeButton);
        var footer = new DockPanel { Margin = new Thickness(0,10,0,0) };
        Button add = null;
        add = SmallButton("AddBrowser", T("+  Браузер", "+  Browser"), delegate { Manage(add); });
        add.ToolTip = T("Добавить браузер из файла или убрать добавленный вручную", "Add or remove a browser executable");
        DockPanel.SetDock(add, Dock.Right);
        footer.Children.Add(add);
        status = new TextBlock { Foreground = muted, FontSize = 12, VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,0,5,0) };
        footer.Children.Add(status);
        root.Children.Add(footer);
        reset = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        reset.Tick += delegate { reset.Stop(); DefaultStatus(); };
        Closed += delegate { reset.Stop(); };
        DefaultStatus();
    }

    private void DefaultStatus()
    {
        status.Foreground = muted;
        status.Text = T("Alt + клик   Инкогнито      Esc   Отмена", "Alt + click   Private      Esc   Cancel");
    }

    private void Notice(string message)
    {
        reset.Stop();
        status.Text = message;
        status.Foreground = accent;
        reset.Start();
    }

    private void CopyLink()
    {
        try
        {
            CopyText(url);
            Notice(T("Ссылка скопирована", "Link copied"));
        }
        catch (Exception) { Notice(T("Буфер обмена занят. Повторите.", "Clipboard busy. Try again.")); }
    }

    internal bool Shortcut(Key key, ModifierKeys modifiers)
    {
        if (modifiers != ModifierKeys.Control) return false;
        if (key == Key.C && url != null) { CopyLink(); return true; }
        if (key == Key.OemComma) { ShowSettings(); return true; }
        return false;
    }

    private void SetScope(Route value)
    {
        scope = value;
        string label = value == null ? T("Запомнить выбор для…", "Remember choice for…") : value.Label;
        Caption(scopeButton, "▾   " + label);
        scopeButton.ToolTip = value == null ? T("Запомнить выбор для сайта, раздела или страницы", "Remember a site, section or page") : label;
    }

    internal ContextMenu ScopeMenu()
    {
        var menu = new ContextMenu { PlacementTarget = scopeButton, Placement = PlacementMode.Bottom,
            MaxWidth = Math.Min(650, SystemParameters.WorkArea.Width - 40) };
        var once = new MenuItem { Header = T("Только сейчас", "Just once"), IsChecked = scope == null };
        once.Click += delegate { SetScope(null); };
        menu.Items.Add(once);
        menu.Items.Add(new Separator());
        menu.Items.Add(new MenuItem { Header = T("Запомнить браузер и режим для…", "Remember browser and mode for…"), IsEnabled = false });
        foreach (Route value in Route.Scopes(address))
        {
            Route existing = prefs.Routes.Find(r => r.SameScope(value));
            Destination target = Preferences.Resolve(existing, destinations);
            string label = value.Label;
            if (target != null) label += "  →  " + target.Title + (existing.Private ? T("  ·  Инкогнито", "  ·  Private") : "");
            var option = new MenuItem { Header = new TextBlock { Text = label, TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = Math.Min(540, SystemParameters.WorkArea.Width - 125) }, ToolTip = label,
                IsChecked = scope != null && scope.SameScope(value) };
            option.Click += delegate { SetScope(value); };
            menu.Items.Add(option);
        }
        return menu;
    }

    private void ChooseScope() { ScopeMenu().IsOpen = true; }

    internal bool TryAutoOpen()
    {
        Route rule = prefs.Match(address);
        if (rule == null) return false;
        Destination item = Preferences.Resolve(rule, destinations);
        if (item != null)
        {
            try
            {
                item.Browser.Open(url, item.LaunchProfile(true), rule.Private);
                return true;
            }
            catch (Exception) { }
        }
        Notice(T("Профиль правила недоступен", "Rule destination unavailable"));
        return false;
    }
}
