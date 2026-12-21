using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

internal sealed partial class LinkPicker
{
    private static string AskLabel { get { return T("Всегда спрашивать", "Always ask"); } }
    private static string TestHint { get { return T("Проверка учитывает несохранённые правки. Ссылка не откроется и не сохранится.",
        "Includes unsaved edits. The link is never opened or stored."); } }
    private static string PendingLabel { get { return T("Выберите профиль в правилах", "Choose a profile in Rules"); } }
    private static string ProcessHint { get { return T("Введите имя без пути, например Telegram или Telegram.exe. Расширение .exe допускается один раз.",
        "Enter a name without a path, e.g. Telegram or Telegram.exe. Use the .exe extension only once."); } }

    private static string RuleCaption(Route rule)
    {
        return (rule.Source == null ? "" : SourceApp.Label(rule.Source) + "   ·   ") + rule.Label;
    }

    private TextBox SourceField(StackPanel panel, string initial, Preferences draft, bool tester)
    {
        string label = T("Приложение-источник", "Source app");
        panel.Children.Add(FieldLabel(label));
        var row = new DockPanel { Margin = new Thickness(0,0,0,12) };
        var field = Input("RuleSource", label, initial == null ? "" : initial + ".exe");
        field.Height = 36;
        field.Background = tile;
        field.MaxLength = 259;
        HoverHint(field,T("Выберите приложение или введите имя процесса, например Telegram.exe.",
            "Choose from the list or enter a process name, e.g. Telegram.exe."));
        Button select = null;
        select = IconButton("SourceMenu", T("Выбрать приложение", "Choose an app"), Down, delegate { select.ContextMenu.IsOpen = true; });
        select.Margin = new Thickness(6,0,0,0);
        select.Height = select.Width = 36;
        DockPanel.SetDock(select, Dock.Right);
        row.Children.Add(select);
        var shell = new Grid();
        shell.Children.Add(field);
        string all = tester ? T("Источник неизвестен", "Unknown source") : SourceApp.Label(null);
        var hint = new TextBlock { Text = all, IsHitTestVisible = false, Margin = new Thickness(10,0,6,0),
            Foreground = muted, FontSize = 14, VerticalAlignment = VerticalAlignment.Center };
        shell.Children.Add(hint);
        Action placeholder = delegate { hint.Visibility = field.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; };
        field.TextChanged += delegate { placeholder(); };
        placeholder();
        row.Children.Add(shell);
        panel.Children.Add(row);
        var menu = DropMenu(field);
        select.ContextMenu = menu;
        Action populate = delegate {
            menu.Items.Clear();
            if (row.ActualWidth > 0) menu.Width = row.ActualWidth;
            string selected = SourceApp.Normalize(field.Text);
            menu.Items.Add(Option(all, null, SiteIcon, String.IsNullOrWhiteSpace(field.Text), delegate { field.Clear(); }));
            var sources = new[] { sourceApp, "telegram", "discord", "slack", "outlook", "olk", "ms-teams", "teams" }
                .Concat(draft.Routes.Select(x => x.Source)).Where(x => x != null).Distinct(StringComparer.OrdinalIgnoreCase);
            foreach (string name in sources)
            {
                string display = SourceApp.Label(name);
                string note = name == sourceApp ? T("Источник этой ссылки", "Source of this link") :
                    display.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? null : name + ".exe";
                menu.Items.Add(Option(display, note, AppIconShape, name == selected, delegate { field.Text = name + ".exe"; }));
            }
        };
        menu.Opened += delegate { populate(); };
        populate();
        return field;
    }

