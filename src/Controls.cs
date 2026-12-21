using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

internal sealed partial class LinkPicker
{
    private static void HoverHint(FrameworkElement target, string message = null)
    {
        if (message != null)
        {
            target.ToolTip = message;
            AutomationProperties.SetHelpText(target, message);
        }
        ToolTipService.SetInitialShowDelay(target, 350);
        ToolTipService.SetShowDuration(target, 14000);
        ToolTipService.SetShowsToolTipOnKeyboardFocus(target, false);
    }

    private void SegmentState(Button button, bool selected)
    {
        button.Tag = selected;
        button.FontWeight = FontWeights.SemiBold;
        button.Foreground = selected ? text : muted;
        button.Background = selected ? active : tile;
        button.BorderBrush = selected ? accent : border;
        AutomationProperties.SetItemStatus(button, selected ? T("Выбрано", "Selected") : "");
    }

    private Style FieldStyle()
    {
        var shell = new FrameworkElementFactory(typeof(Border), "Shell");
        shell.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
        shell.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        shell.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        shell.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        var content = new FrameworkElementFactory(typeof(ScrollViewer), "PART_ContentHost");
        content.SetValue(UIElement.FocusableProperty, false);
        shell.AppendChild(content);
        var template = new ControlTemplate(typeof(TextBox)) { VisualTree = shell };
        var focus = new Trigger { Property = UIElement.IsKeyboardFocusWithinProperty, Value = true };
        focus.Setters.Add(new Setter(Border.BorderBrushProperty, accent, "Shell"));
        template.Triggers.Add(focus);
        var style = new Style(typeof(TextBox));
        style.Setters.Add(new Setter(Control.TemplateProperty, template));
        style.Setters.Add(new Setter(TextBoxBase.CaretBrushProperty, text));
        style.Setters.Add(new Setter(TextBoxBase.SelectionBrushProperty, accent));
        style.Setters.Add(new Setter(TextBoxBase.SelectionOpacityProperty, .42));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
        return style;
    }

    // A template can be instantiated in several windows. Each Track owns its own controls.
    public sealed class ScrollTrack : Track
    {
        public ScrollTrack()
        {
            var rail = new FrameworkElementFactory(typeof(Border));
            rail.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            var page = new ControlTemplate(typeof(RepeatButton)) { VisualTree = rail };
            DecreaseRepeatButton = new RepeatButton { Command = ScrollBar.PageUpCommand, Template = page, Focusable = false };
            IncreaseRepeatButton = new RepeatButton { Command = ScrollBar.PageDownCommand, Template = page, Focusable = false };
            Thumb = new Thumb { Focusable = false };
            Thumb.SetResourceReference(Control.TemplateProperty, "ScrollThumb");
        }
    }

    private Style ScrollStyle()
    {
        var template = new ControlTemplate(typeof(ScrollBar));
        var grid = new FrameworkElementFactory(typeof(Grid));
        grid.SetValue(Panel.BackgroundProperty, Brushes.Transparent);
        var track = new FrameworkElementFactory(typeof(ScrollTrack), "PART_Track");
        track.SetValue(Track.OrientationProperty, Orientation.Vertical);
        track.SetValue(Track.IsDirectionReversedProperty, true);
        var bar = new FrameworkElementFactory(typeof(Border), "Bar");
        bar.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
        bar.SetValue(Border.BackgroundProperty, muted);
        bar.SetValue(FrameworkElement.MarginProperty, new Thickness(3,1,1,1));
        var thumb = new ControlTemplate(typeof(Thumb)) { VisualTree = bar };
        var over = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        over.Setters.Add(new Setter(Border.BackgroundProperty, accent, "Bar"));
        thumb.Triggers.Add(over);
        template.Resources["ScrollThumb"] = thumb;
        grid.AppendChild(track);
        template.VisualTree = grid;
        var style = new Style(typeof(ScrollBar));
        var vertical = new Trigger { Property = ScrollBar.OrientationProperty, Value = Orientation.Vertical };
        vertical.Setters.Add(new Setter(Control.TemplateProperty, template));
        vertical.Setters.Add(new Setter(FrameworkElement.WidthProperty, 10.0));
        style.Triggers.Add(vertical);
        return style;
    }

    private void StyleSwitch(CheckBox box)
    {
        var row = new FrameworkElementFactory(typeof(DockPanel));
        row.SetValue(Panel.BackgroundProperty, Brushes.Transparent);
        var track = new FrameworkElementFactory(typeof(Border), "Switch");
        track.SetValue(FrameworkElement.WidthProperty, 38.0);
        track.SetValue(FrameworkElement.HeightProperty, 22.0);
        track.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        track.SetValue(DockPanel.DockProperty, Dock.Right);
        track.SetValue(Border.CornerRadiusProperty, new CornerRadius(11));
        track.SetValue(Border.BorderBrushProperty, muted);
        track.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        track.SetValue(Border.BackgroundProperty, Background);
        var knob = new FrameworkElementFactory(typeof(Border), "Knob");
        knob.SetValue(FrameworkElement.WidthProperty, 14.0);
        knob.SetValue(FrameworkElement.HeightProperty, 14.0);
        knob.SetValue(FrameworkElement.MarginProperty, new Thickness(3,0,3,0));
        knob.SetValue(Border.BackgroundProperty, muted);
        knob.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
        knob.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
        track.AppendChild(knob);
        row.AppendChild(track);
        if (box.Content != null)
        {
            var label = new FrameworkElementFactory(typeof(ContentPresenter));
            label.SetValue(FrameworkElement.MarginProperty, new Thickness(0,0,10,0));
            label.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            row.AppendChild(label);
        }
        var template = new ControlTemplate(typeof(CheckBox)) { VisualTree = row };
        var yes = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
        yes.Setters.Add(new Setter(Border.BackgroundProperty, primaryFill, "Switch"));
        yes.Setters.Add(new Setter(Border.BorderBrushProperty, primaryFill, "Switch"));
        yes.Setters.Add(new Setter(Border.BackgroundProperty, SystemParameters.HighContrast ? SystemColors.HighlightTextBrush : Brushes.White, "Knob"));
        yes.Setters.Add(new Setter(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right, "Knob"));
        template.Triggers.Add(yes);
        foreach (var prop in new[] { UIElement.IsKeyboardFocusedProperty, UIElement.IsMouseOverProperty })
        {
            var focus = new Trigger { Property = prop, Value = true };
            focus.Setters.Add(new Setter(Border.BorderBrushProperty, text, "Switch"));
            template.Triggers.Add(focus);
        }
        var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
        disabled.Setters.Add(new Setter(UIElement.OpacityProperty, .5));
        template.Triggers.Add(disabled);
        box.Cursor = Cursors.Hand;
        box.Template = template;
    }
}
