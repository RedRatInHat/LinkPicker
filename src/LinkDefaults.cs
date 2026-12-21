using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;

// The shell resolves the effective association, including a packaged handler.
// Registering a candidate and selecting it as the default are separate actions.
[Flags]
internal enum LinkDefaults
{
    None = 0, Http = 1, Https = 2, Html = 4, Htm = 8,
    Web = Http | Https, Files = Html | Htm, All = Web | Files,
    Unknown = 16, Unregistered = 32
}

internal sealed partial class LinkPicker
{
    [DllImport("shlwapi.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
    private static extern int AssocQueryStringW(uint flags, uint field, string scheme, string extra,
        StringBuilder output, ref uint length);

    internal static string Association(string type, bool packaged)
    {
        const uint IsProtocol=0x1000, ProgId=20, AppId=21;
        var buffer=new StringBuilder(2048);
        uint length=(uint)buffer.Capacity;
        uint flags=type.StartsWith(".",StringComparison.Ordinal) ? 0 : IsProtocol;
        int hr=AssocQueryStringW(flags,packaged ? AppId : ProgId,type,null,buffer,ref length);
        if (hr==0 && buffer.Length>0) return buffer.ToString();
        if (hr==unchecked((int)0x80070483)) return ""; // ERROR_NO_ASSOCIATION
        // A traditional handler may have no AUMID. A valid ProgID still means
        // there is a known handler and it isn't our packaged application.
        if (packaged && Association(type,false)!=null) return "";
        return null;
    }

    private static readonly string[] DefaultTypes={"http","https",".html",".htm"};

    internal static LinkDefaults ResolveDefaults(string webId, string fileId, Func<string,string> query)
    {
        if (String.IsNullOrEmpty(webId) || String.IsNullOrEmpty(fileId)) return LinkDefaults.Unregistered;
        LinkDefaults state=LinkDefaults.None;
        for (int i=0;i<DefaultTypes.Length;i++)
        {
            string type=DefaultTypes[i], actual=query(type);
            string expected=HtmlFiles.Supports(type) ? fileId : webId;
            if (actual==null) state|=LinkDefaults.Unknown;
            else if (String.Equals(expected,actual,StringComparison.OrdinalIgnoreCase)) state|=(LinkDefaults)(1<<i);
        }
        return state;
    }

    internal static string MissingTypes(LinkDefaults state)
    {
        var missing=new List<string>();
        for (int i=0;i<DefaultTypes.Length;i++)
            if ((state & (LinkDefaults)(1<<i))==0)
                missing.Add(HtmlFiles.Supports(DefaultTypes[i]) ? DefaultTypes[i] : DefaultTypes[i].ToUpperInvariant());
        return String.Join(", ",missing);
    }

    internal static bool NeedsDefaults(LinkDefaults state)
    {
        return (state & (LinkDefaults.Unregistered|LinkDefaults.Unknown))==0 && state!=LinkDefaults.All;
    }

    internal static LinkDefaults EffectiveDefaults()
    {
        try
        {
            if (DefaultSettings()=="ms-settings:defaultapps") return LinkDefaults.Unregistered;
            string id=CurrentAppId();
            return ResolveDefaults(id ?? Installation.Prog,id ?? Installation.HtmlProg,type=>Association(type,id!=null));
        }
        catch (Exception) { return LinkDefaults.Unknown; }
    }

    internal Func<LinkDefaults> CheckDefaults=EffectiveDefaults;
    private static void LaunchDefaultPage()
    {
        using (Process p=Process.Start(new ProcessStartInfo(DefaultSettings()) { UseShellExecute=true })) { }
    }
    internal Action LaunchDefaults=LaunchDefaultPage;

    // Run after desktop registration without opening the picker, connecting
    // MCP clients or waiting for the user to close Windows Settings.
    internal static int ConfigureDefaults(LinkDefaults state, Action open)
    {
        if (state==LinkDefaults.All) return 0;
        if (!NeedsDefaults(state)) return 1;
        open();
        return 0;
    }

    private void OpenDefaults(Window owner)
    {
        try { LaunchDefaults(); }
        catch (Exception)
        {
            MessageBox.Show(owner,T("Откройте «Параметры» → «Приложения» → «Приложения по умолчанию».",
                "Open Settings → Apps → Default apps."),AppTitle);
        }
    }

    // This lives on General only. Refresh just the card, retaining the current
    // tab, focus and unsaved draft while the user is in Windows Settings.
    private Action DefaultCard(Window window, StackPanel list)
    {
        var panel=new DockPanel();
        var card=Card(panel);
        card.Name="DefaultCard";
        list.Children.Add(card);
        var caption=FieldLabel("");
        caption.Name="DefaultStatus";
        caption.Margin=new Thickness(0,0,8,0);
        caption.TextWrapping=TextWrapping.Wrap;
        caption.VerticalAlignment=VerticalAlignment.Center;
        var open=SmallButton("WindowsSettings",T("Открыть настройки Windows","Open Windows Settings"),
            delegate { OpenDefaults(window); });
        DockPanel.SetDock(open,Dock.Right);
        panel.Children.Add(open);
        panel.Children.Add(caption);
        Action refresh=delegate {
            var state=CheckDefaults();
            bool hidden=state==LinkDefaults.Unregistered;
            card.Visibility=hidden ? Visibility.Collapsed : Visibility.Visible;
            if (hidden) { caption.Text=""; return; }
            if (!NeedsDefaults(state))
            {
                caption.Text=state==LinkDefaults.All ? "HTTP, HTTPS, .html, .htm" : T("Выбор браузера для ссылок","Choose where links open");
                HoverHint(open,T("Открыть настройки Windows","Open Windows Settings"));
                return;
            }
            string hint=T("На странице LinkPicker нажмите «По умолчанию».","Select Set default on the LinkPicker page.");
            HoverHint(open,Installation.Portable ? hint.Replace("LinkPicker",Installation.PortableName) : hint);
            caption.Text=T("Не назначено","Not set") + "  ·  " + MissingTypes(state);
        };
        EventHandler update=delegate { refresh(); };
        refresh();
        card.Loaded+=delegate { window.Activated+=update; refresh(); };
        card.Unloaded+=delegate { window.Activated-=update; };
        return refresh;
    }

    internal void OnFirstDisplay(Window window, bool fromStart, IDictionary<string,object> packageSettings)
    {
        // Package settings survive updates. Keep this independent from agent
        // onboarding so upgrading a web-only package offers HTML once too.
        const string key="DefaultTypes.HttpHttpsHtmlHtm";
        if (!fromStart || packageSettings==null || packageSettings.ContainsKey(key)) return;
        var state=CheckDefaults();
        if (state!=LinkDefaults.All && !NeedsDefaults(state)) return;
        packageSettings[key]=true;
        if (state!=LinkDefaults.All) OpenDefaults(window);
    }

    private void OfferLaunchDefaults(Window window)
    {
        try
        {
            if (Packaged) OnFirstDisplay(window,true,Windows.Storage.ApplicationData.Current.LocalSettings.Values);
            else if (Installation.UpdatePortableRegistration() && NeedsDefaults(CheckDefaults())) OpenDefaults(window);
        }
        catch (Exception) { } // General still exposes the Windows page.
    }
}
