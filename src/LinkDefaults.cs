using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;

// The shell resolves the effective association, including a packaged handler.
// Registering a candidate and selecting it as the default are separate actions.
[Flags]
internal enum LinkDefaults { None = 0, Http = 1, Https = 2, Both = Http | Https, Unknown = 4, Unregistered = 8 }

internal sealed partial class LinkPicker
{
    [DllImport("shlwapi.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
    private static extern int AssocQueryStringW(uint flags, uint field, string scheme, string extra,
        StringBuilder output, ref uint length);

    private static string Association(string scheme, bool packaged)
    {
        const uint IsProtocol=0x1000, ProgId=20, AppId=21;
        var buffer=new StringBuilder(2048);
        uint length=(uint)buffer.Capacity;
        int hr=AssocQueryStringW(IsProtocol,packaged ? AppId : ProgId,scheme,null,buffer,ref length);
        if (hr==0 && buffer.Length>0) return buffer.ToString();
        // A traditional handler may have no AUMID. A valid ProgID still means
        // there is a known handler and it isn't our packaged application.
        if (packaged && Association(scheme,false)!=null) return "";
        return null;
    }

    internal static LinkDefaults ResolveDefaults(string expected, string http, string https)
    {
        if (String.IsNullOrEmpty(expected)) return LinkDefaults.Unregistered;
        if (http==null || https==null) return LinkDefaults.Unknown;
        return (String.Equals(expected,http,StringComparison.OrdinalIgnoreCase) ? LinkDefaults.Http : LinkDefaults.None)
            | (String.Equals(expected,https,StringComparison.OrdinalIgnoreCase) ? LinkDefaults.Https : LinkDefaults.None);
    }

    internal static LinkDefaults EffectiveDefaults()
    {
        try
        {
            if (DefaultSettings()=="ms-settings:defaultapps") return LinkDefaults.Unregistered;
            string id=CurrentAppId();
            return ResolveDefaults(id ?? Installation.Prog,Association("http",id!=null),Association("https",id!=null));
        }
        catch (Exception) { return LinkDefaults.Unknown; }
    }

    internal Func<LinkDefaults> CheckDefaults=EffectiveDefaults;
    internal Action LaunchDefaults=delegate {
        using (Process p=Process.Start(new ProcessStartInfo(DefaultSettings()) { UseShellExecute=true })) { }
    };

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
            bool hidden=state==LinkDefaults.Both || state==LinkDefaults.Unregistered;
            card.Visibility=hidden ? Visibility.Collapsed : Visibility.Visible;
            if (hidden) { caption.Text=""; return; }
            string hint=state==LinkDefaults.Unknown ? T("Выбор браузера для ссылок","Choose where links open") :
                state==LinkDefaults.Http ? T("Выберите LinkPicker для HTTPS.","Choose LinkPicker for HTTPS.") :
                state==LinkDefaults.Https ? T("Выберите LinkPicker для HTTP.","Choose LinkPicker for HTTP.") :
                T("Выберите LinkPicker для HTTP и HTTPS.","Choose LinkPicker for HTTP and HTTPS.");
            HoverHint(open,Installation.Portable ? hint.Replace("LinkPicker",Installation.PortableName) : hint);
            caption.Text=state==LinkDefaults.Unknown ? T("Выбор браузера для ссылок","Choose where links open") :
                T("Не назначено","Not set") + "  ·  " +
                (state==LinkDefaults.Http ? "HTTPS" : state==LinkDefaults.Https ? "HTTP" : "HTTP, HTTPS");
        };
        EventHandler update=delegate { refresh(); };
        refresh();
        card.Loaded+=delegate { window.Activated+=update; refresh(); };
        card.Unloaded+=delegate { window.Activated-=update; };
        return refresh;
    }

    internal void OnFirstDisplay(Window window, bool first)
    {
        // Do not prompt when a URL, --setup or an agent started us. Re-check
        // immediately before opening the system page in case the user switched.
        if (!first || Installation.Portable) return;
        var state=CheckDefaults();
        if (state==LinkDefaults.None || state==LinkDefaults.Http || state==LinkDefaults.Https) OpenDefaults(window);
    }
}
