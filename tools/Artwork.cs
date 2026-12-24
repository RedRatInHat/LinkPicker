using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// All screenshots come from real LinkPicker views. The example names, routes and
// local MCP clients are fixtures. No personal profile or client config is shown.
internal static class Artwork
{
    static readonly string[] Files = { "01-picker", "02-profiles", "03-rules", "04-mcp", "05-privacy", "06-setup" };
    static readonly SolidColorBrush White = Ink("#F1ECE1"), Gray = Ink("#BBC4CF"), Red = Ink(Palette.Red);
    static SolidColorBrush Ink(string hex) { return (SolidColorBrush)new BrushConverter().ConvertFromString(hex); }

    static List<Browser> DemoBrowsers()
    {
        var demo = new List<Browser>();
        var installed = Browsers.Find("https");
        foreach (string name in new[] { "chrome.exe", "browser.exe", "msedge.exe" })
        {
            var app = installed.Find(b => String.Equals(Path.GetFileName(b.FileName),name,StringComparison.OrdinalIgnoreCase) &&
                (name != "browser.exe" || b.FileName.IndexOf("Yandex",StringComparison.OrdinalIgnoreCase) >= 0));
            if (app == null) throw new Exception("Install Chrome, Yandex Browser and Edge for the sample icons.");
            app.Profiles.Clear();
            app.Name = name == "chrome.exe" ? "Google Chrome" : name == "msedge.exe" ? "Microsoft Edge" :
                Strings.T("Яндекс Браузер", "Yandex Browser");
            if (name == "chrome.exe")
            {
                app.Profiles.Add(new BrowserProfile { Id = "Default", Name = Strings.T("Личный", "Personal") });
                app.Profiles.Add(new BrowserProfile { Id = "Profile 1", Name = Strings.T("Работа", "Work") });
            }
            demo.Add(app);
        }
        return demo;
    }

    static Preferences DemoRules(List<Browser> demo)
    {
        var draft = new Preferences();
        var choices = draft.Choices(demo);
        var site = Route.Parse("github.com",false);
        site.Target = choices[0].Entry.Id;
        var work = Route.Parse("github.com/RedRatInHat",false);
        work.Target = choices[1].Entry.Id;
        var sensitive = Route.Parse("github.com/settings/profile",true);
        sensitive.Ask = true;
        var chat = Route.Parse("redratinhat.com",false);
        chat.Source = "telegram";
        chat.Target = choices.Last().Entry.Id;
        draft.Routes.AddRange(new[] {site, work, sensitive, chat});
        return draft;
    }

    static AgentLinks DemoClients(string folder)
    {
        string[] titles = { "Codex", "VS Code", "Claude Code", "Cursor", "OpenCode" };
        string[] groups = { "mcp_servers", "servers", "mcpServers", "mcpServers", "mcp" };
        var clients = new List<AgentClient>();
        for (int i=0; i<titles.Length; ++i)
            clients.Add(new AgentClient { Id="demo"+i, Title=titles[i], Group=groups[i], Installed=true,
                FilePath=Path.Combine(folder,"fixture-"+i) });
        var links = new AgentLinks(folder,Installation.Exe,clients);
        foreach (int n in new[] { 0,1,3 })
            if (!links.Toggle(clients[n],true)) throw new InvalidOperationException("Invalid sample agent configuration.");
        return links;
    }

    static BitmapSource Content(int index, List<Browser> demo, AgentLinks links)
    {
        string url = index == 4 ? "https://github.com/RedRatInHat/LinkPicker" : "https://redratinhat.com/products/";
        var draft = DemoRules(demo);
        var picker = new LinkPicker(url,new Uri(url),demo,true,null,"slack",draft) { Connections=links };
        picker.CheckDefaults = () => LinkDefaults.All;
        Window view = picker;
        switch (index)
        {
            case 1: view=picker.SettingsWindow(draft,demo,0); break;
            case 2: view=picker.SettingsWindow(draft,demo,1); break;
            case 3: view=picker.SettingsWindow(draft,demo,3); break;
            case 4: view=picker.RuleTester(picker,draft,draft.Choices(demo)); break;
            case 5: view=picker.SettingsWindow(draft,demo,2); view.Height=440; break;
        }
        var root=(FrameworkElement)view.Content;
        var bounds = view==picker ? new Size(Double.PositiveInfinity,Double.PositiveInfinity) : new Size(view.Width,view.Height);
        root.Measure(bounds);
        root.Arrange(new Rect(new Point(),view==picker ? root.DesiredSize : bounds));
        root.UpdateLayout();
        if (index==3 && LogicalTreeHelper.FindLogicalNode(root,"Connect_demo4")==null)
            throw new Exception("Agent preview did not render.");
        if (index==4 && !((TextBlock)LogicalTreeHelper.FindLogicalNode(root,"TestResult")).Text.Contains("Google Chrome"))
            throw new Exception("Sample link did not resolve to Chrome.");
        var visual=new DrawingVisual();
        double w=root.ActualWidth+root.Margin.Left+root.Margin.Right, h=root.ActualHeight+root.Margin.Top+root.Margin.Bottom;
        using (var dc=visual.RenderOpen())
        {
            dc.DrawRectangle(view.Background, null, new Rect(0,0,w,h));
            dc.DrawRectangle(new VisualBrush(root),null,new Rect(root.Margin.Left,root.Margin.Top,root.ActualWidth,root.ActualHeight));
        }
        var bitmap = new RenderTargetBitmap((int)(w*2),(int)(h*2),192,192,PixelFormats.Pbgra32);
        bitmap.Render(visual);
        if (view!=picker) view.Close();
        picker.Close();
        return bitmap;
    }

