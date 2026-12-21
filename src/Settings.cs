using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

internal sealed partial class LinkPicker
{
    private bool SaveSettings(Preferences draft, Window owner)
    {
        try
        {
            if (settingsPath != null) draft.Save(settingsPath);
            prefs = draft;
            return true;
        }
        catch (Exception ex)
        {
            string reason = ex is InvalidOperationException ?
                T("Настройки изменились в другом окне. Откройте настройки заново.",
                  "Settings changed in another window. Reopen Settings.") :
                T("Не удалось сохранить настройки. Проверьте файл.", "Could not save settings. Check the file.");
            MessageBox.Show(owner, reason + Environment.NewLine + settingsPath, AppTitle, MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
    }

    private Window Dialog(Window owner, string title, int width, int height)
    {
        var dialog = new Window {
            Title = title + "  ·  " + AppTitle, Background = Background, Foreground = text, FontFamily = FontFamily,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false, UseLayoutRounding = true,
            Width = Math.Min(width, SystemParameters.WorkArea.Width), MinWidth = Math.Min(460, SystemParameters.WorkArea.Width),
            Height = Math.Min(height, SystemParameters.WorkArea.Height), MinHeight = Math.Min(340, SystemParameters.WorkArea.Height)
        };
        AutomationProperties.SetName(dialog,title);
        StyleWindow(dialog, true);
        if (owner.IsVisible) dialog.Owner = owner;
        return dialog;
    }

    private TextBlock Note(string caption)
    {
        return new TextBlock { Text = caption, FontSize = 13, Foreground = muted, TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0,5,0,9) };
    }

    private TextBlock FieldLabel(string caption)
    {
        return new TextBlock { Text = caption, FontSize = 14, Foreground = text, FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0,0,0,7) };
    }

    private TextBox Input(string id, string label, string value)
    {
        var field = new TextBox { Name = id, Text = value, Background = Background, Foreground = text, BorderBrush = border,
            FontSize = 14, Padding = new Thickness(7,4,7,4), VerticalContentAlignment = VerticalAlignment.Center,
            Height = 32, VerticalAlignment = VerticalAlignment.Center };
        TextActions(field);
        AutomationProperties.SetName(field, label);
        return field;
    }

