using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Collections.Generic;

internal static partial class Checks
{
    static Route Rule(string host, string target, string source = null, bool exact = false)
    {
        Route r = host == "" ? new Route { Host = "", Path = "/" } : Route.Parse(host,exact);
        r.Source = source;
        r.Ask = target == null;
        r.Target = target;
        return r;
    }

    static void Workflow(string temp, string output, Browser chrome, Browser plain)
    {
        var list = new List<Browser>{ chrome, plain };
        var prefs = new Preferences();
        var options = prefs.Choices(list);
        options[0].Entry.Alias = "Проект";
        options[2].Entry.Hidden = true;
        prefs.SetOrder(options);
        string first = options[0].Entry.Id, second = options[1].Entry.Id;
        var app = Rule("", second, "telegram");
        var site = Rule("example.org",first);
        var work = Rule("example.org/work",null);
        var chat = Rule("example.org/work",second,"telegram");
        var page = Rule("example.org/work/client",null,null,true);
        chat.Private = true;
        foreach (var r in new[]{app,site,work,chat,page}) prefs.Put(r);
        var uri = new Uri("https://example.org/work/client/details?x=3#end");
        Check(SourceApp.Normalize("  Telegram.EXE ") == "telegram" && SourceApp.Normalize("ms-Teams") == "ms-teams", "normalize source");
        Check(SourceApp.Normalize(@"C:\Discord.exe") == null && SourceApp.Normalize(".exe") == null, "source is an app name");
        Check(prefs.Match(new Uri("http://rrh.example/"), "Telegram.exe") == app, "app-only default");
        Check(prefs.Match(new Uri("http://rrh.example/"), "slack") == null, "unrelated app");
        Check(prefs.Match(new Uri("http://example.org/"), "telegram") == site, "site over app default");
        Check(prefs.Match(uri, "Telegram.exe") == chat, "specific source breaks tie");
        Check(prefs.Match(uri, "Slack") == work, "ask exception for any other known app");
        Check(prefs.Match(uri, null) == null && prefs.Match(uri, " ") == null &&
            prefs.Match(uri, @"C:\bad.exe") == null, "unknown or invalid caller skips all rules");
        Check(prefs.Match(new Uri("https://example.org/"), null) == null &&
            prefs.Match(new Uri("https://example.org/work/client"), null) == null,
            "unknown caller skips global site and exact rules");
        Check(prefs.Match(new Uri("https://example.org/work/client"),"telegram") == page, "exact exception wins");
        Check(prefs.Match(new Uri("http://me@rrh.example/"), "telegram") == null, "credentials always manual");
        Check(Preferences.Resolve(work,options) == null, "ask rule never resolves a browser");
        Check(prefs.Routes.Count == 5 && !work.SameScope(chat), "app and generic scopes coexist");
        Check(Route.Parse("example.org/клиенты/альфа",true).DisplayAddress.Contains("клиенты/альфа"), "human-readable path");
        Check(Route.Parse("example.org/a%2Fb", true).DisplayAddress.Contains("%2F"), "encoded slash stays escaped");
        foreach (string linkToEdit in new[]{"http://localhost:443/app","https://example.org/wiki/A*B","https://example.org/path/https://a.org/","https://пример.рф/клиенты"})
            foreach (var r in Route.Scopes(new Uri(linkToEdit)))
                Check(r.SameScope(Route.Parse(r.EditAddress,r.Exact)), "scope and editor round trip " + linkToEdit);

        string old = Path.Combine(temp, "old.json");
        File.WriteAllText(old, "{\"Entries\":[],\"Routes\":[{\"Host\":\"example.org\",\"Path\":\"/a\",\"Exact\":false,\"Target\":\"a|b\",\"Private\":true}]}");
        var legacy = Preferences.Load(old);
        Check(!legacy.LoadFailed && !legacy.NearCursor && legacy.Match(new Uri("https://example.org/a"),"discord").Private,
            "1.3 keeps rules and centered default");
        prefs.NearCursor = true;
        string json = Path.Combine(temp,"export.json");
        prefs.Export(json);
        var draft = legacy.Draft();
        var candidates = draft.Import(json);
        Check(draft.Entries.Count == 0 && Preferences.Resolve(draft.Match(uri,"telegram"),draft.Choices(list)) == null,
            "matching paths do not grant permission to route imported links");
        var local = draft.Choices(list);
        draft.BindImported(candidates,candidates.ToDictionary(e => e, e => local.Single(d => d.Entry.Id == e.Id)));
        Check(draft.NearCursor && draft.Match(uri,"telegram").Private && draft.Match(uri,"slack").Ask, "import rules and placement");
        Check(draft.Choices(list)[0].Name == "Проект" && draft.Choices(list)[2].Entry.Hidden, "import entries");
        Check(Preferences.Load(old).Routes.Count == 1, "import is a draft until save");
        string invalid = Path.Combine(temp,"invalid.json");
        foreach (var data in new[]{"{", "{}", "{\"Entries\":[],\"Routes\":[{\"Host\":\"\",\"Path\":\"/\",\"Target\":\"file\"}]}",
            "{\"Entries\":[],\"Routes\":[{\"Host\":\"example.org\",\"Path\":\"/\",\"Ask\":true,\"Private\":true}]}"})
        {
            File.WriteAllText(invalid,data);
            bool error = false;
            try { draft.Import(invalid); } catch (Exception) { error = true; }
            Check(error && draft.Routes.Count == 5, "invalid import keeps draft");
        }
        draft.Save(old);
        Check(Preferences.Load(old).Match(uri,"telegram").Target == second, "import keeps snapshot for save");
        Check(Preferences.Resolve(draft.Match(uri, "telegram"), draft.Choices(new[]{plain})) == null, "import cannot launch a missing browser");
        draft.Export(json);
        Check(!Preferences.Load(json).LoadFailed, "atomic export can replace old file");
        TransferChecks(temp,output,json,list,uri,first,second);
        RememberChecks(temp,output,list,uri,first,second);
        Check(SourceApp.Normalize("test.exe.exe") == null && SourceApp.Normalize("test.EXE.ExE") == null &&
            SourceApp.Normalize("test..exe") == null && SourceApp.Normalize("custom.agent.exe") == "custom.agent", "reject repeated suffixes");
        var broken = Preferences.Load(old);
        string before = File.ReadAllText(old);
        broken.Put(Rule("bad.example",first,"test.exe"));
        bool rejected = false;
        try { broken.Save(old); } catch (InvalidDataException) { rejected = true; }
        Check(rejected && File.ReadAllText(old) == before && !Preferences.Load(old).LoadFailed, "invalid draft cannot replace a readable file");
        Check(PickerPlacement.Offset(5,0,1920,430,10) == 15 && PickerPlacement.Offset(1910,0,1920,430,10) == 1470, "cursor work area");
        Check(PickerPlacement.Offset(-8,-1920,0,460,12) == -480 && PickerPlacement.Offset(690,40,710,800,8) == 40, "negative and small screen");
        Check(PickerPlacement.Offset(120,40,775,615,12) >= 40, "taskbar respected");

        prefs.NearCursor = false;
        var picker = new LinkPicker(uri.AbsoluteUri, uri, list, true, null, "telegram", prefs);
        var other = new LinkPicker(uri.AbsoluteUri, uri, list, true, null, "discord", prefs);
        Check(!other.TryAutoOpen(), "ask exception does not fall back");
        other.Close();
        var search = Find<TextBox>(picker,"PickerSearch");
        Check(picker.Shortcut(Key.F, ModifierKeys.Control) && ((Grid)search.Parent).Visibility == Visibility.Visible, "find shortcut");
        search.Text = "хром";
        Check(((FrameworkElement)search.Parent).Visibility == Visibility.Visible, "search stays open");
        search.Text = "Chromium проект";
        Capture(picker, Path.Combine(output,"search.png"));
        var shown = Buttons((FrameworkElement)picker.Content).Where(x => x.Tag is string).ToList();
        Check(shown.Count == 1 && AutomationProperties.GetAcceleratorKey(shown[0]) == "1", "search matches alias and browser");
        search.Text = "Работа";
        Capture(picker,Path.Combine(temp,"search-original.png"));
        Check(Buttons((FrameworkElement)picker.Content).Count(x=>x.Tag is string) == 1, "search original and exclude hidden");
        search.Text = "missing";
        Capture(picker,Path.Combine(temp,"no-match.png"));
        Check(!Buttons((FrameworkElement)picker.Content).Any(x=>x.Tag is string), "empty search result");
        Click(picker,"FindProfile");
        Check(search.Text == "" && ((Grid)search.Parent).Visibility == Visibility.Collapsed, "search cleared on close");
        var copy = prefs.Draft();
        var editor = picker.SettingsWindow(copy,list);
        var filter = Find<TextBox>(editor,"ProfileSearch");
        filter.Text = "работа";
        RenderDialog(editor,Path.Combine(output,"filtered.png"));
        var grip = Find<Thumb>(editor,"DragProfile");
        Check(grip.ActualWidth > 0 && grip.ActualHeight > 0, "drag handle arranged");
        grip.RaiseEvent(new DragStartedEventArgs(8,12) { RoutedEvent = Thumb.DragStartedEvent });
        grip.RaiseEvent(new DragDeltaEventArgs(0,63) { RoutedEvent = Thumb.DragDeltaEvent });
        grip.RaiseEvent(new DragCompletedEventArgs(0,63,false) { RoutedEvent = Thumb.DragCompletedEvent });
        Check(Find<TextBox>(editor,"ProfileName").Text.Contains("Profile 2"), "drag changes filtered order");
        filter.Text = "";
        RenderDialog(editor,Path.Combine(output,"reordered.png"));
        Click(editor,"GeneralTab");
        Find<CheckBox>(editor,"NearCursor").IsChecked = true;
        Check(Find<Button>(editor,"Export") != null && Find<Button>(editor,"Import") != null, "transfer actions");
        RenderDialog(editor,Path.Combine(output,"general.png"));
        Click(editor,"RulesTab");
        Check(Find<Button>(editor,"TestRule") != null, "tester reachable");
        RenderDialog(editor,Path.Combine(output,"sources.png"));
        Click(editor,"Save");
        Check(copy.NearCursor && copy.Entries[0].Id == options[2].Entry.Id && copy.Entries[1].Id == second &&
            copy.Entries[2].Id == first && !prefs.NearCursor, "drag and cursor saved in new settings only");
        var reordered = new List<Destination>(options);
        Check(LinkPicker.MoveProfile(reordered,new List<Destination>{options[0],options[2]},options[0],1) &&
            reordered[0] == options[2] && reordered[1] == options[1] && reordered[2] == options[0], "filtered reorder preserves nonmatching rows");
        Check(!LinkPicker.MoveProfile(reordered,options,options[0],-1), "bounds for profile reorder");
        var tester = picker.RuleTester(picker,prefs,options);
        var result = Find<TextBlock>(tester,"TestResult");
        var why = Find<TextBlock>(tester,"TestReason");
        CheckHint(tester,"TestUrl","несохранённые");
        CheckHint(tester,"RuleSource","Telegram.exe");
        CheckHint(tester,"TestReason","Параметры");
        var sim = Find<TextBox>(tester,"RuleSource");
        Check(sim.Text == "telegram.exe" && result.Text.Contains("Личный") && result.Text.Contains("Инкогнито") &&
            why.Text.Contains("Telegram"), "tester uses detected source, draft and private mode");
        RenderDialog(tester,Path.Combine(output,"tester.png"));
        sim.Clear();
        Check(why.ToolTip==null && String.IsNullOrEmpty(AutomationProperties.GetHelpText(why)),
            "no stale rule explanation for a new check");
        Check(result.Text == "Откроется окно выбора" && why.Text.Contains("Правила не применяются"),
            "tester explains unknown caller even for a matching address");
        sim.Text = "Discord.exe";
        Check(why.Text.Contains("Всегда спрашивать"), "tester explains ask");
        sim.Text = "Discord.exe.exe";
        Check(why.Text.Contains(".exe") && result.Text.Contains("имя процесса"), "tester explains invalid suffix");
        sim.Text = "Discord.exe";
        Find<TextBox>(tester,"TestUrl").Text = "other.org";
        Check(why.Text.Contains("нет подходящего"), "tester no match");
        Find<TextBox>(tester,"TestUrl").Text = "file:///C:/test";
        Check(result.Text == "Введите адрес", "tester rejects non-web input");
        Find<TextBox>(tester,"TestUrl").Clear();
        Check(result.Text=="" && why.Text=="" && !VisibleContent(tester).Contains(result),
            "no empty-state instructions before entering a link");
        tester.Close();
        var form = picker.RuleEditor(picker,null,prefs,options);
        var field = Find<TextBox>(form,"RuleSource");
        var menu = Find<Button>(form,"SourceMenu").ContextMenu;
        MenuPreview(menu,Path.Combine(output,"source-menu.png"));
        ((MenuItem)menu.Items[1]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Check(field.Text == "telegram.exe", "source application shortcut");
        int originalCount = prefs.Routes.Count;
        field.Text = "Discord.exe.exe";
        Find<TextBox>(form,"RuleAddress").Text = "misspelling.example";
        Click(form,"Save");
        Check(prefs.Routes.Count == originalCount, "invalid app name is not saved as a global rule");
        field.Text = "Discord.exe";
        Find<TextBox>(form,"RuleAddress").Text = "example.org/work";
        Find<CheckBox>(form,"AlwaysAsk").IsChecked = true;
        RenderDialog(form,Path.Combine(output,"ask.png"));
        Click(form,"Save");
        Check(prefs.Match(uri,"discord").Source == "discord" && prefs.Match(uri,"discord").Ask &&
            prefs.Match(uri,"discord").Target == null, "editor writes ask without target");
        form = picker.RuleEditor(picker,null,prefs,options);
        Find<TextBox>(form,"RuleSource").Text = "Slack";
        Find<CheckBox>(form,"AllAppLinks").IsChecked = true;
        RenderDialog(form,Path.Combine(output,"all-links.png"));
        Click(form,"Save");
        Check(prefs.Match(new Uri("https://other.example/"),"slack").Target == first, "editor writes source-only rule");
        form = picker.RuleEditor(picker,chat,prefs,options);
        RenderDialog(form,Path.Combine(output,"app-rule.png"));
        var targets = Find<Button>(form,"RuleTarget").ContextMenu;
        ((MenuItem)targets.Items[targets.Items.Count - 1]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Click(form,"Save");
        Check(prefs.Match(uri,"telegram") == chat && chat.Private && Find<Button>(form,"UseNormal").Visibility == Visibility.Visible,
            "cannot silently save a private rule as normal");
        Click(form,"UseNormal");
        Click(form,"Save");
        Check(!prefs.Match(uri,"telegram").Private && prefs.Match(uri,"telegram").Target == options.Last().Entry.Id,
            "explicit switch to normal mode");
        prefs.Put(chat);
        var culture = System.Threading.Thread.CurrentThread.CurrentUICulture;
        try
        {
            System.Threading.Thread.CurrentThread.CurrentUICulture = new System.Globalization.CultureInfo("en-US");
            var english = new LinkPicker(uri.AbsoluteUri, uri, list, false, null, "telegram", prefs);
            var enTest = english.RuleTester(english, prefs, options);
            Check(Find<TextBlock>(enTest,"TestReason").Text.Contains("Section") &&
                Find<TextBlock>(enTest,"TestResult").Text.Contains("Private"), "light English simulator");
            RenderDialog(enTest,Path.Combine(output,"tester-en.png"));
            enTest.Close();
            english.Close();
        }
        finally { System.Threading.Thread.CurrentThread.CurrentUICulture = culture; }
        Captured(temp,delegate { Check(picker.TryAutoOpen(),"specific rule dispatch"); }, "--incognito","--profile-directory=Default","--",uri.AbsoluteUri);
        picker.Close();
    }

    static void TransferChecks(string temp, string output, string json, List<Browser> list, Uri uri, string first, string second)
    {
        var browser = new Browser { Name = list[0].Name, FileName = list[0].FileName };
        browser.Profiles.Add(new BrowserProfile { Id = "Profile 1", Name = "Личный" });
        browser.Profiles.Add(new BrowserProfile { Id = "Default", Name = "Работа" });
        var other = new List<Browser> { browser };
        var imported = new Preferences();
        var candidates = imported.Import(json);
        var choices = imported.Choices(other);
        var work = new Uri("https://example.org/");
        Check(choices[0].Entry.Id == first && choices[0].Name == "Личный" && Preferences.Resolve(imported.Match(work,"slack"),choices) == null,
            "same profile directory on a second PC cannot inherit work alias or rule");
        var picker = new LinkPicker(work.AbsoluteUri,work,other,true,null,"slack",imported);
        Check(!picker.TryAutoOpen(), "pending import prompts");
        var dialog = picker.ImportReview(picker,imported,candidates,choices);
        CheckHint(dialog,"ImportTarget");
        RenderDialog(dialog,Path.Combine(output,"review-profiles.png"));
        Click(dialog,"Cancel");
        Check(dialog.Tag == null && imported.Entries.Count == 0, "cancel review leaves profiles alone");
        dialog = picker.ImportReview(picker,imported,candidates,choices);
        var menu = Find<Button>(dialog,"ImportTarget").ContextMenu;
        menu.RaiseEvent(new RoutedEventArgs(ContextMenu.OpenedEvent));
        ((MenuItem)menu.Items[2]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Click(dialog,"Save");
        Check(imported.Match(work,"slack").Target == second && Preferences.Resolve(imported.Match(work,"slack"),imported.Choices(other)).Original == "Работа",
            "confirmed local profile receives imported rule");
        Check(imported.Match(uri,"telegram").PendingProfile != null && imported.Match(uri,"slack").Ask, "skipped profile stays manual even after remapping");
        string path = Path.Combine(temp,"reviewed.json");
        imported.SetOrder(imported.Choices(other));
        imported.Save(path);
        var reopened = Preferences.Load(path);
        var pending = reopened.Match(uri,"telegram");
        Check(pending.Private && Preferences.Resolve(pending,reopened.Choices(other)) == null, "pending rule remains manual across restarts");
        var again = new Preferences();
        var reimport = again.Import(path);
        Check(reimport.Count == 3 && again.Match(work,"slack").Target != again.Match(uri,"telegram").Target,
            "skipped and mapped profiles with the same original folder stay separate after re-export");
        var form = picker.RuleEditor(picker,pending,reopened,reopened.Choices(other));
        Click(form,"Save");
        Check(reopened.Match(uri,"telegram") == pending, "editing needs explicit destination");
        ((MenuItem)Find<Button>(form,"RuleTarget").ContextMenu.Items[1]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Click(form,"Save");
        Check(reopened.Match(uri,"telegram").Private && Preferences.Resolve(reopened.Match(uri,"telegram"),reopened.Choices(other)).Entry.Id == first,
            "explicit edit restores private rule");
        var swapped = new Preferences();
        candidates = swapped.Import(json);
        swapped.BindImported(candidates,new Dictionary<Entry,Destination>{{candidates[0],choices[1]},{candidates[1],choices[0]}});
        Check(swapped.Match(work,"slack").Target == second && swapped.Match(uri,"telegram").Target == first, "simultaneous profile swap does not cascade");
        picker.Close();
    }

    static void RememberChecks(string temp, string output, List<Browser> list, Uri uri, string first, string second)
    {
        string file = Path.Combine(temp,"quick.json");
        var rules = new Preferences();
        rules.Put(Rule("example.org/work",second));
        rules.Put(Rule("example.org/work",null,"telegram"));
        rules.Save(file);
        var picker = new LinkPicker(uri.AbsoluteUri,uri,list,true,file,"Telegram.exe",null);
        var menu = picker.ScopeMenu();
        string caption = AutomationProperties.GetName((MenuItem)menu.Items[2]);
        int global = 2 + Route.Scopes(uri).Count();
        Check(caption.Contains("Telegram") && caption.Contains("Всегда спрашивать") &&
            AutomationProperties.GetName((MenuItem)menu.Items[global]).Contains("Все приложения"), "quick menu distinguishes exception and global");
        MenuPreview(menu,Path.Combine(output,"quick-source.png"));
        ((MenuItem)menu.Items[2]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Captured(temp,delegate { picker.Open(rules.Choices(list)[0],true); }, "--incognito","--profile-directory=Profile 1","--",uri.AbsoluteUri);
        var saved = Preferences.Load(file);
        Check(saved.Routes.Count == 2 && saved.Match(uri,"telegram").Target == first && saved.Match(uri,"telegram").Private &&
              saved.Match(uri,"slack").Target == second && !saved.Match(uri,"discord").Private, "quick save replaces Telegram exception alone");
        picker = new LinkPicker(uri.AbsoluteUri,uri,list,true,file,"Telegram",null);
        ((MenuItem)picker.ScopeMenu().Items[global]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Captured(temp,delegate { picker.Open(saved.Choices(list)[0],false); }, "--profile-directory=Profile 1","--",uri.AbsoluteUri);
        saved = Preferences.Load(file);
        Check(saved.Match(uri,"slack").Target == first && saved.Match(uri,"telegram").Private, "explicit global save preserves app override");
    }
}
