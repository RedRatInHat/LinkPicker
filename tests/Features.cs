using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal static partial class Checks
{
    static void Routing(string temp)
    {
        var site = Route.Parse("Example.ORG", false);
        var work = Route.Parse("https://example.org/work/", false);
        var project = Route.Parse("example.org/work/app", false);
        var page = Route.Parse("example.org/work/app", true);
        var prefs = new Preferences();
        foreach (var route in new[] { page, site, project, work })
        {
            route.Target = "browser|" + route.Label;
            prefs.Put(route);
        }
        Check(prefs.Match(new Uri("http://EXAMPLE.org/work/app?id=5#ok"), "slack") == page, "exact path before subtree");
        Check(prefs.Match(new Uri("https://example.org/work/app/"), "slack") == project, "exact slash");
        Check(prefs.Match(new Uri("https://example.org/work/app/sub"), "slack") == project, "longest branch");
        Check(prefs.Match(new Uri("http://example.org/work/tasks"), "slack") == work, "host applies to HTTP too");
        Check(prefs.Match(new Uri("https://example.org/work"), "slack") == work, "branch root");
        Check(prefs.Match(new Uri("https://example.org/workshop"), "slack") == site, "segment boundary");
        Check(prefs.Match(new Uri("https://example.org/Work"), "slack") == site, "path case");
        Check(prefs.Match(new Uri("https://example.org/work%2Fapp"), "slack") == site, "encoded separator");
        Check(prefs.Match(new Uri("https://example.org/work/../help"), "slack") == site, "canonical dot segments");
        Check(prefs.Match(new Uri("https://example.org:8080/work"), "slack") == null, "port isolation");
        Check(prefs.Match(new Uri("https://sub.example.org/work"), "slack") == null, "host isolation");
        Check(prefs.Match(new Uri("https://login@example.org/work"), "slack") == null, "credentials prompt");
        Check(Route.Parse("example.org/p?q=1", false) == null && Route.Parse("example.org/p#f", true) == null &&
            Route.Parse("https://login@example.org/", false) == null && Route.Parse("*.example.org", false) == null, "invalid saved patterns");
        Check(Route.Parse("ftp://example.org", false) == null, "non-web pattern");
        Check(Route.Parse("[::1]:8080/x", false).Host == "[::1]:8080", "IPv6");
        Check(Route.Parse("пример.рф/путь", false).SameScope(Route.Parse("xn--e1afmkfd.xn--p1ai/путь", false)), "IDN");
        var list = Route.Scopes(new Uri("https://example.org/work/a/b?secret#hidden")).ToList();
        Check(list.Count == 5 && list.First().SameScope(site) && list[1].SameScope(work) &&
            list[2].Path == "/work/a" && list.Last().Exact && list.Last().Path == "/work/a/b", "menu hierarchy");
        Check(Route.Scopes(new Uri("https://example.org/")).Count() == 2, "homepage vs whole site");
        var replacement = Route.Parse("example.org/work", false);
        replacement.Target = "new";
        prefs.Put(replacement);
        Check(prefs.Routes.Count == 4 && prefs.Match(new Uri("https://example.org/work/1"), "slack") == replacement, "replace only same scope");
        string file = Path.Combine(temp, "prefs.json");
        prefs.Save(file);
        var stale = Preferences.Load(file);
        var edit = stale.Draft();
        edit.Routes.RemoveAt(0);
        edit.Save(file);
        bool conflict = false;
        try { stale.Save(file); } catch (InvalidOperationException) { conflict = true; }
        Check(conflict && Preferences.Load(file).Routes.Count == 3, "concurrent edit");
        File.WriteAllText(file, "{");
        var broken = Preferences.Load(file);
        Check(broken.LoadFailed && broken.Match(new Uri(link), "slack") == null, "damaged file asks");
        try { broken.Save(file); } catch (InvalidDataException) { }
        Check(File.ReadAllText(file) == "{", "no destructive recovery");
    }

    static T Find<T>(Window window, string name) where T : FrameworkElement
    {
        T child = LogicalTreeHelper.FindLogicalNode(window, name) as T;
        if (child == null) throw new Exception("Missing control: " + name);
        return child;
    }

    static void Click(Window window, string name)
    {
        Find<Button>(window, name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    static void RenderDialog(Window dialog, string file)
    {
        var root = (FrameworkElement)dialog.Content;
        Size size = new Size(dialog.Width, dialog.Height);
        root.UpdateLayout();
        root.Measure(size);
        root.Arrange(new Rect(new Point(), size));
        root.UpdateLayout();
        Check(Math.Abs(root.ActualWidth + root.Margin.Left + root.Margin.Right - size.Width) < 1, "dialog width " + root.ActualWidth);
        var bitmap = new RenderTargetBitmap((int)size.Width,(int)size.Height,96,96,PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(dialog.Background, null, new Rect(new Point(), size));
            dc.DrawRectangle(new VisualBrush(root) { AutoLayoutContent = false }, null, new Rect(root.Margin.Left,root.Margin.Top,root.ActualWidth,root.ActualHeight));
        }
        bitmap.Render(visual);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap));
        using (var stream = File.Create(file)) png.Save(stream);
    }

    static void MenuPreview(ContextMenu menu, string path)
    {
        menu.Measure(new Size(menu.Width,menu.MaxHeight));
        menu.Arrange(new Rect(new Point(),menu.DesiredSize));
        menu.UpdateLayout();
        Check(menu.ActualHeight > 90 && menu.ActualWidth >= 300, "RRH menu measurable");
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(menu.ActualWidth),(int)Math.Ceiling(menu.ActualHeight),
            96,96,PixelFormats.Pbgra32);
        bitmap.Render(menu);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap));
        using (var stream = File.Create(path)) png.Save(stream);
    }

    static void ThemeTests(string output, Browser chrome)
    {
        string example = "https://github.com/RedRatInHat/LinkPicker";
        foreach (bool dark in new [] { true, false })
        {
            var picker = new LinkPicker(example,new Uri(example), new List<Browser> { chrome },dark);
            Capture(picker,Path.Combine(output,dark ? "dark.png" : "light.png"));
            var mark = Find<Image>(picker,"Publisher");
            var brand = ((DockPanel)mark.Parent).Children.OfType<TextBlock>().Single();
            if (!SystemParameters.HighContrast)
            {
                Check(brand.Inlines.LastInline.Foreground.ToString() == "#FFD90116", "wordmark matches RRH logo red");
                // Verify the ink on the actual decoded asset. Ignore the shared red strokes.
                var bitmap = new FormatConvertedBitmap((BitmapSource)mark.Source, PixelFormats.Bgra32, null, 0);
                byte[] pixels = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];
                bitmap.CopyPixels(pixels, bitmap.PixelWidth * 4, 0);
                int lightInk = 0, darkInk = 0;
                for (int i = 0; i < pixels.Length; i += 4)
                {
                    if (pixels[i+3] < 200) continue;
                    if (pixels[i+1] > 190) ++lightInk;
                    if (pixels[i+2] < 65 && pixels[i+1] < 65) ++darkInk;
                }
                Check(dark ? lightInk > 100 && lightInk > darkInk : darkInk > 100 && darkInk > lightInk,
                    "publisher mark contrasts with window in " + (dark ? "dark" : "light") + " theme");
            }
            var menu = picker.ScopeMenu();
            Check(menu.Items.Count == 5 && ((MenuItem)menu.Items[0]).IsChecked, "menu includes one-off, host, two sections, page");
            ((MenuItem)menu.Items[2]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            menu = picker.ScopeMenu();
            Check(((MenuItem)menu.Items[2]).IsChecked && !((MenuItem)menu.Items[0]).IsChecked, "current scope highlighted");
            MenuPreview(menu,Path.Combine(output, dark ? "scope-dark.png" : "scope-light.png"));
            var buttons = Buttons((FrameworkElement)picker.Content).Where(x => x.Tag is string).ToList();
            Check(buttons[0].ToolTip.ToString().Contains("Alt") && buttons[0].ToolTip.ToString().Contains("1"),
                "browser shortcuts in hover hints");
            Check(Find<Button>(picker,"CloseWindow").ToolTip.ToString().Contains("Esc") &&
                Find<Button>(picker,"Settings").ToolTip.ToString().Contains("Ctrl+,"), "header shortcut hints");
            picker.Close();
        }
        string longLink = example + "?text=" + new String('x', 740) + "#end";
        var longPicker = new LinkPicker(longLink, new Uri(longLink), new List<Browser> { chrome },true);
        Capture(longPicker,Path.Combine(output,"long.png"));
        var field = Find<TextBox>(longPicker,"FullUrl");
        Check(field.Text == longLink && field.ActualHeight <= 108 && field.ExtentHeight > field.ViewportHeight &&
            field.TextWrapping == TextWrapping.Wrap, "long URL scroll without truncation");
        longPicker.Close();
    }

    static IEnumerable<FrameworkElement> VisibleContent(DependencyObject root)
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<FrameworkElement>())
        {
            if (child.Visibility!=Visibility.Visible) continue;
            yield return child;
            foreach (var nested in VisibleContent(child)) yield return nested;
        }
    }

    static void CheckHint(Window window,string name,string expected=null)
    {
        var target=Find<FrameworkElement>(window,name);
        string tip=target.ToolTip as string;
        Check(!String.IsNullOrWhiteSpace(tip) && (expected==null || tip.Contains(expected)) &&
            ToolTipService.GetShowsToolTipOnKeyboardFocus(target)==false &&
            ToolTipService.GetInitialShowDelay(target)>0 && ToolTipService.GetInitialShowDelay(target)<=500,
            "hover only "+name+" "+Strings.Current.Code);
        Check(!VisibleContent(window).OfType<TextBlock>().Any(x=>x.Text==tip || (tip.Contains(x.Text) && x.Text.Length>32)),
            "no duplicate inline help for "+name+" "+Strings.Current.Code);
    }

    static void SettingsUi(string temp, string output, Browser chrome, Browser plain)
    {
        string file = Path.Combine(temp, "editor.json");
        var available = new List<Browser> { chrome, plain };
        var picker = new LinkPicker(link, new Uri(link), available, true, file);
        Capture(picker,Path.Combine(temp,"picker.png"));
        string copied = null;
        picker.CopyText = value => copied = value;
        Click(picker, "CopyLink");
        Check(copied == link && !File.Exists(file), "copy button original without saving");
        copied = null;
        Check(picker.Shortcut(Key.C, ModifierKeys.Control) && copied == link, "Ctrl+C original");
        Check(!picker.Shortcut(Key.C, ModifierKeys.None), "C alone");
        picker.CopyText = delegate { throw new IOException(); };
        Click(picker, "CopyLink");
        TextBox full = Find<TextBox>(picker, "FullUrl");
        Check(full.Visibility == Visibility.Visible && full.IsReadOnly && full.Text == link, "show original URL");
        Check(LogicalTreeHelper.FindLogicalNode(picker,"ShowUrl") == null, "URL always visible without toggle");
        Check(Find<Button>(picker,"Settings").Content is Viewbox && Find<Button>(picker,"CopyLink").Content is Viewbox &&
            Find<Button>(picker,"AddBrowser").Content is Viewbox, "icon actions");
        Check(Find<Button>(picker,"CopyLink").ToolTip.ToString().Contains("Ctrl+C") &&
            ToolTipService.GetShowsToolTipOnKeyboardFocus(Find<Button>(picker,"CopyLink")) == false, "copy hint on hover only");
        Check(Find<TextBox>(picker,"FullUrl").ContextMenu.Items.Count == 2, "styled address context menu");
        Check(picker.WindowStyle == WindowStyle.None && Find<Button>(picker,"CloseWindow") != null, "custom header");
        Check(Find<Button>(picker,"FindProfile").Parent==Find<Button>(picker,"Settings").Parent &&
            !VisibleContent(picker).OfType<TextBlock>().Any(x=>x.Text.Contains("Где открыть ссылку")),
            "search shares title bar and picker opens directly on the link");
        Check(LinkPicker.PublisherUrl == "https://redratinhat.com/ru/" && Find<Image>(picker,"Publisher").Source != null, "localized publisher action");
        Captured(temp,delegate { picker.VisitPublisher(picker); },"--profile-directory=Profile 1","--","https://redratinhat.com/ru/");
        Check(Find<TextBox>(picker,"FullUrl").Text == link && !File.Exists(file), "RRH preserves original link and preferences");
        var draft = new Preferences();
        var editor = picker.SettingsWindow(draft, available);
        CheckHint(editor,"ProfileName","исходное имя");
        CheckHint(editor,"DragProfile");
        CheckHint(editor,"VisibleProfile");
        Find<TextBox>(editor,"ProfileName").Text = "Дизайн";
        Click(editor,"MoveDown");
        Find<CheckBox>(editor,"VisibleProfile").IsChecked = false;
        RenderDialog(editor,Path.Combine(output,"profiles.png"));
        if (!SystemParameters.HighContrast)
            Check(Find<Button>(editor,"Save").Background.ToString() == "#FFD90116", "primary action uses logo red");
        Click(editor, "RulesTab");
        CheckHint(editor,"RulesTab","Shift");
        CheckHint(editor,"NewRule","→");
        CheckHint(editor,"TestRule","несохранённые");
        RenderDialog(editor,Path.Combine(output,"rules-empty.png"));
        var form = picker.RuleEditor(editor,null,draft,draft.Choices(available));
        CheckHint(form,"RuleSource","Telegram.exe");
        CheckHint(form,"RuleAddress","example.org");
        CheckHint(form,"PageOnly");
        Find<TextBox>(form,"RuleAddress").Text = "example.org";
        CheckHint(form,"Branch","поддоменов");
        Find<TextBox>(form, "RuleAddress").Text = "example.org/work";
        CheckHint(form,"Branch","вложенные");
        Check(form.WindowStyle == WindowStyle.None && editor.WindowStyle == WindowStyle.None, "borderless dialogs");
        ((MenuItem)Find<Button>(form,"RuleTarget").ContextMenu.Items[0]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Check(Find<CheckBox>(form,"Private").IsEnabled && Find<CheckBox>(form,"Private").IsChecked == false, "private switch off");
        RenderDialog(form,Path.Combine(output,"rule-off.png"));
        Find<CheckBox>(form,"Private").IsChecked = true;
        RenderDialog(form,Path.Combine(output,"rule.png"));
        Click(form,"Save");
        Check(draft.Routes.Count == 1 && draft.Routes[0].Private && !draft.Routes[0].Exact, "rule editor add");
        form = picker.RuleEditor(editor, draft.Routes[0], draft, draft.Choices(available));
        Find<TextBox>(form,"RuleAddress").Text = "example.org/work/project";
        Click(form,"PageOnly");
        Check((bool)Find<Button>(form,"PageOnly").Tag && !(bool)Find<Button>(form,"Branch").Tag, "scope segmented state");
        ((MenuItem)Find<Button>(form,"RuleTarget").ContextMenu.Items[2]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Check(!Find<CheckBox>(form,"Private").IsEnabled && Find<CheckBox>(form,"Private").IsChecked == false, "private switch unavailable");
        RenderDialog(form,Path.Combine(output,"rule-disabled.png"));
        CheckHint(form,"Private");
        ((MenuItem)Find<Button>(form,"RuleTarget").ContextMenu.Items[1]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Click(form,"Save");
        Check(draft.Routes[0].Private, "private mode restored after temporarily selecting incompatible browser");
        Check(draft.Routes.Single().Exact && draft.Routes[0].Path == "/work/project" &&
            draft.Routes[0].Target.EndsWith("|Profile 2"), "edit target and scope");
        Click(editor, "RulesTab");
        RenderDialog(editor,Path.Combine(output,"rules.png"));
        Click(editor,"Save");
        var stored = Preferences.Load(file);
        var items = stored.Choices(available);
        Check(items[0].Entry.Hidden && items[0].Profile.Id == "Default" && items[1].Name == "Дизайн", "hide, order and alias persist");
        Check(items[1].Profile.Name != "Дизайн", "browser metadata unchanged");
        picker.Fill(available);
        Capture(picker, Path.Combine(temp,"saved.png"));
        var buttons = Buttons((FrameworkElement)picker.Content).Where(x => x.Tag is string).ToList();
        Check(buttons.Count == 3 && AutomationProperties.GetName(buttons[0]).Contains("Дизайн") &&
            AutomationProperties.GetAcceleratorKey(buttons[0]) == "1", "visible order and new number");
        Check(((TextBlock)((Border)LogicalTreeHelper.FindLogicalNode(buttons[0],"ShortcutNumber")).Child).Text == "1",
            "visible badge reassigned after hiding and reordering");
        var target = Preferences.Resolve(stored.Routes[0], items);
        Check(target == items[2], "resolve after reorder");
        target.Entry.Hidden = true;
        Check(Preferences.Resolve(stored.Routes[0], items) == null, "hidden rule destination asks");
        Check(Preferences.Resolve(stored.Routes[0], stored.Choices(new[] { plain })) == null, "missing destination asks");
        var discard = stored.Draft();
        editor = picker.SettingsWindow(discard,available);
        Click(editor,"RulesTab");
        Click(editor,"DeleteRule");
        Check(discard.Routes.Count == 0 && stored.Routes.Count == 1, "delete isolated before save");
        editor.Close();
        Check(Preferences.Load(file).Routes.Count == 1,"discard edit");
        editor = picker.SettingsWindow(stored.Draft(), available);
        Click(editor,"RulesTab");
        Click(editor,"DeleteRule");
        Click(editor,"Save");
        Check(Preferences.Load(file).Routes.Count == 0, "rule deletion persisted");
        picker.Close();
    }

    static void Captured(string temp, Action launch, params string[] expected)
    {
        string record = Path.Combine(temp, "args-" + Guid.NewGuid().ToString("N"));
        Environment.SetEnvironmentVariable("LINKPICKER_TEST_CAPTURE", record);
        try
        {
            launch();
            var timer = Stopwatch.StartNew();
            while (!File.Exists(record) && timer.ElapsedMilliseconds < 4500) Thread.Sleep(20);
            Check(File.Exists(record) && File.ReadAllLines(record).SequenceEqual(expected), "saved rule dispatch");
        }
        finally { Environment.SetEnvironmentVariable("LINKPICKER_TEST_CAPTURE", null); }
    }

    static void HtmlChecks(string temp, Browser chrome)
    {
        string path = Path.Combine(temp,"Отчёт #1 & 50% %20 +.html");
        string shortPath = Path.Combine(temp,"Test.HTM");
        string other = Path.Combine(temp,"index.html.txt");
        foreach (string candidate in new[] {path, shortPath, other}) File.WriteAllText(candidate,"<title>test</title>");
        Uri file, parsed;
        string source;
        Check(LinkPicker.TryRequest(new[] {path},out file,out source) && source==null &&
              file.IsFile && file.LocalPath==path && file.Fragment=="" && file.AbsoluteUri.Contains("%23") &&
              file.AbsoluteUri.Contains("%2520") && Browsers.Association(file)==".html","literal filename preserved");
        Check(LinkPicker.TryRequest(new[] {shortPath},out parsed,out source) && Browsers.Association(parsed)==".htm","case-insensitive extension");
        foreach (var args in new[] {
            new[]{file.AbsoluteUri},new[]{Path.GetFileName(path)},new[]{other},new[]{path+".html"},
            new[]{@"\\server\share\index.html"},new[]{@"\\?\"+path},new[]{path+":stream.htm"},
            new[]{path,"--test"},new[]{"--source","demo",path},new[]{path+"\""}
        }) Check(!LinkPicker.TryRequest(args,out parsed,out source),"invalid HTML activation");
        Check(!LinkPicker.TryLink(new[]{path},out parsed),"paths are not web links");
        foreach (string input in new[]{path,file.AbsoluteUri})
        {
            bool refused=false;
            try { AgentTools.Address(input); } catch (ArgumentException) { refused=true; }
            Check(refused,"MCP URL arguments remain web-only");
        }
        var available = new List<Browser>{chrome};
        var prefs = new Preferences();
        var selected = prefs.Choices(available)[0];
        prefs.Put(new Route { Source="demo",Host="",Path="/",Target=selected.Entry.Id });
        Check(prefs.Match(file,"demo")==null && !Route.Scopes(file).Any(),"file never matches web rules");
        string settings = Path.Combine(temp,"html-settings.json");
        var picker = new LinkPicker(path,file,available,true,settings,"demo",prefs);
        string copy=null;
        picker.CopyText=s=>copy=s;
        Check(!picker.TryAutoOpen() && LogicalTreeHelper.FindLogicalNode(picker,"Scope")==null &&
              Find<TextBox>(picker,"FullUrl").Text==path,"file picker has a path and no rule selector");
        Check(picker.Shortcut(Key.C,ModifierKeys.Control) && copy==path,"copy original path");
        foreach (string action in new[]{"summary","inspect"})
        {
            var response=picker.WindowAction(AgentJson.Object("action",action),x=>x());
            Check(Result(response).Get<bool>("localFile") && !AgentJson.Write(response).Contains("50%"),"MCP hides path on "+action);
        }
        Captured(temp,delegate {picker.Open(selected,false);},"--profile-directory=Profile 1","--",file.AbsoluteUri);
        Check(!File.Exists(settings),"file selection never saves a rule");
        File.Delete(path);
        bool blocked=false;
        try { chrome.Command(path,null); } catch (ArgumentException) { blocked=true; }
        Check(blocked,"check that file still exists at dispatch");
    }

    static void Features(string temp, string output, Browser chrome, Browser firefox, Browser opera, Browser plain)
    {
        Routing(temp);
        string launcher = plain.FileName;
        chrome.FileName = Path.Combine(temp, "chrome.exe");
        File.Copy(launcher, chrome.FileName);
        HtmlChecks(temp,chrome);
        firefox.FileName = Path.Combine(temp, "firefox.exe");
        opera.FileName = Path.Combine(temp, "opera.exe");
        Check(chrome.Command(link, chrome.Profiles.First(), true).Arguments ==
            "--incognito --profile-directory=\"Profile 1\" -- \"" + link + "\"", "Chrome incognito and profile");
        Check(firefox.Command(link, firefox.Profiles.First(), true).Arguments ==
            "--profile \"" + firefox.Profiles[0].Id + "\" --private-window \"" + link + "\"", "Firefox private and profile");
        Check(opera.Command(link, opera.Profiles[1], true).Arguments.StartsWith("--private --side-profile-name=\"55440\""), "Opera private");
        Check(new Browser { FileName = Path.Combine(temp,"msedge.exe") }.Command(link,null,true).Arguments == "--inprivate \""+link+"\"", "Edge private");
        Check(new Browser { FileName = Path.Combine(temp,@"YandexBrowser\browser.exe") }.PrivateSwitch == "--incognito", "Yandex private");
        bool blocked = false;
        try { plain.Command(link, null, true); } catch (NotSupportedException) { blocked = true; }
        Check(blocked, "unknown browser never downgrades private request");
        ThemeTests(output,chrome);
        AgentChecks(temp,output,chrome,plain);
        SettingsUi(temp,output,chrome,plain);
        Workflow(temp,output,chrome,plain);
        string file = Path.Combine(temp,"saved-rule.json");
        var available = new List<Browser> { chrome, plain };
        var picker = new LinkPicker(link, new Uri(link), available, false, file);
        var menu = picker.ScopeMenu();
        ((MenuItem)menu.Items[2]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        var selected = new Preferences().Choices(available)[0];
        Captured(temp, delegate { picker.Open(selected, true); }, "--incognito","--profile-directory=Profile 1","--",link);
        Preferences saved = Preferences.Load(file);
        Check(saved.Routes.Count == 1 && saved.Routes[0].Private && saved.Routes[0].Path == "/a%20b" &&
            !File.ReadAllText(file).Contains("x=1") && !File.ReadAllText(file).Contains("#end"), "private scope without query or fragment");
        string child = "https://example.org/a%20b/details?v=2#new";
        var unknown = new LinkPicker(child, new Uri(child), available, false, file);
        Check(!unknown.TryAutoOpen(), "unknown caller never dispatches a matching private route");
        unknown.Close();
        var auto = new LinkPicker(child, new Uri(child), available, false, file, "slack", null);
        Captured(temp, delegate { Check(auto.TryAutoOpen(), "matching route opens"); }, "--incognito","--profile-directory=Profile 1","--",child);
        auto.Close();
        var missing = Route.Parse("example.org/a%20b/details",true);
        missing.Target = "missing|profile";
        saved.Put(missing);
        saved.Save(file);
        var fallback = new LinkPicker(child, new Uri(child), available, false, file, "slack", null);
        Check(!fallback.TryAutoOpen(), "unavailable exact rule blocks broader rule");
        fallback.Close();
    }
}