    static void Write(BitmapSource image,string path)
    {
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(image));
        using (var stream=File.Create(path)) png.Save(stream);
    }

    static FormattedText Type(string value,double size,Brush brush,bool bold=false,bool mono=false)
    {
        var face = new Typeface(new FontFamily(mono ? "Consolas" : "Segoe UI"),FontStyles.Normal,
            bold ? FontWeights.Bold : FontWeights.Normal,FontStretches.Normal);
        return new FormattedText(value,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,face,size,brush,1.0);
    }

    // Fit both lines together so a long translation cannot change the hierarchy.
    static void Pair(DrawingContext dc,string a,string b,double size,double maxWidth,double y,Brush brush,bool bold)
    {
        double width=Math.Max(Type(a,size,brush,bold).Width,Type(b,size,brush,bold).Width);
        size = Math.Floor(size*Math.Min(1.0,maxWidth/width));
        if (size < (bold ? 68 : 32)) throw new Exception("Shorten gallery text: "+a+" / "+b);
        double spacing=size*(bold ? 1.12 : 1.36);
        foreach (string line in new[] { a, b })
        {
            var t = Type(line,size,brush,bold);
            if (t.Width>maxWidth+1) throw new Exception("Gallery overflow: "+line);
            dc.DrawText(t,new Point(100,y-t.Height/2));
            y+=spacing;
        }
    }

    static void Compose(string path,int index,BitmapSource app,string[] copy)
    {
        if (copy.Length!=4 || copy.Any(String.IsNullOrWhiteSpace)) throw new Exception("Incomplete copy: "+path);
        var canvas=new DrawingVisual();
        using (var dc=canvas.RenderOpen())
        {
            double width=Math.Min(index==0 ? 766 : 948, 854.0*app.PixelWidth/app.PixelHeight);
            double height=width*app.PixelHeight/app.PixelWidth;
            double left=Math.Round(1824-width), top=Math.Round(550-height/2);
            var box=new Rect(left,top,width,height);
            var bg = new RadialGradientBrush(Ink("#400911").Color,Ink("#07080B").Color) {
                GradientOrigin=new Point(0.04,0.06), Center=new Point(0.04,0.06), RadiusX=0.64, RadiusY=1.08 };
            dc.DrawRectangle(bg,null,new Rect(0,0,1920,1080));
            dc.DrawRectangle(Red,null,new Rect(103,104,58,6));
            dc.DrawText(Type("LINKPICKER   /   WINDOWS",29,White,true,true),new Point(186,89));
            Pair(dc,copy[0],copy[1],index==0 ? 110 : 98,left-160,396,White,true);
            Pair(dc,copy[2],copy[3],40,left-165,672,Gray,false);
            for (int i=0;i<Files.Length;++i)
                dc.DrawRoundedRectangle(i==index ? Red : Ink("#474249"),null,new Rect(104+i*69,968,57,6),3,3);
            dc.DrawText(Type((index+1).ToString("00")+" / 06",26,Gray,false,true),new Point(550,954));
            for (int i=24;i>0;i--)
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(7,0,0,0)),null,
                    new Rect(left-i,top-i+16,width+2*i,height+2*i),18+i,18+i);
            dc.PushClip(new RectangleGeometry(box,18,18));
            dc.DrawImage(app,box);
            dc.Pop();
            dc.DrawRoundedRectangle(null,new Pen(Ink("#45474B"),2),box,18,18);
        }
        var full=new RenderTargetBitmap(1920,1080,96,96,PixelFormats.Pbgra32);
        full.Render(canvas);
        Write(full,path);
    }

    [STAThread] public static void Main(string[] args)
    {
        if (SystemParameters.HighContrast) throw new Exception("Store previews require the regular dark palette.");
        var copy=new JavaScriptSerializer().Deserialize<Dictionary<string,string[][]>>(File.ReadAllText(args[1]));
        var temp=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"LinkPickerArtwork-"+Guid.NewGuid().ToString("N")));
        try
        {
            var links=DemoClients(temp.FullName);
            foreach (var language in Strings.Languages)
            {
                string culture=language.Culture;
                var folder=Path.Combine(args[0],culture);
                Directory.CreateDirectory(folder);
                Strings.Use(language.Code);
                var demo=DemoBrowsers();
                if (copy[culture].Length!=Files.Length) throw new Exception("Incomplete gallery: "+culture);
                for (int i=0;i<Files.Length;i++)
                {
                    var view=Content(i,demo,links);
                    Compose(Path.Combine(folder,Files[i]+".png"),i,view,copy[culture][i]);
                    if (i==0 || i==5) Write(view,Path.Combine(folder,i==0 ? "picker.png" : "setup.png"));
                }
                Console.WriteLine("Rendered "+culture+" (6 views)");
            }
        }
        finally { temp.Delete(true); }
    }
}
