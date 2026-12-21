using System;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Globalization;

internal static partial class Checks
{
    const string link = "https://example.org/a%20b?x=1&z=2#end";
    static int checks;
    static void Check(bool success, string what)
    {
        if (!success) throw new Exception("FAILED: " + what);
        checks++;
    }

    internal static void Capture(LinkPicker picker, string output)
    {
        var root = (FrameworkElement)picker.Content;
        root.Measure(new Size(Double.PositiveInfinity,Double.PositiveInfinity));
        root.Arrange(new Rect(new Point(), root.DesiredSize));
        root.UpdateLayout();
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth + 44), (int)Math.Ceiling(root.ActualHeight + 30), 96, 96, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(picker.Background, null, new Rect(0,0,bitmap.PixelWidth,bitmap.PixelHeight));
            dc.DrawRectangle(new VisualBrush(root), null, new Rect(22,16,root.ActualWidth,root.ActualHeight));
        }
        bitmap.Render(visual);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap));
        using(var target = File.Create(output)) png.Save(target);
    }

    static IEnumerable<Button> Buttons(DependencyObject node)
    {
        if (node is Button) yield return (Button)node;
        for (int i=0; i<VisualTreeHelper.GetChildrenCount(node); i++)
            foreach (Button b in Buttons(VisualTreeHelper.GetChild(node,i))) yield return b;
    }

    static void DefaultsChecks(string temp,string output)
    {
        const string app="LinkPicker.WebLink", file="LinkPicker.HTML",other="Other.ProgID", package="Example_123!LinkPicker";
        Func<string,string> desktop=t=>t.StartsWith(".") ? file : app.ToUpperInvariant();
        Check(LinkPicker.ResolveDefaults(app,file,desktop)==LinkDefaults.All &&
            LinkPicker.ResolveDefaults(package,package,t=>package)==LinkDefaults.All,"desktop and MSIX handler IDs");
        Check(LinkPicker.ResolveDefaults(app,file,t=>t=="https" ? other : desktop(t))==(LinkDefaults.Http|LinkDefaults.Files) &&
            LinkPicker.ResolveDefaults(app,file,t=>t=="http" ? other : desktop(t))==(LinkDefaults.Https|LinkDefaults.Files),"independent protocols");
        Check(LinkPicker.ResolveDefaults(app,file,t=>t==".htm" ? other : desktop(t))==(LinkDefaults.Web|LinkDefaults.Html) &&
            LinkPicker.ResolveDefaults(app,file,t=>t==".html" ? other : desktop(t))==(LinkDefaults.Web|LinkDefaults.Htm),"independent file types");
        Check(!LinkPicker.NeedsDefaults(LinkPicker.ResolveDefaults(app,file,t=>t==".htm" ? null : desktop(t))) &&
            LinkPicker.ResolveDefaults(null,file,desktop)==LinkDefaults.Unregistered,"avoid automatic redirects on missing data");
        Check(LinkPicker.ResolveDefaults(Installation.PortableProg,Installation.PortableHtml,desktop)==LinkDefaults.None,
            "desktop default does not count as portable");
        Check(LinkPicker.MissingTypes(LinkDefaults.Web)==".html, .htm" &&
              LinkPicker.MissingTypes(LinkDefaults.Web|LinkDefaults.Htm)==".html","web-only and mixed upgrades");
        for (int mask=0;mask<16;mask++)
        {
            var expected=(LinkDefaults)mask;
            var handlers=new Dictionary<string,string> {
                {"http",(expected & LinkDefaults.Http)!=0 ? app : other},
                {"https",(expected & LinkDefaults.Https)!=0 ? app : other},
                {".html",(expected & LinkDefaults.Html)!=0 ? file : other},
                {".htm",(expected & LinkDefaults.Htm)!=0 ? file : other}
            };
            Check(LinkPicker.ResolveDefaults(app,file,t=>handlers[t])==expected,"all combinations of Windows associations "+mask);
        }
        var clients=new List<AgentClient>();
        var apps=new List<Browser>{new Browser{Name="Demo",FileName=Path.Combine(temp,"demo.exe")}};
        foreach (var state in new[] { LinkDefaults.None, LinkDefaults.Http, LinkDefaults.Https, LinkDefaults.Web,
                                      LinkDefaults.Web|LinkDefaults.Htm, LinkDefaults.Files, LinkDefaults.All,
                                      LinkDefaults.Unknown, LinkDefaults.Unregistered })
        {
            var links=new AgentLinks(Path.Combine(temp,"default-"+state),Installation.Exe,clients);
            var packageSettings=new Dictionary<string,object>();
            bool prompt=state!=LinkDefaults.All && state!=LinkDefaults.Unknown && state!=LinkDefaults.Unregistered;
            int installed=0;
            int exitCode=LinkPicker.ConfigureDefaults(state,()=>installed++);
            Check(installed==(prompt ? 1 : 0) && (exitCode==0)==(prompt || state==LinkDefaults.All),"installer prompt "+state);
            int calls=0;
            var current=state;
            foreach (var mode in new[]{"setup","first","repeat"})
            {
                var host=new LinkPicker(null,null,apps,true) {Connections=links,CheckDefaults=()=>current,LaunchDefaults=()=>calls++};
                bool first;
                var view=host.StandaloneSettings(mode!="setup",out first);
                Check(first==(mode=="first") && (mode!="setup" || !File.Exists(links.Ledger)),"first interactive start only "+mode);
                host.OnFirstDisplay(view,mode!="setup",null);
                Check(calls==(prompt && mode=="repeat" ? 1 : 0),"no duplicate window after desktop install");
                host.OnFirstDisplay(view,mode!="setup",packageSettings);
                Check(calls==(prompt && mode!="setup" ? 1 : 0),"automatic redirect only once for missing associations "+state);
                if (state==LinkDefaults.All)
                {
                    Check(Find<TextBox>(view,"ProfileSearch")!=null &&
                        LogicalTreeHelper.FindLogicalNode(view,"WindowsSettings")==null,"already configured opens profiles directly");
                    if (mode=="first") RenderDialog(view,Path.Combine(output,"start-ready.png"));
                    Click(view,"GeneralTab");
                }
                var card=Find<Border>(view,"DefaultCard");
                Check((card.Visibility==Visibility.Visible)==(state!=LinkDefaults.Unregistered),"Windows associations available "+state);
                string text=Find<TextBlock>(view,"DefaultStatus").Text;
                if (state==LinkDefaults.All) Check(text=="HTTP, HTTPS, .html, .htm","all four defaults confirmed");
                if (state==LinkDefaults.Web) Check(text.Contains(".html, .htm") && !text.Contains("HTTP"),"only files missing");
                if (state==(LinkDefaults.Web|LinkDefaults.Htm)) Check(text.EndsWith(".html"),"only HTML missing");
                if (prompt) CheckHint(view,"WindowsSettings","LinkPicker");
                if (state==LinkDefaults.Http) Check(text.Contains("HTTPS") && !text.Replace("HTTPS","").Contains("HTTP"),"only HTTPS needed");
                if (state==LinkDefaults.Https) Check(text.Contains("HTTP") && !text.Contains("HTTPS"),"only HTTP needed");
                if (mode=="first" && state==LinkDefaults.Http)
                {
                    RenderDialog(view,Path.Combine(output,"start-partial.png"));
                    Find<CheckBox>(view,"NearCursor").IsChecked=true;
                    current=LinkDefaults.All;
                    Click(view,"ProfilesTab");
                    Click(view,"GeneralTab");
                    Check(Find<TextBlock>(view,"DefaultStatus").Text=="HTTP, HTTPS, .html, .htm" &&
                        Find<CheckBox>(view,"NearCursor").IsChecked==true,"completion clears the prompt without dropping the draft");
                    current=state;
                }
                view.Close();
                host.Close();
            }
        }
    }

    static void RemovalChecks(string temp,string output)
    {
        foreach (var state in new[] { LinkDefaults.None, LinkDefaults.Http, LinkDefaults.Https,
                                      LinkDefaults.All, LinkDefaults.Html, LinkDefaults.Htm, LinkDefaults.Unknown, LinkDefaults.Unregistered })
        {
            var links=new AgentLinks(Path.Combine(temp,"uninstall-"+state),Installation.Exe,new List<AgentClient>());
            int redirects=0, removals=0;
            var host=new LinkPicker(null,null,new List<Browser>(),true) {
                Connections=links, CheckDefaults=()=>state, LaunchDefaults=()=>redirects++, BeginRemoval=()=>removals++
            };
            links.Cleanup(null,false);
            var dialog=host.ConfirmRemoval(host);
            Check(dialog.ShowInTaskbar && dialog.WindowStartupLocation==WindowStartupLocation.CenterScreen,
                "standalone uninstaller is visible from the taskbar");
            Check((LogicalTreeHelper.FindLogicalNode(dialog,"DefaultRemovalNote")!=null)==((state & LinkDefaults.All)!=0),
                "explain browser selection only for active defaults "+state);
            if (state==LinkDefaults.All) RenderDialog(dialog,Path.Combine(output,"uninstall-default.png"));
            Click(dialog,"Cancel");
            Check(redirects==0 && removals==0 && File.Exists(links.Ledger),"cancel leaves agent state intact "+state);
            dialog=host.ConfirmRemoval(host);
            Click(dialog,"Save");
            Check(redirects==0 && removals==1 && !File.Exists(links.Ledger),"uninstall regardless of link defaults "+state);
            host.Close();
        }
    }

    static void SourceChecks()
    {
        string supplied;
        Uri result;
        Check(LinkPicker.TryRequest(new[] { link }, out result, out supplied) &&
            supplied == null && result.OriginalString == link, "ordinary Windows URL request");
        Check(LinkPicker.TryRequest(new[] { "--source", "Telegram.EXE", link }, out result, out supplied) &&
            result.OriginalString == link && SourceApp.Detect(supplied) == "telegram", "explicit source wins, preserves URL");
        foreach (var args in new[] {
            new[] { "--source", "", link }, new[] { "--source", @"C:\Demo.exe", link },
            new[] { "--source", "demo", "file:///C:/test" }, new[] { link, "--source", "demo" },
            new[] { "--source", "demo", link, link }, new[] { "--other", "demo", link }
        }) Check(!LinkPicker.TryRequest(args, out result, out supplied), "invalid source or URL arguments");

        Check(SourceApp.Resolve(new[] { "Slack.exe", "Discord.exe" }, () => "Telegram") == "slack",
            "nearest parent before foreground");
        Check(SourceApp.Resolve(new[] { "rundll32", "LinkPicker.Portable.exe", "Discord" },
            delegate { throw new Exception("unnecessary fallback"); }) == "discord", "skip launcher ancestors");
        Check(SourceApp.Resolve(new[] { "RuntimeBroker.exe", "other" }, () => "Outlook.exe") == "outlook",
            "stop at shared Windows broker and consult foreground");
        Check(SourceApp.Resolve(new string[0], () => "Telegram.exe") == "telegram", "foreground fallback");
        Check(SourceApp.Resolve(new[] { "explorer" }, () => "LinkPicker") == null &&
            SourceApp.Resolve(new string[0], () => null) == null, "no meaningful source");
        Check(SourceApp.Resolve(new string[0], delegate { throw new ArgumentException(); }) == null,
            "vanished foreground process");

        var exe = Assembly.GetExecutingAssembly().Location;
        using (var probe = Process.Start(new ProcessStartInfo(exe, "--test-source") {
            UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true }))
        {
            Check(probe.WaitForExit(10000) && probe.ExitCode == 0 &&
                probe.StandardOutput.ReadToEnd().Trim() == SourceApp.Normalize(Path.GetFileName(exe)),
                "live Windows parent resolution from a child process");
        }
    }

    static void LogInstalled()
    {
        foreach (string scheme in new[]{"https","http",".html",".htm"})
        {
            var timer = Stopwatch.StartNew();
            var detected = Browsers.Find(scheme);
            Console.WriteLine("{0}: {1} browsers in {2} ms", scheme, detected.Count, timer.ElapsedMilliseconds);
            foreach (Browser b in detected)
            {

                Check(!String.Equals(Path.GetFileName(b.FileName),"LinkPicker.exe", StringComparison.OrdinalIgnoreCase), "recursive handler");
                foreach (var p in b.Profiles)
                    Check(!b.Command(link, p).UseShellExecute, "profile launch");
            }
            Check(detected.Select(b=>b.FileName).Distinct(StringComparer.OrdinalIgnoreCase).Count() == detected.Count,"duplicates");
        }
    }

    static void Write(string dir, string name, string text)
    {
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir,name), text, new UTF8Encoding(false));
    }

    static void CheckDispatch(Browser browser, int index, string temp, params string[] expected)
    {
        string record = Path.Combine(temp, "args-" + Guid.NewGuid().ToString("N"));
        Environment.SetEnvironmentVariable("LINKPICKER_TEST_CAPTURE", record);
        try
        {
            var picker = new LinkPicker(link, new Uri(link), new List<Browser> { browser });
            Capture(picker, Path.Combine(temp, "test.png"));
            var buttons = Buttons((FrameworkElement)picker.Content).Where(b => b.Tag is string).ToList();
            Check(buttons.Count == Math.Max(browser.Profiles.Count, 1), "row count");
            buttons[index].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var timer = Stopwatch.StartNew();
            while (!File.Exists(record) && timer.ElapsedMilliseconds < 4500) Thread.Sleep(20);
            Check(File.Exists(record), "child process started");
            string[] actual = File.ReadAllLines(record);
            Check(actual.SequenceEqual(expected), "process arguments: "+String.Join(" ",actual));
        }
        finally { Environment.SetEnvironmentVariable("LINKPICKER_TEST_CAPTURE", null); }
    }

    static void Tests(string temp, string output)
    {
        Uri result;
        foreach (string value in new[] { "https://example.org/a?b&c#fragment", "http://localhost:81/", "http://[::1]:81/", "https://пример.рф/путь" })
            Check(LinkPicker.TryLink(new[] { value }, out result), value);
        foreach (string value in new[] { "file:///C:/test", "mailto:test", "https://", "https://example.org/a\"b", "http://bad\\link", "https://example.org/a\nb" })
            Check(!LinkPicker.TryLink(new[] { value }, out result), value);
        Check(!LinkPicker.TryLink(new[] { link, link }, out result), "extra argument");
        foreach (string id in new [] { "", "..", ".", "../profile", @"..\outside", "System Profile", "Guest Profile", "dir\"", "dir." })
            Check(!ProfileReader.ValidFolder(id),id);
        string launcher = Path.Combine(temp,"Test Browser.exe");
        File.Copy(Assembly.GetExecutingAssembly().Location, launcher);
        Check(Browsers.Executable(launcher) == launcher, "portable executable");
        Check(Browsers.Executable(Path.Combine(temp,"Missing.exe")) == null, "missing executable");
        string self = Path.Combine(temp,"LinkPicker.exe");
        File.Copy(launcher, self);
        Check(Browsers.Executable(self) == null, "chooser recursion");
        var chromium = new Browser { Name = "Chromium", FileName = launcher };
        string root = Path.Combine(temp,"User Data");
        foreach (string id in new[] { "Default", "Profile 1", "Profile 2", "System Profile", "Guest Profile", "Hidden", "Ephemeral" })
            Write(Path.Combine(root,id),"Preferences","{}");
        Write(root,"Local State","{\"profile\":{\"profiles_order\":[\"Profile 1\",\"Profile 1\",\"Stale\",\"Default\"],\"info_cache\":{"+
            "\"Default\":{\"name\":\"Личный\"},\"Profile 1\":{\"name\":\"Работа\"},\"Profile 2\":{\"name\":\"Работа\"},"+
            "\"System Profile\":{},\"Guest Profile\":{},\"Hidden\":{\"is_omitted\":true},\"Ephemeral\":{\"is_ephemeral\":true},\"Stale\":{}}}}");
        ProfileReader.Populate(chromium);
        Check(chromium.Profiles.Count == 3, "stale and special profiles omitted");
        Check(chromium.Profiles[0].Name == "Работа · Profile 1" && chromium.Profiles[1].Name == "Личный", "order and duplicate names");
        CheckDispatch(chromium,0,temp,"--profile-directory=Profile 1","--",link);
        CheckDispatch(chromium,1,temp,"--profile-directory=Default","--",link);
        var single = new Browser { Name = "Single", FileName = launcher };
        single.Profiles.Add(chromium.Profiles[0]);
        CheckDispatch(single,0,temp,link);
        var plain = new Browser { Name = "Unknown", FileName = launcher };
        CheckDispatch(plain,0,temp,link);
        var opera = new Browser { Name = "Opera GX",FileName = launcher };
        string operaRoot = Path.Combine(temp, "Opera GX Stable");
        Write(Path.Combine(operaRoot,"_side_profiles","55440"), "55440_sideprofile.json", "{\"name\":\"Игры\"}");
        ProfileReader.ReadOpera(opera,operaRoot);
        Check(opera.Profiles.Count == 2 && opera.Profiles[1].Name == "Игры","Opera GX profiles");
        CheckDispatch(opera,0,temp,link);
        CheckDispatch(opera,1,temp,"--side-profile-name=55440","--with-feature:side-profiles","--",link);

        var firefox = new Browser { Name = "Firefox", FileName = launcher };
        string ff = Path.Combine(temp,"Mozilla Firefox");
        string work = Path.Combine(ff,@"Profiles\work 2");
        Directory.CreateDirectory(work);
        Directory.CreateDirectory(Path.Combine(ff,@"Profiles\default"));
        Write(ff,"profiles.ini","[General]\nStartWithLastProfile=1\n[Profile0]\nName=Обычный\nIsRelative=1\nPath=Profiles/default\nStoreID=group\n" +
            "[Install123]\nDefault=none\n[Profile1]\nName=Рабочий\nIsRelative=0\nPath=" + work + "\n[Profile2]\nPath=Profiles/missing\n");
        ProfileReader.ReadFirefox(firefox,ff);
        Check(firefox.Profiles.Count == 2 && firefox.Profiles[1].Name == "Рабочий", "Firefox profiles.ini");
        CheckDispatch(firefox,1,temp,"--profile",work,"-url",link);
        string sqlite = Path.Combine(output,"test-group.sqlite");
        if (File.Exists(sqlite))
        {
            Directory.CreateDirectory(Path.Combine(ff,"Profile Groups"));
            Directory.CreateDirectory(Path.Combine(ff,@"Profiles\extra"));
            File.Copy(sqlite,Path.Combine(ff,@"Profile Groups\group.sqlite"));
            firefox.Profiles.Clear();
            ProfileReader.ReadFirefox(firefox, ff);
            Check(firefox.Profiles.Count == 3 && firefox.Profiles[0].Name=="Личный" && firefox.Profiles[1].Name=="Новый", "Firefox selectable profiles");
            CheckDispatch(firefox,1,temp,"--profile",Path.Combine(ff,@"Profiles\extra"),"-url",link);
        }

        Features(temp, output, chromium, firefox, opera, plain);
        var many = new LinkPicker(link, new Uri(link), new List<Browser>());
        for (int i=0;i<20;i++) plain.Profiles.Add(new BrowserProfile{Id = "Profile "+i, Name = new string('Я', 140) + i});
        many.Fill(new List<Browser> {plain});
        Capture(many,Path.Combine(output,"many.png"));
        var manyButtons = Buttons((FrameworkElement)many.Content).Where(b => b.Tag is string).ToList();
        Check(manyButtons.Count == 20 && AutomationProperties.GetAcceleratorKey(manyButtons[8]) == "9" &&
              String.IsNullOrEmpty(AutomationProperties.GetAcceleratorKey(manyButtons[9])), "long list keys");
        for (int i = 0; i < manyButtons.Count; ++i)
        {
            var badge = LogicalTreeHelper.FindLogicalNode(manyButtons[i],"ShortcutNumber") as Border;
            Check(i < 9 ? badge != null && badge.Visibility == Visibility.Visible && DockPanel.GetDock(badge) == Dock.Right &&
                ((TextBlock)badge.Child).Text == (i+1).ToString() : badge == null, "number badge position and limit");
        }
        Check(((FrameworkElement)many.Content).ActualHeight < 700, "long list scroll");
        var scroll = ((StackPanel)many.Content).Children.OfType<ScrollViewer>().Single();
        Check(scroll.ScrollableHeight > 0 && scroll.ViewportHeight > 0, "scrollable choices");
        many.Fill(new List<Browser>());
        Capture(many,Path.Combine(temp,"empty.png"));
        Check(Buttons((FrameworkElement)many.Content).Any(b => b.Name == "AddBrowser"),"add browser available when empty");
        many.Close();
    }

    [STAThread]
    public static int Main(string[] args)
    {
        string capture = Environment.GetEnvironmentVariable("LINKPICKER_TEST_CAPTURE");
        if (capture != null)
        {
            File.WriteAllLines(capture + ".tmp", args);
            File.Move(capture + ".tmp", capture);
            return 0;
        }
        Console.OutputEncoding = Encoding.UTF8;
        if (args.Length==3 && args[0]=="--mcp" && args[1]=="test0")
            return AgentServer.Run(args, new AgentLinks(Environment.CurrentDirectory, Installation.Exe,
                new List<AgentClient>{new AgentClient{Id="test0"}}));
        if (args.Length == 1 && args[0] == "--test-source")
        {
            Console.WriteLine(SourceApp.Detect(null));
            return 0;
        }
        string output = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        string temp = Path.Combine(output,"fixture-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            SourceChecks();
            LogInstalled();
            Check(LinkPicker.DefaultSettings().StartsWith("ms-settings:defaultapps"), "settings target");
            foreach (string culture in new[] {"en-US", "ru-RU"})
            {
                Thread.CurrentThread.CurrentUICulture = new CultureInfo(culture);
                var setup = new LinkPicker(null, null, new List<Browser>(),true) { CheckDefaults=()=>LinkDefaults.None };
                bool first;
                var window=setup.StandaloneSettings(false,out first);
                RenderDialog(window, Path.Combine(temp, "setup.png"));
                string name = AutomationProperties.GetName(Find<Button>(window,"WindowsSettings"));
                Check(name == (culture == "en-US" ? "Open Windows Settings" : "Открыть настройки Windows"), "localized setup");
                window.Close();
                setup.Close();
            }
            DefaultsChecks(temp,output);
            RemovalChecks(temp,output);
            LanguageChecks(temp,output);
            Tests(temp,output);
            Console.WriteLine("Passed {0} checks",checks);
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        finally
        {
            if (Path.GetDirectoryName(temp) == output && Path.GetFileName(temp).StartsWith("fixture-"))
                Directory.Delete(temp, true);
        }
    }
}
