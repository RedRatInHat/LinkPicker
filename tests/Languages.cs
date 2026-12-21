using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

internal static partial class Checks
{
    static void PressLocale(Window w, string code)
    {
        var select = Find<Button>(w,"Language");
        Click(w,"Language");
        var popup = (Popup)select.Tag;
        var item = (Button)LogicalTreeHelper.FindLogicalNode(popup.Child,"Locale_"+code.Replace('-','_'));
        item.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(!popup.IsOpen && Strings.Current.Code == code,"language click " + code);
    }

    static void LanguageChecks(string temp, string output)
    {
        var old = CultureInfo.CurrentUICulture;
        var dummy = new List<Browser>{new Browser{Name="Demo",FileName=Path.Combine(temp,"demo.exe")}};
        var uri = new Uri("https://example.org/work?a=b#c");
        var keys = Strings.Catalog(Strings.Localize("de")).Keys;
        try
        {
            foreach (var language in Strings.Languages)
            {
                Strings.Use(language.Code);
                Check(Strings.Current == language,"language " + language.Code);
                if (language.Code != "en" && language.Code != "ru")
                {
                    var entries = Strings.Catalog(language);
                    Check(keys.Count == entries.Count && keys.All(k=>entries.ContainsKey(k) && !String.IsNullOrWhiteSpace(entries[k])), "complete locale " + language.Code);
                }
                var w = new LinkPicker(uri.AbsoluteUri,uri,dummy,true);
                Capture(w,Path.Combine(temp,"localized.png"));
                var lang = Find<Button>(w,"Language");
                var settings = Find<Button>(w,"Settings");
                var layout = (Panel)lang.Parent;
                Check(lang.TranslatePoint(new Point(),layout).X < settings.TranslatePoint(new Point(),layout).X &&
                    AutomationProperties.GetName(lang).Contains(language.Name), "language before gear");
                var d = w.SettingsWindow(new Preferences(),dummy);
                CheckHint(d,"ProfileName");
                Click(d,"GeneralTab");
                CheckHint(d,"NearCursor");
                CheckHint(d,"Import");
                CheckHint(d,"Export");
                Check(VisibleContent(d).OfType<TextBlock>().All(x=>!x.Text.Contains(Environment.NewLine)) &&
                    Find<TextBlock>(d,"TransferStatus").Visibility==Visibility.Collapsed,
                    "no persistent help or blank transfer status "+language.Code);
                RenderDialog(d,Path.Combine(language.Code=="ru"||language.Code=="zh-hant" ? output : temp,"settings-"+language.Code+".png"));
                Check(Find<Button>(d,"Language").ActualWidth>0 && Find<Button>(d,"Save").ActualHeight>0,"settings language button");
                Click(d,"RulesTab");
                CheckHint(d,"NewRule");
                CheckHint(d,"TestRule");
                d.Close();
                var grid = w.LanguageGrid(delegate(string code){});
                grid.Measure(new Size(400,460));
                grid.Arrange(new Rect(new Point(),grid.DesiredSize));
                grid.UpdateLayout();
                Check(((UniformGrid)grid.Child).Columns==3 && ((UniformGrid)grid.Child).Children.Count==13, "RRH 3 column grid");
                if(language.Code=="ru")
                {
                    var shot = new RenderTargetBitmap(305,(int)Math.Ceiling(grid.ActualHeight),96,96,PixelFormats.Pbgra32);
                    shot.Render(grid);
                    var png = new PngBitmapEncoder();
                    png.Frames.Add(BitmapFrame.Create(shot));
                    using(var file = File.Create(Path.Combine(output,"flags.png"))) png.Save(file);
                }
                var confirm=w.ConfirmRemoval(w);
                Click(confirm,"Cancel");
                w.Close();
            }
            foreach(var pair in new[]{"zh-HK:zh-hant","zh-SG:zh-hans","es-ES:es-mx","pt-PT:pt-br","en-GB:en","nl-NL:en"})
            {
                Thread.CurrentThread.CurrentUICulture = new CultureInfo(pair.Split(':')[0]);
                Check(Strings.Current.Code == pair.Split(':')[1],"region fallback "+pair);
            }
            Strings.Use("ru");
            string path=Path.Combine(temp,"language.json");
            var picker=new LinkPicker(uri.AbsoluteUri,uri,dummy,true,path);
            ((MenuItem)picker.ScopeMenu().Items[1]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            picker.Shortcut(System.Windows.Input.Key.F,System.Windows.Input.ModifierKeys.Control);
            Find<TextBox>(picker,"PickerSearch").Text="Demo";
            PressLocale(picker,"es-mx");
            Check(Preferences.Load(path).Language=="es-mx" && Find<TextBox>(picker,"PickerSearch").Text=="Demo" &&
                Find<TextBox>(picker,"FullUrl").Text==uri.AbsoluteUri && (bool)Find<Button>(picker,"Scope").Tag,"main language keeps URL, scope, search");
            var draft=Preferences.Load(path).Draft();
            var editor=picker.SettingsWindow(draft,dummy);
            Click(editor,"GeneralTab");
            Find<CheckBox>(editor,"NearCursor").IsChecked=true;
            PressLocale(editor,"ko");
            Check(Find<CheckBox>(editor,"NearCursor").IsChecked==true,"language keeps unsaved changes and tab");
            Click(editor,"Cancel");
            Check(Strings.Current.Code=="es-mx" && !Preferences.Load(path).NearCursor,"cancel restores language");
            editor=picker.SettingsWindow(Preferences.Load(path).Draft(),dummy);
            PressLocale(editor,"zh-hant");
            Click(editor,"Save");
            Check(Preferences.Load(path).Language=="zh-hant" && AutomationProperties.GetName(Find<Button>(picker,"Language")).Contains("繁體中文"),"language applies after Save");
            picker.Close();
            Strings.Use("de");
            var restarted=new LinkPicker(null,null,dummy,false,path);
            Check(Strings.Current.Code=="zh-hant","language survives restart");
            bool first;
            var standalone=restarted.StandaloneSettings(false,out first);
            PressLocale(standalone,"en");
            Click(standalone,"Cancel");
            Check(Strings.Current.Code=="zh-hant","standalone language preview cancels normally");
            restarted.Close();
        }
        finally { Thread.CurrentThread.CurrentUICulture=old; }

        string sub=@"Software\LinkPicker.Tests."+Guid.NewGuid().ToString("N");
        string exe=Path.Combine(temp,"LinkPicker.Portable.exe");
        try
        {
            using (var key=Registry.CurrentUser.CreateSubKey(sub))
            {
                Check(!Installation.UpgradePortable(key,exe),"unregistered portable remains opt-in");
                Installation.RegisterPortable(key,exe,true);
                Check(Installation.RegisteredHere(key,exe),"sandboxed portable registration");
                key.DeleteSubKeyTree(Installation.PortableCap+@"\FileAssociations");
                key.DeleteSubKeyTree(@"Software\Classes\"+Installation.PortableHtml);
                Check(!Installation.UpgradePortable(key,exe+"-other") && Installation.UpgradePortable(key,exe) &&
                      !Installation.UpgradePortable(key,exe),"migrate only the matching web-only portable installation once");
                using (var files=key.OpenSubKey(Installation.PortableCap+@"\FileAssociations"))
                using (var handler=key.OpenSubKey(@"Software\Classes\"+Installation.PortableHtml))
                using (var command=handler.OpenSubKey(@"shell\open\command"))
                    Check((string)files.GetValue(".html")==Installation.PortableHtml &&
                          (string)files.GetValue(".htm")==Installation.PortableHtml && handler.GetValue("URL Protocol")==null &&
                          (string)command.GetValue("")=="\""+exe+"\" \"%1\"","dedicated file handler with quoted path");
                using (var with=key.OpenSubKey(@"Software\Classes\.html\OpenWithProgids",true))
                {
                    Check(with.GetValue(Installation.PortableHtml)!=null,"portable Open With");
                    with.SetValue("Other","keep");
                }
                bool refused=false;
                try { Installation.RegisterPortable(key,exe+"-other",false); } catch(InvalidOperationException) {refused=true;}
                Check(refused && Installation.RegisteredHere(key,exe),"other installation is safe");
                Installation.RegisterPortable(key,exe,false);
                Check(!Installation.RegisteredHere(key,exe) && key.OpenSubKey(Installation.PortableCap)==null,"sandboxed unregistration");
                using (var with=key.OpenSubKey(@"Software\Classes\.html\OpenWithProgids"))
                    Check(with.GetValue(Installation.PortableHtml)==null && (string)with.GetValue("Other")=="keep" &&
                          key.OpenSubKey(@"Software\Classes\"+Installation.PortableHtml)==null,"remove only owned HTML association");
            }
        }
        finally {Registry.CurrentUser.DeleteSubKeyTree(sub,false);}
    }
}
