using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

// Work entirely in screen pixels. WPF sizes are in DIPs and monitors can have
// different scale factors, negative origins and different taskbar positions.
internal static class PickerPlacement
{
    [StructLayout(LayoutKind.Sequential)] private struct Pixel { internal int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct Bounds { internal int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct Monitor
    {
        internal int Size;
        internal Bounds Screen, Work;
        internal uint Flags;
    }

    [DllImport("user32.dll")] private static extern bool GetCursorPos(out Pixel point);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(Pixel point, uint flags);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr handle, ref Monitor info);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out Bounds bounds);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int w, int h, uint flags);

    internal static int Offset(int cursor, int start, int end, int length, int gap)
    {
        int position = cursor + gap + length <= end ? cursor + gap : cursor - gap - length;
        return Math.Max(start, Math.Min(position, end - length));
    }

    internal static void Attach(Window window)
    {
        Pixel cursor;
        if (!GetCursorPos(out cursor)) return;
        var monitor = new Monitor { Size = Marshal.SizeOf(typeof(Monitor)) };
        if (!GetMonitorInfo(MonitorFromPoint(cursor, 2), ref monitor)) return;
        Bounds work = monitor.Work;
        window.Loaded += delegate {
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            Action place = delegate {
                Bounds bounds;
                if (!window.IsVisible || !GetWindowRect(hwnd, out bounds)) return;
                double scale = System.Windows.Media.VisualTreeHelper.GetDpi(window).DpiScaleX;
                int gap = (int)Math.Round(10 * scale);
                int x = Offset(cursor.X, work.Left, work.Right, bounds.Right - bounds.Left, gap);
                int y = Offset(cursor.Y, work.Top, work.Bottom, bounds.Bottom - bounds.Top, gap);
                SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, 0x0015);
            };
            place();
            // The first move can cause a DPI change and another layout pass.
            window.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, place);
        };
    }

}
