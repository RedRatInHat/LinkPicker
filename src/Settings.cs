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

    private Window standalone;

    internal Window StandaloneSettings(bool connect, out bool first)
    {
        first = connect && ConnectOnLaunch();
        if (browsers == null) browsers = Browsers.Find("https");
        int tab = HasAgentNotice ? 3 : CheckDefaults() == LinkDefaults.All ? 0 : 2;
        standalone = SettingsWindow(prefs.Draft(), browsers, tab);
        standalone.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        standalone.ShowInTaskbar = true;
        return standalone;
    }

    private void RunSettings(bool connect)
    {
        bool first;
        var window = StandaloneSettings(connect, out first);
        EventHandler shown = null;
        shown = delegate {
            window.ContentRendered -= shown;
            if (prefs.LoadFailed) SettingsReadError(window);
            if (connect) OfferLaunchDefaults(window);
        };
        window.ContentRendered += shown;
        using (var channel = new PickerChannel(this)) window.ShowDialog();
    }

    private void SettingsReadError(Window owner)
    {
        MessageBox.Show(owner, T("Ошибка чтения настроек. Файл сохранён без изменений.", "Settings could not be read. The file was left intact.") +
            Environment.NewLine + settingsPath, AppTitle, MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private void ShowSettings()
    {
        if (settingsPath != null) prefs = Preferences.Load(settingsPath);
        if (prefs.LoadFailed)
        {
            SettingsReadError(this);
            return;
        }
        if (browsers == null || settingsPath != null) browsers = Browsers.Find(association ?? "https");
        var dialog = SettingsWindow(prefs.Draft(), address != null && address.IsFile ? Browsers.Find("https") : browsers);
        dialog.ShowDialog();
        if (address != null) Fill(browsers);
    }

    internal Window SettingsWindow(Preferences draft, List<Browser> available, int tab=0)
    {
        var options = draft.Choices(available);
        var window = Dialog(this, T("Настройки", "Settings"), 674, 560);
        var previous = System.Globalization.CultureInfo.CurrentUICulture;
        window.Closed += delegate {
            if (prefs != draft)
                System.Threading.Thread.CurrentThread.CurrentUICulture = previous;
            else if (address != null && System.Globalization.CultureInfo.CurrentUICulture.Name != previous.Name)
                RenderPicker(browsers);
        };
        RenderSettings(window,draft,available,options,tab);
        return window;
    }

    private void RenderSettings(Window window, Preferences draft, List<Browser> available, List<Destination> options, int currentTab)
    {
        var title = T("Настройки", "Settings");
        window.Title = title + "  ·  " + AppTitle;
        AutomationProperties.SetName(window,title);
        var root = new DockPanel { Margin = new Thickness(20,18,20,16) };
        DialogHead(window, root, delegate(string code) {
            draft.Language = code;
            Strings.Use(code);
            RenderSettings(window,draft,available,options,currentTab);
        });
        var tabs = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Columns = 4 };
        DockPanel.SetDock(tabs, Dock.Top);
        root.Children.Add(tabs);
        var actions = DialogActions(window, T("Сохранить", "Save"), delegate {
            draft.SetOrder(options);
            if (SaveSettings(draft, window)) window.Close();
        });
        if (prefs.LoadFailed) actions.Children[1].IsEnabled = false;
        root.Children.Add(actions);
        var page = new DockPanel { Margin = new Thickness(0,8,0,0) };
        root.Children.Add(page);
        Action<int> select = delegate(int index) {
            currentTab = index;
            for (int i = 0; i < tabs.Children.Count; i++) SegmentState((Button)tabs.Children[i], i == index);
            page.Children.Clear();
            draft.SetOrder(options);
            if (index == 0) ProfileList(page, options);
            if (index == 1) RuleList(window, page, draft, options);
            if (index == 2) GeneralPage(window, page, draft, available, options);
            if (index == 3) AgentsPage(page);
        };
        var profiles = SmallButton("ProfilesTab", T("Профили", "Profiles"), delegate { select(0); });
        var rules = SmallButton("RulesTab", T("Правила", "Rules"), delegate { select(1); });
        var general = SmallButton("GeneralTab", T("Общие", "General"), delegate { select(2); });
        var agents = SmallButton("AgentsTab", T("Агенты","Agents"), delegate { select(3); });
        HoverHint(agents,AgentAccess);
        agents.Margin = new Thickness(6,0,0,0);
        profiles.Height = rules.Height = general.Height = agents.Height = 38;
        rules.Margin = new Thickness(6,0,6,0);
        rules.ToolTip = T("Удерживайте Shift при открытии ссылки для разового выбора", "Hold Shift when opening a link to choose manually once");
        tabs.Children.Add(profiles);
        tabs.Children.Add(rules);
        tabs.Children.Add(general);
        tabs.Children.Add(agents);
        select(currentTab);
        window.Content = root;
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
        TextBox filter;
        var search = SearchField("ProfileSearch", out filter);
        search.Margin = new Thickness(0,4,5,6);
        Above(page, search);
        var list = ItemsPanel(page);
        Action<Destination> render = null;
        render = delegate(Destination moved) {
            list.Children.Clear();
            var matches = options.Where(x => x.Contains(filter.Text)).ToList();
            if (matches.Count == 0) list.Children.Add(Note(options.Count == 0 ? T("Браузеры не найдены.", "No browsers found.") :
                T("Совпадений нет.", "No matches.")));
            foreach (Destination item in matches)
            {
                var row = new DockPanel();
                Action<int> moveTo = delegate(int index) {
                    if (MoveProfile(options,matches,item,index)) render(item);
                };
                row.Children.Add(DragHandle(list,item,moveTo));
                var show = new CheckBox { Name = "VisibleProfile", IsChecked = !item.Entry.Hidden,
                    VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0,0,10,0) };
                HoverHint(show,T("Показывать в списке", "Show in picker"));
                StyleSwitch(show);
                AutomationProperties.SetName(show, T("Показывать ", "Show ") + item.Title);
                show.Checked += delegate { item.Entry.Hidden = false; };
                show.Unchecked += delegate { item.Entry.Hidden = true; };
                row.Children.Add(show);
                row.Children.Add(BrowserIcon(item.Browser,24,10));
                var up = IconButton("MoveUp", T("Выше", "Move up"), Up, delegate { moveTo(matches.IndexOf(item)-1); });
                var down = IconButton("MoveDown", T("Ниже", "Move down"), Down, delegate { moveTo(matches.IndexOf(item)+1); });
                up.IsEnabled = item != matches.First();
                down.IsEnabled = item != matches.Last();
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
                row.SizeChanged += delegate { name.Width = Math.Min(155, Math.Max(86, row.ActualWidth * .26)); };
                HoverHint(name,T("Очистите поле, чтобы вернуть исходное имя.", "Clear the field to restore the original name."));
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
                card.Tag = item;
                list.Children.Add(card);
                if (moved == item) card.Loaded += delegate { card.BringIntoView(); };
            }
        };
        filter.TextChanged += delegate { render(null); };
        render(null);
    }

    private void RuleList(Window owner, DockPanel page, Preferences draft, List<Destination> options)
    {
        var toolbar = new DockPanel { Margin = new Thickness(0,4,5,4), LastChildFill = false };
        Above(page, toolbar);
        StackPanel list = null;
        Action render = null;
        Action<Route> edit = delegate(Route current) {
            var form = RuleEditor(owner, current, draft, options);
            form.ShowDialog();
            render();
        };
        var add = IconButton("NewRule", T("Добавить правило", "Add rule"), Plus, delegate { edit(null); });
        HoverHint(add,T("Добавить правило", "Add rule") + Environment.NewLine +
            T("Страница → раздел → сайт → все ссылки. При совпадении пути приоритет у приложения.",
              "Page → section → site → all links. For equal paths, an app-specific rule wins."));
        add.Margin = new Thickness(12,0,0,0);
        DockPanel.SetDock(add,Dock.Right);
        toolbar.Children.Add(add);
        var test = IconButton("TestRule", T("Проверить ссылку", "Test a link"), SearchIcon,
            delegate { RuleTester(owner,draft,options).ShowDialog(); });
        HoverHint(test,T("Проверить ссылку", "Test a link") + Environment.NewLine + TestHint);
        DockPanel.SetDock(test,Dock.Right);
        toolbar.Children.Add(test);
        var empty = Note(T("Нет правил", "No rules"));
        empty.Margin = new Thickness(0);
        empty.VerticalAlignment = VerticalAlignment.Center;
        toolbar.Children.Add(empty);
        list = ItemsPanel(page);
        render = delegate {
            list.Children.Clear();
            empty.Visibility = draft.Routes.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            foreach (Route rule in draft.Routes.OrderBy(r => r.Host).ThenBy(r => r.Path).ThenByDescending(r => r.Exact).ThenBy(r => r.Source))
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
                if (rule.Ask)
                {
                    var ask = Symbol(AskIcon, muted, 21);
                    ask.Margin = new Thickness(0,0,10,0);
                    row.Children.Add(ask);
                }
                string target = rule.Ask ? AskLabel : rule.PendingProfile != null ? PendingLabel + "  ·  " + rule.PendingProfile :
                    item == null ? T("Профиль недоступен. Выбор вручную", "Unavailable. Choose manually") : item.Title;
                if (rule.Private) target += T("  ·  Инкогнито", "  ·  Private");
                var label = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                string caption = RuleCaption(rule);
                label.Children.Add(new TextBlock { Text = caption, FontSize = 14, FontWeight = FontWeights.SemiBold,
                    ToolTip = caption, TextTrimming = TextTrimming.CharacterEllipsis });
                label.Children.Add(new TextBlock { Text = "→  " + target, Foreground = item == null && !rule.Ask ? accent : muted,
                    FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = target });
                row.Children.Add(label);
                list.Children.Add(Card(row));
            }
        };
        render();
    }

    internal Window RuleEditor(Window owner, Route current, Preferences draft, List<Destination> options)
    {
        var window = Dialog(owner, current == null ? T("Новое правило", "New rule") : T("Изменить правило", "Edit rule"), 540, 610);
        var panel = new StackPanel();
        var source = SourceField(panel, current == null ? null : current.Source, draft, false);
        var addressPanel = new StackPanel();
        var appWide = new CheckBox { Name = "AllAppLinks", Content = T("Все ссылки из приложения", "All links from this app"),
            IsChecked = current != null && current.AllLinks, FontSize = 14, Foreground = text, Height = 30,
            HorizontalContentAlignment = HorizontalAlignment.Stretch };
        StyleSwitch(appWide);
        var appCard = Card(appWide);
        appCard.Margin = new Thickness(0,0,0,8);
        panel.Children.Add(appCard);
        panel.Children.Add(addressPanel);
        addressPanel.Children.Add(FieldLabel(T("Адрес", "Address")));
        string value = current != null ? current.EditAddress :
            (address != null && !address.IsFile && address.UserInfo.Length == 0 ? Route.Create(address,address.AbsolutePath,true).EditAddress : "");
        var path = Input("RuleAddress", T("Сайт или путь", "Site or path"), value);
        path.Background = tile;
        path.Height = 38;
        path.FontFamily = new FontFamily("Consolas");
        HoverHint(path,"example.org/work" + Environment.NewLine +
            T("Без параметров и #. Поддомены задаются отдельно.",
              "Use an address without a query or fragment. Subdomains are separate."));
        addressPanel.Children.Add(path);
        var modes = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Rows = 1, Margin = new Thickness(0,10,0,12) };
        bool exact = current != null && current.Exact;
        Button branch = null, page = null;
        Func<bool> allLinks = () => appWide.IsChecked == true && SourceApp.Normalize(source.Text) != null;
        Action describe = delegate {
            Route rule = Route.Parse(path.Text, exact);
            bool site = rule != null && rule.Path == "/";
            appCard.Visibility = SourceApp.Normalize(source.Text) == null ? Visibility.Collapsed : Visibility.Visible;
            addressPanel.Visibility = allLinks() ? Visibility.Collapsed : Visibility.Visible;
            ((TextBlock)branch.Content).Text = site ? T("Весь сайт", "Entire site") : T("Весь раздел", "Entire section");
            AutomationProperties.SetName(branch, ((TextBlock)branch.Content).Text);
            SegmentState(branch, !exact);
            SegmentState(page, exact);
            HoverHint(branch,site ? T("Все страницы сайта без поддоменов.", "All pages on this host, excluding subdomains.") :
                T("Раздел и все вложенные страницы.", "This section and all pages under it."));
        };
        branch = SmallButton("Branch", "", delegate { exact = false; describe(); });
        page = SmallButton("PageOnly", T("Только страница", "Page only"), delegate { exact = true; describe(); });
        HoverHint(page,T("Только этот путь. Параметры и # могут отличаться.", "Only this path. Query strings and fragments may vary."));
        branch.Height = page.Height = 36;
        page.Margin = new Thickness(6,0,0,0);
        modes.Children.Add(branch);
        modes.Children.Add(page);
        addressPanel.Children.Add(modes);
        path.TextChanged += delegate { describe(); };
        source.TextChanged += delegate { describe(); };
        appWide.Checked += delegate { describe(); };
        appWide.Unchecked += delegate { describe(); };
        describe();
        var visible = options.Where(x => !x.Entry.Hidden).ToList();
        Destination selected = current == null || current.Ask ? visible.FirstOrDefault() : Preferences.Resolve(current, visible);
        var ask = new CheckBox { Name = "AlwaysAsk", Content = AskLabel, IsChecked = current != null && current.Ask,
            FontSize = 14, Foreground = text, Height = 30, HorizontalContentAlignment = HorizontalAlignment.Stretch };
        StyleSwitch(ask);
        var askCard = Card(ask);
        askCard.Margin = new Thickness(0,0,0,8);
        panel.Children.Add(askCard);
        var profilePanel = new StackPanel();
        panel.Children.Add(profilePanel);
        if (current != null && current.PendingProfile != null)
            profilePanel.Children.Add(Note(T("Профиль в файле — ", "Profile in file — ") + current.PendingProfile));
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
        source.TextChanged += delegate { warn(""); };
        StyleSwitch(priv);
        bool privateWanted = priv.IsChecked == true;
        Action update = null;
        var allowNormal = SmallButton("UseNormal", T("Перейти в обычный режим", "Switch to normal mode"),
            delegate { privateWanted = false; update(); });
        allowNormal.HorizontalAlignment = HorizontalAlignment.Left;
        bool refreshing = false;
        priv.Checked += delegate { if (!refreshing) privateWanted = true; };
        priv.Unchecked += delegate { if (!refreshing) privateWanted = false; };
        update = delegate {
            bool askOnly = ask.IsChecked == true;
            profilePanel.Visibility = askOnly ? Visibility.Collapsed : Visibility.Visible;
            var selector = (DockPanel)targets.Content;
            selector.Children.RemoveAt(0);
            FrameworkElement symbol = selected == null ? Symbol(SiteIcon, muted, 18) : BrowserIcon(selected.Browser,21,10);
            symbol.Margin = new Thickness(0,0,10,0);
            selector.Children.Insert(0,symbol);
            targetLabel.Text = selected == null ? T("Выберите профиль", "Choose a profile") : selected.Title;
            AutomationProperties.SetName(targets, T("Браузер или профиль", "Browser or profile") + " · " + targetLabel.Text);
            refreshing = true;
            priv.IsEnabled = selected != null && selected.Browser.PrivateSwitch != null;
            priv.IsChecked = priv.IsEnabled && privateWanted;
            refreshing = false;
            allowNormal.Visibility = !askOnly && privateWanted && selected != null && !priv.IsEnabled ?
                Visibility.Visible : Visibility.Collapsed;
            if (priv.IsEnabled)
            {
                priv.ToolTip = null;
                priv.ClearValue(AutomationProperties.HelpTextProperty);
            }
            else HoverHint(priv,T("Для этого браузера команда инкогнито недоступна.", "Private mode is unavailable for this browser."));
            ToolTipService.SetShowOnDisabled(priv,true);
            targets.IsEnabled = visible.Count > 0;
            warn(!askOnly && visible.Count == 0 ? T("Сначала включите профиль в настройках.", "Show a profile in Settings first.") :
                !askOnly && privateWanted && selected != null && !priv.IsEnabled ?
                T("Этот браузер не поддерживает инкогнито. Смените профиль или подтвердите обычный режим.",
                    "This browser does not support private mode. Change the profile or confirm normal mode.") : "");
        };
        ask.Checked += delegate { update(); };
        ask.Unchecked += delegate { update(); };
        Action populate = delegate {
            var menu = targets.ContextMenu;
            menu.Items.Clear();
            if (targets.ActualWidth > 0) menu.Width = targets.ActualWidth;
            foreach (Destination item in visible)
            {
                menu.Items.Add(Option(item.Primary, current != null && current.PendingProfile != null ? item.LocalLabel :
                    item.Subtitle ? item.Browser.Name : null, SiteIcon, item == selected, delegate {
                    selected = item;
                    update();
                },item.Browser));
            }
        };
        targets.ContextMenu.Opened += delegate { populate(); };
        populate();
        update();
        profilePanel.Children.Add(FieldLabel(T("Браузер и профиль", "Browser and profile")));
        profilePanel.Children.Add(targets);
        var mode = Card(priv);
        mode.Margin = new Thickness(0,8,0,0);
        profilePanel.Children.Add(mode);
        panel.Children.Add(error);
        panel.Children.Add(allowNormal);
        var root = new DockPanel { Margin = new Thickness(20,16,20,16) };
        DialogHead(window, root);
        root.Children.Add(DialogActions(window, T("Готово", "Done"), delegate {
            string process = SourceApp.Normalize(source.Text);
            if (process == null && !String.IsNullOrWhiteSpace(source.Text))
            { warn(ProcessHint); return; }
            Route rule = allLinks() ? new Route { Host = "", Path = "/" } : Route.Parse(path.Text, exact);
            if (rule == null) { warn(T("Укажите сайт или путь без логина, параметров и #.", "Enter a site or path without credentials, query or fragment.")); return; }
            rule.Source = process;
            rule.Ask = ask.IsChecked == true;
            if (!rule.Ask && selected == null) { warn(T("Выберите видимый профиль.", "Select a visible profile.")); return; }
            if (!rule.Ask && privateWanted && !priv.IsEnabled) { update(); return; }
            if (draft.Routes.Any(r => r != current && r.SameScope(rule)))
            {
                warn(T("Такое правило уже есть. Измените его в списке.", "This rule already exists. Edit it in the list."));
                return;
            }
            rule.Target = rule.Ask ? null : selected.Entry.Id;
            rule.Private = !rule.Ask && priv.IsChecked == true;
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