    internal Window RuleTester(Window owner, Preferences draft, List<Destination> options)
    {
        var window = Dialog(owner, T("Проверить ссылку", "Test a link"), 540, 380);
        var root = new DockPanel { Margin = new Thickness(20,16,20,16) };
        DialogHead(window,root);
        var panel = new StackPanel();
        panel.Children.Add(FieldLabel(T("Ссылка", "Link")));
        var field = Input("TestUrl", T("Ссылка", "Link"), address != null && !address.IsFile ? url : "");
        field.FontFamily = new FontFamily("Consolas");
        field.Height = 38;
        field.Background = tile;
        field.Margin = new Thickness(0,0,0,12);
        HoverHint(field,TestHint);
        panel.Children.Add(field);
        var source = SourceField(panel, sourceApp, draft, true);
        var title = FieldLabel("");
        title.TextWrapping = TextWrapping.Wrap;
        title.Name = "TestResult";
        var reason = Note("");
        reason.Name = "TestReason";
        var body = new StackPanel();
        body.Children.Add(title);
        body.Children.Add(reason);
        var result = Card(body);
        panel.Children.Add(result);
        Action preview = delegate {
            string process = SourceApp.Normalize(source.Text);
            string raw = field.Text.Trim();
            reason.ToolTip = null;
            reason.ClearValue(System.Windows.Automation.AutomationProperties.HelpTextProperty);
            result.Visibility = raw.Length==0 ? Visibility.Collapsed : Visibility.Visible;
            if (raw.Length==0) { title.Text=""; reason.Text=""; return; }
            if (!raw.Contains("://")) raw = "https://" + raw;
            Uri uri;
            if (process == null && !String.IsNullOrWhiteSpace(source.Text))
            {
                title.Text = T("Проверьте имя процесса", "Check the process name");
                reason.Text = ProcessHint;
                return;
            }
            if (!TryLink(new[] {raw},out uri))
            {
                title.Text = T("Введите адрес", "Enter an address");
                reason.Text = T("Например, https://example.org/work", "For example, https://example.org/work");
                return;
            }
            Route rule = draft.Match(uri,process);
            Destination destination = Preferences.Resolve(rule,options);
            title.Text = destination == null ? T("Откроется окно выбора", "The picker will open") :
                destination.Title + (rule.Private ? T("  ·  Инкогнито", "  ·  Private") : "");
            if (rule == null)
            {
                reason.Text = uri.UserInfo.Length != 0 ?
                    T("В адресе есть данные входа. Для него правила отключены.", "The URL contains user information. Automatic routing is disabled.") :
                    process == null ? T("Источник неизвестен. Правила не применяются.", "Unknown source. Rules are skipped.") :
                    T("Для этого адреса и источника нет подходящего правила.", "No rule matches this address and source.");
                return;
            }
            string issue = rule.Ask ? AskLabel : rule.PendingProfile != null ? PendingLabel : destination == null ?
                T("Профиль недоступен или скрыт. Другие правила не применяются.", "Unavailable or hidden destination. Other rules are skipped.") : null;
            reason.Text = RuleCaption(rule) + (issue == null ? "" : Environment.NewLine + issue);
            HoverHint(reason,(rule.AllLinks ? T("Все ссылки из приложения", "All links from this app") :
                rule.Exact ? T("Совпал точный путь.", "Exact page matched.") :
                rule.Path == "/" ? T("Совпал сайт.", "Site matched.") :
                T("Совпал ближайший раздел.", "The most specific section matched.")) +
                (rule.Source != null && !rule.AllLinks ? T(" Учтён источник ссылки.", " The source app matched.") : "") +
                (uri.Query.Length > 0 || uri.Fragment.Length > 0 ? T(" Параметры и # не учитываются.", " Query and fragment are ignored.") : ""));
        };
        field.TextChanged += delegate { preview(); };
        source.TextChanged += delegate { preview(); };
        preview();
        root.Children.Add(new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
        window.Content = root;
        window.Loaded += delegate { field.Focus(); field.SelectAll(); };
        window.PreviewKeyDown += delegate(object sender, System.Windows.Input.KeyEventArgs e) {
            if (e.Key == System.Windows.Input.Key.Escape) { e.Handled = true; window.Close(); }
        };
        return window;
    }
}
