using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Kiyan;

internal static class Native
{
    private const uint NoSize = 1, NoZOrder = 4, NoActivate = 16;
    private const int Caption = 0x00C00000;
    private const int ExNoActivate = 0x08000000, ExToolWindow = 0x80;
    private static readonly IntPtr Topmost = new(-1);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr window);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out Rect bounds);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] private static extern int GetWindowLongW(IntPtr window, int index);
    [DllImport("user32.dll")] private static extern int SetWindowLongW(IntPtr window, int index, int value);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out Rect bounds, int size);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after,
        int x, int y, int cx, int cy, uint flags);

    internal static void AllowActivation(IntPtr window, bool allow)
    {
        int style = GetWindowLongW(window, -20) | ExToolWindow;
        SetWindowLongW(window, -20, allow ? style & ~ExNoActivate : style | ExNoActivate);
    }

    internal static bool IsPassive(IntPtr window) => (GetWindowLongW(window, -20) & ExNoActivate) != 0;
    internal static IntPtr Foreground => GetForegroundWindow();
    internal static bool RestoreForeground(IntPtr own, IntPtr previous) =>
        GetForegroundWindow() == own && previous != IntPtr.Zero && previous != own && SetForegroundWindow(previous);

    internal static double DpiScale(IntPtr window) => Math.Max(96u, GetDpiForWindow(window)) / 96.0;

    internal static bool ReadPointer(IntPtr window, out Point point, out bool overWindow)
    {
        overWindow = false;
        if (!GetCursorPos(out point)) return false;
        overWindow = GetWindowRect(window, out var bounds) &&
            point.X >= bounds.Left && point.X < bounds.Right &&
            point.Y >= bounds.Top && point.Y < bounds.Bottom;
        return true;
    }

    internal static void Place(IntPtr window, Screen monitor, double width, double height, DockEdge edge, double inset, bool test)
    {
        if (test)
        {
            SetWindowPos(window, IntPtr.Zero, -20000, -20000, 0, 0, NoSize | NoZOrder | NoActivate);
            return;
        }
        double scale = DpiScale(window);
        var work = monitor.WorkingArea;
        var (x, y) = Anchor(work.Left, work.Top, work.Right, work.Bottom,
            (int)Math.Round(width * scale), (int)Math.Round(height * scale), (int)Math.Round(inset * scale), edge);
        SetWindowPos(window, Topmost, x, y, 0, 0, NoSize | NoActivate);
    }

    internal static (int X, int Y) Anchor(int left, int top, int right, int bottom,
        int width, int height, int inset, DockEdge edge) => edge switch
        {
            DockEdge.Left => (left + inset, top + (bottom - top - height) / 2),
            DockEdge.Right => (right - width - inset, top + (bottom - top - height) / 2),
            _ => (left + (right - left - width) / 2, top + inset)
        };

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
