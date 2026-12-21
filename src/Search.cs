using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

internal sealed partial class LinkPicker
{
    private TextBox pickerSearch;
    private Button searchButton;
    private TextBlock searchHeading;
    private string SearchLabel { get { return T("Поиск браузера или профиля", "Search browsers or profiles"); } }

    private Grid SearchField(string id, out TextBox input)
    {
        var field = Input(id, SearchLabel, "");
        field.Background = tile;
        field.Padding = new Thickness(32,3,7,3);
        var glyph = Symbol(SearchIcon, muted, 17);
        glyph.HorizontalAlignment = HorizontalAlignment.Left;
        glyph.Margin = new Thickness(9,0,0,0);
        glyph.IsHitTestVisible = false;
        var hint = new TextBlock { Text = SearchLabel, FontSize = 13, Foreground = muted,
            Margin = new Thickness(33,0,6,0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false,
            TextTrimming = TextTrimming.CharacterEllipsis };
        var grid = new Grid();
        grid.Children.Add(field);
        grid.Children.Add(glyph);
        grid.Children.Add(hint);
        field.TextChanged += delegate { hint.Visibility = field.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; };
        input = field;
        return grid;
    }

    private void PickerHeading(StackPanel root)
    {
        var bar = new DockPanel();
        searchHeading = Heading(T("Где открыть ссылку?", "Open link in"));
        searchHeading.VerticalAlignment = VerticalAlignment.Center;
        searchButton = IconButton("FindProfile", SearchLabel, SearchIcon, delegate {
            if (SearchOpen) ClearSearch(); else BeginSearch();
        });
        searchButton.Margin = new Thickness(8,0,0,0);
        DockPanel.SetDock(searchButton,Dock.Right);
        bar.Children.Add(searchButton);
        var body = new Grid();
        body.Children.Add(searchHeading);
        var field = SearchField("PickerSearch", out pickerSearch);
        body.Children.Add(field);
        pickerSearch.TextChanged += delegate { if (destinations != null) FilterChoices(); };
        bar.Children.Add(body);
        root.Children.Add(bar);
        ClearSearch();
        // Let normal text input use the current keyboard layout, including Cyrillic.
        PreviewTextInput -= SearchTyped;
        PreviewTextInput += SearchTyped;
    }

    private void SearchTyped(object sender, TextCompositionEventArgs e)
    {
        if (pickerSearch.IsKeyboardFocused || fullUrl.IsKeyboardFocused || Keyboard.Modifiers.HasFlag(ModifierKeys.Control) ||
            Keyboard.Modifiers.HasFlag(ModifierKeys.Alt) || e.Text.Length == 0 || !Char.IsLetter(e.Text[0])) return;
        e.Handled = true;
        if (!SearchOpen) BeginSearch(); else pickerSearch.Focus();
        pickerSearch.SelectedText = e.Text;
        pickerSearch.CaretIndex = pickerSearch.Text.Length;
    }

    private bool SearchOpen { get { return pickerSearch != null && ((Grid)pickerSearch.Parent).Visibility == Visibility.Visible; } }

    private void BeginSearch()
    {
        searchHeading.Visibility = Visibility.Collapsed;
        ((Grid)pickerSearch.Parent).Visibility = Visibility.Visible;
        searchButton.Content = Symbol(Cross, text, 19);
        searchButton.ToolTip = T("Закрыть поиск", "Close search") + "   ·   Esc";
        AutomationProperties.SetName(searchButton, T("Закрыть поиск", "Close search"));
        AutomationProperties.SetAcceleratorKey(searchButton, "Esc");
        pickerSearch.Focus();
        pickerSearch.SelectAll();
    }

    private void ClearSearch()
    {
        if (pickerSearch.IsKeyboardFocused) searchButton.Focus();
        pickerSearch.Clear();
        ((Grid)pickerSearch.Parent).Visibility = Visibility.Collapsed;
        searchHeading.Visibility = Visibility.Visible;
        searchButton.Content = Symbol(SearchIcon, text, 19);
        searchButton.ToolTip = SearchLabel + "   ·   Ctrl+F";
        AutomationProperties.SetName(searchButton, SearchLabel);
        AutomationProperties.SetAcceleratorKey(searchButton, "Ctrl+F");
    }
}