    private StackPanel DialogActions(Window owner, string label, Action save)
    {
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0,14,0,0) };
        DockPanel.SetDock(actions, Dock.Bottom);
        var cancel = SmallButton("Cancel", T("Отмена", "Cancel"), delegate { owner.Close(); });
        cancel.IsCancel = true;
        cancel.MinWidth = 94;
        var apply = SmallButton("Save", label, save);
        apply.Foreground = SystemParameters.HighContrast ? SystemColors.HighlightTextBrush : Brushes.White;
        apply.Height = cancel.Height = 36;
        apply.FontWeight = FontWeights.SemiBold;
        apply.MinWidth = 112;
        apply.Margin = new Thickness(8,0,0,0);
        actions.Children.Add(cancel);
        actions.Children.Add(apply);
        return actions;
    }

    private Border Card(UIElement content)
    {
        return new Border { Background = tile, BorderBrush = border, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8), Padding = new Thickness(12,9,12,9), Margin = new Thickness(0,0,0,6), Child = content };
    }

    private void ShowSettings()
    {
        if (settingsPath != null) prefs = Preferences.Load(settingsPath);
        if (prefs.LoadFailed)
        {
            MessageBox.Show(this, T("Ошибка чтения настроек. Файл сохранён без изменений.", "Settings could not be read. The file was left intact.") +
                Environment.NewLine + settingsPath, AppTitle, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (browsers == null || settingsPath != null) browsers = Browsers.Find(scheme ?? "https");
        var dialog = SettingsWindow(prefs.Draft(), browsers);
        dialog.ShowDialog();
        if (address != null) { SetScope(null); Fill(browsers); }
    }

    internal Window SettingsWindow(Preferences draft, List<Browser> available)
    {
        var options = draft.Choices(available);
        var window = Dialog(this, T("Настройки", "Settings"), 674, 560);
        var root = new DockPanel { Margin = new Thickness(20,18,20,16) };
        DialogHead(window, root);
        var tabs = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Columns = 2 };
        DockPanel.SetDock(tabs, Dock.Top);
        root.Children.Add(tabs);
        root.Children.Add(DialogActions(window, T("Сохранить", "Save"), delegate {
            draft.SetOrder(options);
            if (SaveSettings(draft, window)) window.Close();
        }));
        var page = new DockPanel { Margin = new Thickness(0,8,0,0) };
        root.Children.Add(page);
        Button profiles = null, rules = null;
        Action<bool> select = delegate(bool showRules) {
            SegmentState(profiles, !showRules);
            SegmentState(rules, showRules);
            page.Children.Clear();
            if (showRules)
            {
                draft.SetOrder(options);
                RuleList(window, page, draft, options);
            }
            else ProfileList(page, options);
        };
        profiles = SmallButton("ProfilesTab", T("Браузеры и профили", "Browsers and profiles"), delegate { select(false); });
        rules = SmallButton("RulesTab", T("Правила", "Rules"), delegate { select(true); });
        profiles.Height = rules.Height = 38;
        rules.Margin = new Thickness(8,0,0,0);
        rules.ToolTip = T("Удерживайте Shift при открытии ссылки для разового выбора", "Hold Shift when opening a link to choose manually once");
        tabs.Children.Add(profiles);
        tabs.Children.Add(rules);
        select(false);
        window.Content = root;
        return window;
    }

    private static void Above(DockPanel panel, UIElement child)
    {
        DockPanel.SetDock(child, Dock.Top);
        panel.Children.Add(child);
    }

    private static StackPanel ItemsPanel(DockPanel page)
    {
        var list = new StackPanel { Margin = new Thickness(0,4,5,0) };
        page.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false });
        return list;
    }

    private void ProfileList(DockPanel page, List<Destination> options)
    {
        Above(page, Note(T("Выключите ненужные профили. Стрелками меняйте порядок. Очистите поле имени, чтобы вернуть исходное название.",
            "Turn a profile off to hide it. Use the arrows to move rows. Clear a name to restore the original.")));
        var list = ItemsPanel(page);
        if (options.Count == 0) list.Children.Add(Note(T("Браузеры не найдены.", "No browsers found.")));
        Action<Destination> render = null;
        render = delegate(Destination moved) {
            list.Children.Clear();
            foreach (Destination item in options)
            {
                var row = new DockPanel();
                var show = new CheckBox { Name = "VisibleProfile", IsChecked = !item.Entry.Hidden,
                    VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0,0,10,0),
                    ToolTip = T("Показывать в списке", "Show in picker") };
                StyleSwitch(show);
                AutomationProperties.SetName(show, T("Показывать ", "Show ") + item.Title);
                show.Checked += delegate { item.Entry.Hidden = false; };
                show.Unchecked += delegate { item.Entry.Hidden = true; };
                row.Children.Add(show);
                row.Children.Add(BrowserIcon(item.Browser,24,10));
                Action<int> move = delegate(int delta) {
                    int i = options.IndexOf(item);
                    if (i + delta < 0 || i + delta >= options.Count) return;
                    options.RemoveAt(i);
                    options.Insert(i + delta, item);
                    render(item);
                };
                var up = IconButton("MoveUp", T("Выше", "Move up"), Up, delegate { move(-1); });
                var down = IconButton("MoveDown", T("Ниже", "Move down"), Down, delegate { move(1); });
                up.IsEnabled = item != options.First();
                down.IsEnabled = item != options.Last();
                foreach (Button b in new[] { down, up })
                {
                    string label = (b == up ? T("Выше", "Move up") : T("Ниже", "Move down")) + "  ·  " + item.Title;
                    b.ToolTip = label;
                    AutomationProperties.SetName(b, label);
                    b.Margin = new Thickness(6,0,0,0);
                    b.FontSize = 16;
                    DockPanel.SetDock(b, Dock.Right);
                    row.Children.Add(b);
                }
                var name = Input("ProfileName", T("Имя в списке", "Display name") + " · " + item.Title,
                    item.Entry.Alias ?? item.Original);
                name.MaxLength = 100;
                name.Width = 155;
                name.ToolTip = T("Имя в LinkPicker", "Name in LinkPicker");
                name.TextChanged += delegate {
                    string alias = name.Text.Trim();
                    item.Entry.Alias = alias == "" || alias == item.Original ? null : alias;
                };
                DockPanel.SetDock(name, Dock.Right);
                row.Children.Add(name);
                var title = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0,0,8,0),
                    ToolTip = item.Browser.FileName };
                title.Children.Add(new TextBlock { Text = item.Browser.Name, FontSize = 14, FontWeight = FontWeights.SemiBold,
                    TextTrimming = TextTrimming.CharacterEllipsis });
                if (item.Profile != null) title.Children.Add(new TextBlock { Text = item.Original, Foreground = muted,
                    FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis });
                row.Children.Add(title);
                var card = Card(row);
                list.Children.Add(card);
                if (moved == item) card.Loaded += delegate { card.BringIntoView(); };
            }
        };
        render(null);
    }

    private void RuleList(Window owner, DockPanel page, Preferences draft, List<Destination> options)
    {
        var toolbar = new DockPanel { Margin = new Thickness(0,0,5,4) };
        Above(page, toolbar);
        StackPanel list = null;
        Action render = null;
        Action<Route> edit = delegate(Route current) {
            var form = RuleEditor(owner, current, draft, options);
            form.ShowDialog();
            render();
        };
        var add = IconButton("NewRule", T("Добавить правило", "Add rule"), Plus, delegate { edit(null); });
        add.Margin = new Thickness(12,0,0,0);
        DockPanel.SetDock(add,Dock.Right);
        toolbar.Children.Add(add);
        toolbar.Children.Add(Note(T("Сначала проверяется правило страницы, затем ближайшего раздела, затем всего сайта.",
            "The most specific rule wins. Pages take priority over sections and sites.")));
        list = ItemsPanel(page);
        render = delegate {
            list.Children.Clear();
            if (draft.Routes.Count == 0) list.Children.Add(Note(T("Правил пока нет. При открытии ссылки появится выбор браузера.",
                "No rules yet. LinkPicker will ask each time.")));
            foreach (Route rule in draft.Routes.OrderBy(r => r.Host).ThenBy(r => r.Path).ThenByDescending(r => r.Exact))
            {
                var row = new DockPanel();
                var del = IconButton("DeleteRule", T("Удалить правило", "Delete rule"), Trash, delegate { draft.Routes.Remove(rule); render(); });
                var change = IconButton("EditRule", T("Изменить правило", "Edit rule"), Pencil, delegate { edit(rule); });
                foreach (Button b in new[] { del, change })
                {
                    b.Margin = new Thickness(6,0,0,0);
                    DockPanel.SetDock(b, Dock.Right);
                    row.Children.Add(b);
                }
                Destination item = Preferences.Resolve(rule, options);
                if (item != null) row.Children.Add(BrowserIcon(item.Browser,24,10));
                string target = item == null ? T("Профиль недоступен. Выбор вручную", "Unavailable. Choose manually") : item.Title;
                if (rule.Private) target += T("  ·  Инкогнито", "  ·  Private");
                var label = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                label.Children.Add(new TextBlock { Text = rule.Label, FontSize = 14, FontWeight = FontWeights.SemiBold,
                    ToolTip = rule.Label, TextTrimming = TextTrimming.CharacterEllipsis });
                label.Children.Add(new TextBlock { Text = "→  " + target, Foreground = item == null ? accent : muted,
                    FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = target });
                row.Children.Add(label);
                list.Children.Add(Card(row));
            }
        };
        render();
    }

    internal Window RuleEditor(Window owner, Route current, Preferences draft, List<Destination> options)
    {
        var window = Dialog(owner, current == null ? T("Новое правило", "New rule") : T("Изменить правило", "Edit rule"), 518, 450);
        var panel = new StackPanel();
        panel.Children.Add(FieldLabel(T("Адрес", "Address")));
        string value = current != null ? current.Address :
            (address != null && address.UserInfo.Length == 0 ? Route.Authority(address) + address.AbsolutePath : "");
        var path = Input("RuleAddress", T("Сайт или путь", "Site or path"), value);
        path.Background = tile;
        path.Height = 38;
        path.FontFamily = new FontFamily("Consolas");
        path.ToolTip = T("Адрес без параметров и фрагмента. Поддомены задаются отдельно.",
            "Use an address without a query or fragment. Subdomains are separate.");
        panel.Children.Add(path);
        var modes = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Rows = 1, Margin = new Thickness(0,12,0,0) };
        bool exact = current != null && current.Exact;
        var hint = Note("");
        Button branch = null, page = null;
        Action describe = delegate {
            Route rule = Route.Parse(path.Text, exact);
            bool site = rule != null && rule.Path == "/";
            ((TextBlock)branch.Content).Text = site ? T("Весь сайт", "Entire site") : T("Весь раздел", "Entire section");
            AutomationProperties.SetName(branch, ((TextBlock)branch.Content).Text);
            SegmentState(branch, !exact);
            SegmentState(page, exact);
            hint.Text = rule == null ? T("Например, example.org/work", "Example: example.org/work") :
                exact ? T("Только этот путь. Параметры и фрагмент могут отличаться.", "Only this path. Query strings and fragments may vary.") :
                site ? T("Все страницы этого сайта без поддоменов.", "All pages on this host, excluding subdomains.") :
                    T("Этот раздел и все вложенные страницы.", "This section and all pages under it.");
        };
        branch = SmallButton("Branch", "", delegate { exact = false; describe(); });
        page = SmallButton("PageOnly", T("Только страница", "Page only"), delegate { exact = true; describe(); });
        branch.Height = page.Height = 36;
        page.Margin = new Thickness(6,0,0,0);
        modes.Children.Add(branch);
        modes.Children.Add(page);
        panel.Children.Add(modes);
        hint.Margin = new Thickness(0,7,0,15);
        panel.Children.Add(hint);
        path.TextChanged += delegate { describe(); };
        describe();
        var visible = options.Where(x => !x.Entry.Hidden).ToList();
        Destination selected = current == null ? visible.FirstOrDefault() : Preferences.Resolve(current, visible);
        TextBlock targetLabel;
        Button targets = null;
        targets = Selector("RuleTarget", "", SiteIcon, delegate { targets.ContextMenu.IsOpen = true; }, out targetLabel);
        targets.ContextMenu = DropMenu(targets);
        var priv = new CheckBox { Name = "Private", Content = T("Открывать в режиме инкогнито", "Open in private mode"),
            IsChecked = current != null && current.Private, FontSize = 14, Foreground = text, Height = 30,
            HorizontalContentAlignment = HorizontalAlignment.Stretch };
        var error = Note("");
        error.Margin = new Thickness(0,6,0,0);
        error.Foreground = text;
        error.FontWeight = FontWeights.SemiBold;
        error.Visibility = Visibility.Collapsed;
        Action<string> warn = delegate(string message) {
            error.Text = message;
            error.Visibility = String.IsNullOrEmpty(message) ? Visibility.Collapsed : Visibility.Visible;
            if (error.IsVisible) error.Dispatcher.BeginInvoke(new Action(delegate { error.BringIntoView(); }));
        };
        path.TextChanged += delegate { warn(""); };
        StyleSwitch(priv);
        Action update = delegate {
            var selector = (DockPanel)targets.Content;
            selector.Children.RemoveAt(0);
            FrameworkElement symbol = selected == null ? Symbol(SiteIcon, muted, 18) : BrowserIcon(selected.Browser,21,10);
            symbol.Margin = new Thickness(0,0,10,0);
            selector.Children.Insert(0,symbol);
            targetLabel.Text = selected == null ? T("Выберите профиль", "Choose a profile") : selected.Title;
            AutomationProperties.SetName(targets, T("Браузер или профиль", "Browser or profile") + " · " + targetLabel.Text);
            priv.IsEnabled = selected != null && selected.Browser.PrivateSwitch != null;
            if (!priv.IsEnabled) priv.IsChecked = false;
            priv.ToolTip = priv.IsEnabled ? null : T("Для этого браузера команда инкогнито недоступна.", "Private mode is unavailable for this browser.");
            ToolTipService.SetShowOnDisabled(priv,true);
            targets.IsEnabled = visible.Count > 0;
            warn(visible.Count == 0 ? T("Сначала включите профиль в настройках.", "Show a profile in Settings first.") : "");
        };
        Action populate = delegate {
            var menu = targets.ContextMenu;
            menu.Items.Clear();
            if (targets.ActualWidth > 0) menu.Width = targets.ActualWidth;
            foreach (Destination item in visible)
            {
                menu.Items.Add(Option(item.Primary, item.Subtitle ? item.Browser.Name : null, SiteIcon, item == selected, delegate {
                    selected = item;
                    update();
                },item.Browser));
            }
        };
        targets.ContextMenu.Opened += delegate { populate(); };
        targets.ToolTip = T("Выберите профиль", "Choose a profile");
        populate();
        update();
        panel.Children.Add(FieldLabel(T("Браузер и профиль", "Browser and profile")));
        panel.Children.Add(targets);
        var mode = Card(priv);
        mode.Margin = new Thickness(0,12,0,0);
        panel.Children.Add(mode);
        panel.Children.Add(error);
        var root = new DockPanel { Margin = new Thickness(20,16,20,16) };
        DialogHead(window, root);
        root.Children.Add(DialogActions(window, T("Готово", "Done"), delegate {
            Route rule = Route.Parse(path.Text, exact);
            if (rule == null) { warn(T("Уберите логин, параметры и фрагмент из адреса.", "Remove credentials, query and fragment.")); return; }
            if (selected == null) { warn(T("Выберите видимый профиль.", "Select a visible profile.")); return; }
            if (draft.Routes.Any(r => r != current && r.SameScope(rule)))
            {
                warn(T("Такое правило уже есть. Измените его в списке.", "This rule already exists. Edit it in the list."));
                return;
            }
            rule.Target = selected.Entry.Id;
            rule.Private = priv.IsChecked == true;
            if (current != null) draft.Routes.Remove(current);
            draft.Put(rule);
            window.Close();
        }));
        root.Children.Add(new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
        window.Content = root;
        return window;
    }
}
