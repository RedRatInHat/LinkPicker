using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

internal sealed partial class LinkPicker
{
    // Reorder only matching slots, leaving other profiles where the user put them.
    internal static bool MoveProfile(List<Destination> options, List<Destination> matches, Destination item, int to)
    {
        int from = matches.IndexOf(item);
        if (from < 0 || from == to || to < 0 || to >= matches.Count) return false;
        var visible = new HashSet<Destination>(matches);
        int[] slots = Enumerable.Range(0,options.Count).Where(i => visible.Contains(options[i])).ToArray();
        int step = from < to ? 1 : -1;
        for (int i = from; i != to; i += step) options[slots[i]] = matches[i + step];
        options[slots[to]] = item;
        return true;
    }

    private Thumb DragHandle(StackPanel list, Destination item, Action<int> move)
    {
        var face = new FrameworkElementFactory(typeof(Border));
        face.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        var icon = new FrameworkElementFactory(typeof(ContentPresenter));
        icon.SetValue(ContentPresenter.ContentProperty, new TemplateBindingExtension(FrameworkElement.TagProperty));
        face.AppendChild(icon);
        string label = T("Перетащите для перемещения", "Drag to reorder") + "  ·  " + item.Title;
        var grip = new Thumb { Name = "DragProfile", Cursor = Cursors.SizeNS, Width = 25,
            Margin = new Thickness(-6,0,6,0), ToolTip = label, Tag = Symbol(DragIcon, muted, 21),
            Focusable = false, Template = new ControlTemplate(typeof(Thumb)) { VisualTree = face } };
        HoverHint(grip);
        AutomationProperties.SetName(grip, label);
        Border current = null;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        Action<Border> mark = delegate(Border target) {
            if (current == target) return;
            if (current != null) current.BorderBrush = border;
            current = target;
            if (current != null && current.Tag != item) current.BorderBrush = accent;
        };
        Action<Point> update = delegate(Point pos) {
            Border target = null;
            if (pos.X >= 0 && pos.X < list.ActualWidth)
                target = list.Children.OfType<Border>().FirstOrDefault(b =>
                    pos.Y <= b.TranslatePoint(new Point(0,b.ActualHeight + 3),list).Y) ??
                    list.Children.OfType<Border>().LastOrDefault();
            mark(target);
        };
        timer.Tick += delegate {
            var viewer = list.Parent as ScrollViewer;
            if (viewer == null || !grip.IsDragging) return;
            double y = Mouse.GetPosition(viewer).Y;
            if (y < 18) viewer.ScrollToVerticalOffset(viewer.VerticalOffset - 14);
            else if (y > viewer.ActualHeight - 18) viewer.ScrollToVerticalOffset(viewer.VerticalOffset + 14);
            update(Mouse.GetPosition(list));
        };
        Point start = new Point();
        grip.DragStarted += delegate(object sender, DragStartedEventArgs e) {
            start = new Point(e.HorizontalOffset, e.VerticalOffset);
            timer.Start();
        };
        grip.DragDelta += delegate(object sender, DragDeltaEventArgs e) {
            update(grip.TranslatePoint(new Point(start.X + e.HorizontalChange, start.Y + e.VerticalChange), list));
        };
        grip.DragCompleted += delegate(object sender, DragCompletedEventArgs e) {
            timer.Stop();
            int to = current == null ? -1 : list.Children.IndexOf(current);
            mark(null);
            if (!e.Canceled && to >= 0) move(to);
        };
        grip.Unloaded += delegate { timer.Stop(); };
        return grip;
    }
}
