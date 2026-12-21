using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Render the actual WPF view. Use synthetic labels and a fixed public URL
// even on a developer machine with signed-in personal profiles.
internal static class Artwork
{
    static string destination, brand;
    static readonly Brush white = Ink("#F1ECE1"), gray = Ink("#B8C2CC"), red = Ink(Palette.Red);

    static SolidColorBrush Ink(string hex) { return (SolidColorBrush)new BrushConverter().ConvertFromString(hex); }

    static BitmapSource Png(string file)
    {
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.UriSource = new Uri(Path.GetFullPath(file));
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }

    static BitmapSource Content(bool setup, bool dark)
    {
        var demo = new List<Browser>();
        if (!setup)
        {
            var installed = Browsers.Find("https");
            foreach (var name in new[] {"chrome.exe","browser.exe","msedge.exe"})
            {
                var app = installed.Find(b=>String.Equals(Path.GetFileName(b.FileName),name,StringComparison.OrdinalIgnoreCase) &&
                    (name != "browser.exe" || b.FileName.IndexOf("Yandex", StringComparison.OrdinalIgnoreCase) >= 0));
                if (app == null) throw new Exception("Install Chrome, Yandex Browser and Edge to render sample icons.");
                app.Profiles.Clear();
                if (name == "chrome.exe")
                {
                    app.Profiles.Add(new BrowserProfile { Id = "Default", Name = Strings.T("Личный", "Personal") });
                    app.Profiles.Add(new BrowserProfile { Id = "Profile 1", Name = Strings.T("Работа", "Work") });
                }
                demo.Add(app);
            }
        }
        const string url = "https://redratinhat.com/products/";
        var picker = new LinkPicker(setup ? null : url, setup ? null : new Uri(url), demo, dark);
        picker.CheckDefaults=()=>LinkDefaults.None;
        bool first;
        Window view=setup ? picker.StandaloneSettings(false,out first) : picker;
        var root = (FrameworkElement)view.Content;
        var bounds=setup ? new Size(view.Width,view.Height) : new Size(Double.PositiveInfinity,Double.PositiveInfinity);
        root.Measure(bounds);
        root.Arrange(new Rect(new Point(),setup ? bounds : root.DesiredSize));
        root.UpdateLayout();
        var visual = new DrawingVisual();
        double w = root.ActualWidth + root.Margin.Left + root.Margin.Right, h = root.ActualHeight + root.Margin.Top + root.Margin.Bottom;
        using (var dc=visual.RenderOpen())
        {
            dc.DrawRectangle(view.Background, null, new Rect(0,0,w,h));
            dc.DrawRectangle(new VisualBrush(root), null, new Rect(root.Margin.Left,root.Margin.Top,root.ActualWidth,root.ActualHeight));
        }
        var bitmap = new RenderTargetBitmap((int)(w*2), (int)(h*2), 192,192, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        if (setup) view.Close();
        picker.Close();
        return bitmap;
    }

    static void Write(BitmapSource image, string path)
    {
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(image));
        using (var stream = File.Create(path)) png.Save(stream);
    }

    static void Label(DrawingContext dc, string label, double x, double y, double size, Brush color, bool bold, bool mono)
    {
        var font = new Typeface(new FontFamily(mono ? "Consolas" : "Segoe UI"),FontStyles.Normal,
            bold ? FontWeights.Bold : FontWeights.Normal,FontStretches.Normal);
        var text = new FormattedText(label, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            font,size,color,1.0);
        double limit = (x < 1000 ? 1050 : 1870) - x;
        if (text.Width > limit)
        {
            double fitted = Math.Floor(size * limit / text.Width);
            if (fitted < size * .72) throw new Exception("Text overflow: "+label);
            text.SetFontSize(fitted);
        }
        dc.DrawText(text, new Point(x,y));
    }

