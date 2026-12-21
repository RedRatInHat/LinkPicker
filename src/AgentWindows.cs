using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Map = System.Collections.Generic.Dictionary<string,object>;

internal sealed partial class LinkPicker
{
    // Only application controls. Installation, integration permissions, file
    // pickers, external Windows settings and confirmation dialogs stay local.
    private static readonly HashSet<string> AgentButtons=new HashSet<string>(new[]{
        "CloseWindow","Settings","ProfilesTab","RulesTab","GeneralTab","AgentsTab","Language",
        "FindProfile","Scope","NewRule","EditRule","DeleteRule","TestRule","SourceMenu","RuleTarget",
        "MoveUp","MoveDown","Branch","PageOnly","UseNormal","NearCursor","VisibleProfile","AllAppLinks",
        "AlwaysAsk","Private","Cancel","Save","ProfileName","ProfileSearch","RuleAddress","RuleSource","TestUrl"
    });
    private static IEnumerable<FrameworkElement> ControlsOf(DependencyObject target)
    {
        foreach (var item in LogicalTreeHelper.GetChildren(target).OfType<FrameworkElement>())
        {
            if (item.Visibility!=Visibility.Visible) continue;
            if ((item is ButtonBase || item is TextBox) && (AgentButtons.Contains(item.Name) || item.Name.StartsWith("Locale_",StringComparison.Ordinal)))
                yield return item;
            var button=item as Button;
            var popup=button==null?null:button.Tag as Popup;
            if (popup!=null && popup.IsOpen)
                foreach (var nested in ControlsOf(popup.Child)) yield return nested;
            foreach (var nested in ControlsOf(item)) yield return nested;
        }
    }

    private Window ActiveDialog()
    {
        Window found=standalone ?? this;
        while (true)
        {
            Window next=found.OwnedWindows.Cast<Window>().LastOrDefault(w=>w.IsVisible);
            if (next==null) return found;
            found=next;
        }
    }

    private ContextMenu AgentMenu(FrameworkElement element)
    {
        if (element==scopeButton) return ScopeMenu();
        return element.Name=="RuleTarget" || element.Name=="SourceMenu" ? element.ContextMenu : null;
    }

    private object Description(FrameworkElement element,string key)
    {
        var box=element as CheckBox;
        var field=element as TextBox;
        var menu=AgentMenu(element);
        return new {id=key,label=AutomationProperties.GetName(element),enabled=element.IsEnabled,
            value=field!=null ? (object)field.Text : box!=null ? box.IsChecked : null,
            items=menu==null ? null : menu.Items.OfType<MenuItem>()
                .Select(m=>AutomationProperties.GetName(m)).ToArray()};
    }

