using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Kiyan;

internal static class Native
{
    private const uint NoSize = 1, NoZOrder = 4, NoActivate = 16;
    private const int Caption = 0x00C00000;
    private static readonly IntPtr Topmost = new(-1);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr window);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out Rect bounds);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] private static extern int GetWindowLongW(IntPtr window, int index);
    [DllImport("user32.dll")] private static extern int SetWindowLongW(IntPtr window, int index, int value);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out Rect bounds, int size);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after,
        int x, int y, int cx, int cy, uint flags);

    internal static void KeepFocus(IntPtr window) =>
        SetWindowLongW(window, -20, GetWindowLongW(window, -20) | 0x08000000 | 0x80);

    internal static void Place(IntPtr window, Screen monitor, double width, bool test)
    {
        if (test)
        {
            SetWindowPos(window, IntPtr.Zero, -20000, -20000, 0, 0, NoSize | NoZOrder | NoActivate);
            return;
        }
        var bounds = monitor.Bounds;
        double scale = Math.Max(96u, GetDpiForWindow(window)) / 96.0;
        var size = (int)Math.Round(width * scale);
        var x = bounds.Left + (bounds.Width - size) / 2;
        var y = Math.Max(bounds.Top, monitor.WorkingArea.Top) + (int)Math.Round(8 * scale);
        SetWindowPos(window, Topmost, x, y, 0, 0, NoSize | NoActivate);
    }

    internal static bool HasFullscreen(IntPtr own, Screen monitor)
    {
        var front = GetForegroundWindow();
        if (front == IntPtr.Zero || front == own || front == GetShellWindow() || IsIconic(front)) return false;
        if ((GetWindowLongW(front, -16) & Caption) == Caption && IsZoomed(front)) return false;
        if (DwmGetWindowAttribute(front, 9, out var window, Marshal.SizeOf<Rect>()) != 0 &&
            !GetWindowRect(front, out window)) return false;

        var screen = monitor.Bounds;
        return Covers(screen.Left, screen.Top, screen.Right, screen.Bottom,
            window.Left, window.Top, window.Right, window.Bottom);
    }

    internal static bool Covers(int left, int top, int right, int bottom, int winLeft, int winTop, int winRight, int winBottom) =>
        winLeft <= left + 2 && winTop <= top + 2 && winRight >= right - 2 && winBottom >= bottom - 2;
}