    static void Compose(string path, bool setup, bool dark)
    {
        var app = Content(setup,dark);
        var canvas = new DrawingVisual();
        using (var dc = canvas.RenderOpen())
        {
            dc.DrawRectangle(Ink("#050608"),null,new Rect(0,0,1920,1080));
            var brandRed = ((SolidColorBrush)red).Color;
            var bg = new RadialGradientBrush(Color.FromArgb(53,brandRed.R,brandRed.G,brandRed.B), Ink("#050608").Color) {
                GradientOrigin = new Point(0.06,0.12), Center = new Point(0.06,0.12), RadiusX=0.56,RadiusY=0.95 };
            dc.DrawRectangle(bg,null,new Rect(0,0,1920,1080));
            var separator = new Pen(Ink("#3A3035"), 2);
            var logo = Png(brand);
            dc.DrawImage(logo,new Rect(96,65,123,95));
            dc.DrawLine(separator,new Point(252,88), new Point(252,140));
            Label(dc,"RED RAT IN HAT",284,94,29,white,true,true);
            Label(dc,setup?"02   /   02":"01   /   02",1614,94,27,gray,false,true);
            double off = setup ? 8 : 0;
            Label(dc,"LINKPICKER   /   WINDOWS",110,300+off,30,red,true,true);
            string top, bottom, description, sub;
            if (setup)
            {
                top = Strings.T("Одна настройка", "Set it up once");
                bottom = Strings.T("в Windows", "in Windows");
                description = Strings.T("На странице LinkPicker нажмите «По умолчанию».", "Select Set default on the LinkPicker page.");
                sub = Strings.T("Затем настройте свои правила.", "Then set your own rules.");
            }
            else
            {
                top = Strings.T("Каждой ссылке", "Every link");
                bottom = Strings.T("Свой браузер", "Its own browser");
                description = Strings.T("Выберите профиль для одной ссылки", "Pick a profile for one link");
                sub = Strings.T("или закрепите его за разделом сайта.", "or save it for a section of a site.");
            }
            double headingSize = setup ? 94 : 110;
            Label(dc,top,104,354+off,headingSize,white,true,false);
            Label(dc,bottom,104,476+off,headingSize,white,true,false);
            Label(dc,description,110,670,39,gray,false,false);
            Label(dc,sub,110,724,39,gray,false,false);
            dc.DrawLine(new Pen(red,5),new Point(112,935),new Point(182,935));
            Label(dc,"redratinhat.com",204,913,30,white,false,true);
            double width = Math.Min(708, 820.0 * app.PixelWidth / app.PixelHeight), height = width * app.PixelHeight / app.PixelWidth;
            double left = Math.Round(1440 - width / 2), topY = Math.Round((1080-height)/2 + 38);
            var box = new Rect(left,topY,width,height);
            for (int i=24;i>0;i--)
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(7,0,0,0)),null,
                    new Rect(left-i,topY-i+16,width+2*i,height+2*i),18+i,18+i);
            dc.PushClip(new RectangleGeometry(box,18,18));
            dc.DrawImage(app,box);
            dc.Pop();
            dc.DrawRoundedRectangle(null,new Pen(Ink("#45474B"),2),box,18,18);
        }
        var full = new RenderTargetBitmap(1920,1080,96,96,PixelFormats.Pbgra32);
        full.Render(canvas);
        Write(full,path);
    }

    [STAThread] public static void Main(string[] args)
    {
        destination = args[0];
        brand = args[1];
        foreach (var language in Strings.Languages)
        {
            string culture = language.Culture;
            var folder = Path.Combine(destination,culture);
            Directory.CreateDirectory(folder);
            Thread.CurrentThread.CurrentUICulture = new CultureInfo(culture);
            Compose(Path.Combine(folder,"01-profiles.png"),false,true);
            Compose(Path.Combine(folder,"02-setup.png"),true,false);
            Write(Content(false,true), Path.Combine(folder,"picker.png"));
            Write(Content(true,false), Path.Combine(folder,"setup.png"));
        }
    }
}