    internal object WindowAction(Map args,Action<Action> after)
    {
        string action=args.Get<string>("action");
        Window current=ActiveDialog();
        string host=address==null || address.IsFile ? null : Route.Authority(address);
        bool localFile=address!=null && address.IsFile;
        bool dialog=current!=this;
        if (action=="summary") return new {window=PickerChannel.Id,host,localFile,source=sourceApp,dialog,title=current.Title};
        if (action=="focus") { current.WindowState=WindowState.Normal; return new {focused=current.Activate()}; }
        if (action=="move")
        {
            AgentTools.Require(args.ContainsKey("x") && args.ContainsKey("y"),"x and y are required.");
            Rect screen=SystemParameters.WorkArea;
            current.Left=Math.Max(screen.Left,Math.Min(args.Get<int>("x"),screen.Right-current.ActualWidth));
            current.Top=Math.Max(screen.Top,Math.Min(args.Get<int>("y"),screen.Bottom-current.ActualHeight));
            return new {left=current.Left,top=current.Top};
        }
        AgentTools.Require(current.IsEnabled && current.Tag!=RemovalDialog,"Finish the current system dialog first.");
        if (action=="close") { after(current.Close); return new {closing=true}; }
        var ids=new Dictionary<string,FrameworkElement>();
        foreach (var control in ControlsOf(current))
        {
            string key=control.Name;
            int seq=1;
            while (ids.ContainsKey(key)) key=control.Name+"_"+(++seq);
            ids.Add(key,control);
        }
        if (action=="inspect")
        {
            var profiles=address==null || destinations==null ? null : destinations.Where(x=>!x.Entry.Hidden && x.Contains(pickerSearch.Text.Trim())).Select(AgentTools.Profile).ToArray();
            var notes=dialog ? new[]{"TestResult","TestReason"}.Select(n=>LogicalTreeHelper.FindLogicalNode(current,n) as TextBlock)
                .Where(e=>e!=null).Select(e=>e.Text).ToArray() : null;
            return new {window=PickerChannel.Id,host,localFile,source=sourceApp,dialog,title=current.Title,profiles,notes,
                search=pickerSearch==null?null:pickerSearch.Text, scope=scope==null?null:scope.Label,
                controls=ids.Select(x=>Description(x.Value,x.Key)).ToArray()};
        }
        if (action=="activate" || action=="select" || action=="set_text")
        {
            FrameworkElement item;
            AgentTools.Require(ids.TryGetValue(args.Get("control",""),out item) && item.IsEnabled,"Unknown or disabled control.");
            item.BringIntoView();
            if (action=="set_text")
            {
                var field=item as TextBox;
                var value=args.Get<string>("text");
                AgentTools.Require(field!=null && !field.IsReadOnly && value!=null && value.Length<=16384 &&
                    (field.MaxLength==0 || value.Length<=field.MaxLength) && !value.Any(Char.IsControl),"Invalid field or value.");
                field.Text=value;
            }
            else if (action=="select")
            {
                var menu=AgentMenu(item);
                int index=args.Get("index",-1);
                AgentTools.Require(menu!=null && index>=0 && index<menu.Items.Count,"Invalid menu item.");
                var option=menu.Items[index] as MenuItem;
                AgentTools.Require(option!=null && option.IsEnabled,"Unavailable option.");
                menu.IsOpen=false;
                option.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            }
            else if (item is CheckBox) ((CheckBox)item).IsChecked=((CheckBox)item).IsChecked!=true;
            else
            {
                var button=item as Button;
                AgentTools.Require(button!=null,"Expected a button.");
                after(delegate { if (button.IsEnabled && button.IsVisible && ActiveDialog()==current)
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); });
            }
            return new {accepted=true};
        }
        if (current==standalone && action=="settings") return new {opening=false,alreadyOpen=true};
        AgentTools.Require(!dialog,"Finish the settings dialog first.");
        if (action=="settings") { after(ShowSettings); return new {opening=true}; }
        if (action=="refresh")
        {
            var p=Preferences.Load(settingsPath);
            if (p.LoadFailed) throw new InvalidOperationException();
            prefs=p;
            if (p.Language!=null) Strings.Use(p.Language);
            scope=null;
            RenderPicker(address==null ? null : Browsers.Find(association));
            return new {refreshed=true};
        }
        AgentTools.Require(address!=null,"This window has no URL.");
        if (action=="read_url") return new {url=localFile ? address.AbsoluteUri : url};
        if (action=="copy") { CopyText(url); return new {copied=true}; }
        if (action=="search")
        {
            string query=args.Get("text","");
            if (query=="") ClearSearch();
            else { BeginSearch(); pickerSearch.Text=query; }
            return new {matches=choices.Count};
        }
        if (action=="choose")
        {
            var d=AgentTools.Find(destinations.Where(x=>x.Contains(pickerSearch.Text.Trim())),args.Get<string>("profile"));
            bool priv=args.Get<bool>("private");
            AgentTools.Require(!launching && (!priv || d.Browser.PrivateSwitch!=null),"Profile or private mode unavailable.");
            // A successful browser dispatch must never be repeated just because a settings save failed.
            var fresh=Preferences.Load(settingsPath);
            AgentTools.Require(!fresh.LoadFailed,"Settings unavailable.");
            d=AgentTools.Find(fresh.Choices(browsers),AgentTools.Id(d));
            d.Browser.Open(url,d.LaunchProfile(scope!=null),priv);
            launching=true;
            bool remember=scope!=null, saved=false;
            try { if (remember) { var draft=Remember(d,priv); draft.Save(settingsPath); saved=true; } }
            catch (Exception) { }
            after(Close);
            return new {opened=true,remember,saved};
        }
        throw new AgentFault("Unknown action.");
    }

    private static readonly object RemovalDialog=new object();
    internal void RunWindow()
    {
        using (var channel=new PickerChannel(this)) ShowDialog();
    }
}
