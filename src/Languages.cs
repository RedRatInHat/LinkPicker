using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.Serialization.Json;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal sealed class Locale
{
    internal readonly string Culture, Code, Name;
    internal Locale(string culture, string code, string name)
    { Culture = culture; Code = code; Name = name; }
}

internal static class Strings
{
    internal static readonly Locale[] Languages = {
        new Locale("en-US", "en", "English"),
        new Locale("ru-RU", "ru", "Русский"),
        new Locale("de-DE", "de", "Deutsch"),
        new Locale("es-MX", "es-mx", "Español (México)"),
        new Locale("fr-FR", "fr", "Français"),
        new Locale("it-IT", "it", "Italiano"),
        new Locale("ja-JP", "ja", "日本語"),
        new Locale("ko-KR", "ko", "한국어"),
        new Locale("pl-PL", "pl", "Polski"),
        new Locale("pt-BR", "pt-br", "Português (Brasil)"),
        new Locale("tr-TR", "tr", "Türkçe"),
        new Locale("zh-CN", "zh-hans", "简体中文"),
        new Locale("zh-TW", "zh-hant", "繁體中文"),
    };
    private static readonly Dictionary<string,Dictionary<string,string>> catalogs =
        new Dictionary<string,Dictionary<string,string>>();

    internal static Locale Localize(string code)
    {
        return Array.Find(Languages, l => l.Code == code || l.Culture == code);
    }

    internal static Locale Current
    {
        get
        {
            var culture = CultureInfo.CurrentUICulture;
            string language = culture.TwoLetterISOLanguageName;
            if (language == "zh")
            {
                string tag = culture.Name.ToLowerInvariant();
                return Localize(tag.Contains("hant") || tag == "zh-hk" || tag == "zh-mo" || tag == "zh-tw" || tag == "zh-cht" ?
                    "zh-hant" : "zh-hans");
            }
            return Array.Find(Languages, l => l.Code.StartsWith(language,StringComparison.OrdinalIgnoreCase)) ?? Languages[0];
        }
    }

    internal static void Use(string code)
    {
        Locale match = Localize(code);
        if (match != null) Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo(match.Culture);
    }

    internal static Dictionary<string,string> Catalog(Locale language)
    {
        Dictionary<string,string> map;
        if (!catalogs.TryGetValue(language.Code,out map))
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Locale." + language.Code + ".json"))
            {
                var options = new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true };
                map = (Dictionary<string,string>)new DataContractJsonSerializer(typeof(Dictionary<string,string>), options).ReadObject(stream);
            }
            catalogs.Add(language.Code,map);
        }
        return map;
    }

    internal static string T(string ru, string en)
    {
        var language = Current;
        if (language.Code == "ru") return ru;
        string value;
        return language.Code != "en" && Catalog(language).TryGetValue(en,out value) ? value : en;
    }
}

internal sealed partial class LinkPicker
{
    private static readonly Dictionary<string,BitmapSource> flags = new Dictionary<string,BitmapSource>();

    private static BitmapSource Flag(string code)
    {
        BitmapSource flag;
        if (!flags.TryGetValue(code,out flag))
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Flags." + code + ".png"))
                flag = new PngBitmapDecoder(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad).Frames[0];
            flag.Freeze();
            flags.Add(code,flag);
        }
        return flag;
    }

    private void SwitchLanguage(string code)
    {
        var draft = prefs.Draft();
        draft.Language = code;
        if (!SaveSettings(draft,this)) return;
        Strings.Use(code);
        RenderPicker(browsers);
    }

    private Button LanguageButton(Action<string> change)
    {
        var locale = Strings.Current;
        var label = T("Язык","Language") + "  ·  " + locale.Name;
        var popup = new Popup { Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true,
            VerticalOffset = 6, PopupAnimation = PopupAnimation.Fade };
        Button button = null;
        button = SmallButton("Language",label, delegate {
            if (popup.IsOpen) { popup.IsOpen = false; return; }
            var panel = LanguageGrid(delegate(string code) { popup.IsOpen = false; change(code); });
            panel.PreviewKeyDown += delegate(object sender,KeyEventArgs e) {
                if (e.Key == Key.Escape) { e.Handled = true; popup.IsOpen = false; }
            };
            popup.Child = panel;
            popup.HorizontalOffset = (button.ActualWidth - panel.Width)/2;
            popup.IsOpen = true;
            var activeLanguage = (Button)LogicalTreeHelper.FindLogicalNode(panel,"Locale_" + locale.Code.Replace('-','_'));
            activeLanguage.Focus();
        });
        popup.PlacementTarget = button;
        button.Unloaded += delegate { popup.IsOpen = false; };
        button.Width = 58;
        button.Height = 34;
        button.ToolTip = label;
        button.Margin = new Thickness(0,0,5,0);
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(new Border { Background = new ImageBrush(Flag(locale.Code)) { Stretch = Stretch.UniformToFill },
            Width = 27, Height = 19, CornerRadius = new CornerRadius(3), Margin = new Thickness(0,0,4,0) });
        row.Children.Add(Symbol(Down,muted,13));
        button.Content = row;
        button.Tag = popup;
        button.PreviewKeyDown += delegate(object sender,KeyEventArgs e) {
            if (e.Key == Key.Down) { e.Handled = true; button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
        };
        popup.Closed += delegate { if (button.IsVisible) button.Focus(); };
        return button;
    }

    internal Border LanguageGrid(Action<string> change)
    {
        var grid = new UniformGrid { Columns = 3, Name = "LanguageGrid" };
        KeyboardNavigation.SetTabNavigation(grid, KeyboardNavigationMode.Cycle);
        KeyboardNavigation.SetDirectionalNavigation(grid, KeyboardNavigationMode.Cycle);
        var panel = new Border { Background = tile, BorderBrush = border, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10), Padding = new Thickness(6), Width = 305, Child = grid };
        foreach (var language in Strings.Languages)
        {
            bool selected = language == Strings.Current;
            var name = language.Code.ToUpperInvariant();
            var cell = new Button { Name = "Locale_" + language.Code.Replace('-','_'), Margin = new Thickness(3),
                Height = 55, Cursor = Cursors.Hand, ToolTip = language.Name, Template = ButtonTemplate(7),
                Background = new ImageBrush(Flag(language.Code)) { Stretch = Stretch.UniformToFill },
                BorderThickness = new Thickness(2), FocusVisualStyle = null };
            AutomationProperties.SetName(cell,language.Name);
            HoverHint(cell);
            AutomationProperties.SetHelpText(cell, selected ? T("Выбрано","Selected") : name);
            var caption = new TextBlock { Text = name, Foreground = Brushes.White, FontWeight = FontWeights.Bold, FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center,
                Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 4, ShadowDepth = 1, Opacity = 1 } };
            var shade = new Border { CornerRadius = new CornerRadius(5), Child = caption };
            cell.Content = shade;
            Action paint = delegate {
                bool hot = cell.IsMouseOver || cell.IsKeyboardFocused;
                cell.BorderBrush = selected ? accent : hot ? text : Brushes.Transparent;
                shade.Background = new SolidColorBrush(Color.FromArgb((byte)(hot || selected ? 68 : 118),5,7,9));
            };
            cell.MouseEnter += delegate { paint(); };
            cell.MouseLeave += delegate { paint(); };
            cell.GotKeyboardFocus += delegate { paint(); };
            cell.LostKeyboardFocus += delegate { paint(); };
            cell.Click += delegate { change(language.Code); };
            grid.Children.Add(cell);
            paint();
        }
        return panel;
    }
}
