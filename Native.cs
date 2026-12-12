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

    [StructLayout(LayoutKind.Sequential)]
    private struct AppBarData
    {
        public uint Size;
        public IntPtr Window;
        public uint CallbackMessage;
        public uint Edge;
        public Rect Bounds;
        public IntPtr Parameter;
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
    [DllImport("shell32.dll")] private static extern IntPtr SHAppBarMessage(uint message, ref AppBarData data);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after,
        int x, int y, int cx, int cy, uint flags);

    internal static void AllowActivation(IntPtr window, bool allow)
    {
        int style = GetWindowLongW(window, -20) | ExToolWindow;
        SetWindowLongW(window, -20, allow ? style & ~ExNoActivate : style | ExNoActivate);
    }

    internal static bool IsPassive(IntPtr window) => (GetWindowLongW(window, -20) & ExNoActivate) != 0;
    internal static IntPtr Foreground => GetForegroundWindow();

    /// <summary>Tuş / fare düğmesi şu an basılı mı (sistem geneli).</summary>
    internal static bool CursorPosition(out int x, out int y)
    {
        bool ok = GetCursorPos(out Point point); x = point.X; y = point.Y; return ok;
    }

    internal static bool AsyncKey(int key) => (GetAsyncKeyState(key) & 0x8000) != 0;

    /// <summary>Tuş / düğme şu an basılı ya da son sorgudan beri basılıp bırakıldı mı (kısa tıklamaları kaçırmaz).</summary>
    internal static bool AsyncKeyHit(int key) => (GetAsyncKeyState(key) & 0x8001) != 0;
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);

    /// <summary>
    /// Pencereyi öne getirir. Kapsül odak almadığı için Kiyan çoğu zaman ön plandaki uygulama değildir; Windows bu durumda
    /// SetForegroundWindow'u reddeder ve pencere görev çubuğunda yanıp söner. SwitchToThisWindow (Alt+Tab ile aynı yol)
    /// bu kısıtlamaya takılmaz. Girdi kuyruğuna bağlanma (AttachThreadInput) bilerek kullanılmaz.
    /// </summary>
    internal static void BringToFront(IntPtr window)
    {
        if (window == IntPtr.Zero) return;
        if (SetForegroundWindow(window) && GetForegroundWindow() == window) return;
        SwitchToThisWindow(window, true);
    }

    [DllImport("user32.dll")] private static extern void SwitchToThisWindow(IntPtr window, bool altTab);
    internal static bool RestoreForeground(IntPtr own, IntPtr previous) =>
        GetForegroundWindow() == own && previous != IntPtr.Zero && previous != own && SetForegroundWindow(previous);

    internal static bool WindowBounds(IntPtr window, out System.Windows.Rect bounds)
    {
        bool ok = GetWindowRect(window, out var r);
        bounds = ok ? new System.Windows.Rect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top) : System.Windows.Rect.Empty;
        return ok;
    }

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

    internal static void Place(IntPtr window, Rectangle work, double width, double height, DockEdge edge, double inset,
        int offset, bool test, bool raise = true)
    {
        if (test)
        {
            SetWindowPos(window, IntPtr.Zero, -20000, -20000, 0, 0, NoSize | NoZOrder | NoActivate);
            return;
        }
        double scale = DpiScale(window);
        var (x, y) = Anchor(work.Left, work.Top, work.Right, work.Bottom,
            (int)Math.Round(width * scale), (int)Math.Round(height * scale), (int)Math.Round(inset * scale), edge, offset);
        // raise=false: menü / iletişim penceresi açıkken konum düzelir ama kapsül onların üstüne çıkmaz.
        SetWindowPos(window, raise ? Topmost : IntPtr.Zero, x, y, 0, 0, NoSize | NoActivate | (raise ? 0u : 0x0004u));
    }

    /// <summary>Konumu ve sırayı değiştirmeden yalnız fiziksel boyutu ayarlar.</summary>
    internal static void Resize(IntPtr window, int width, int height) =>
        SetWindowPos(window, IntPtr.Zero, 0, 0, width, height, 0x0002 | 0x0004 | NoActivate);

    internal static (int X, int Y) Anchor(int left, int top, int right, int bottom,
        int width, int height, int inset, DockEdge edge, int offset = 0)
    {
        if (edge is DockEdge.Left or DockEdge.Right)
        {
            int span = Math.Max(0, bottom - top - height);
            int edgeMargin = Math.Min(8, span / 2);
            int y = top + edgeMargin + (span - edgeMargin * 2) * (Math.Clamp(offset, -100, 100) + 100) / 200;
            return (edge == DockEdge.Left ? left + inset : right - width - inset, y);
        }
        int travel = Math.Max(0, right - left - width);
        int margin = Math.Min(inset, travel / 2);
        int x = left + margin + (travel - margin * 2) * (Math.Clamp(offset, -100, 100) + 100) / 200;
        return (x, edge == DockEdge.Bottom ? Math.Max(top, bottom - height - inset) : top + inset);
    }

    internal static Point Adjacent(Rectangle work, Rectangle anchor, DockEdge edge, int width, int height, int gap)
    {
        int x = anchor.Left + (anchor.Width - width) / 2;
        int y = anchor.Top + (anchor.Height - height) / 2;
        switch (edge)
        {
            case DockEdge.Left: x = anchor.Right + gap; break;
            case DockEdge.Right: x = anchor.Left - width - gap; break;
            case DockEdge.Bottom: y = anchor.Top - height - gap; break;
            default: y = anchor.Bottom + gap; break;
        }
        return new(Math.Clamp(x, work.Left, Math.Max(work.Left, work.Right - width)),
            Math.Clamp(y, work.Top, Math.Max(work.Top, work.Bottom - height)));
    }

    internal static void PlaceAdjacent(IntPtr handle, Rectangle work, System.Windows.Rect anchor,
        DockEdge edge, double width, double height, double dpi, double gap)
    {
        if (handle == IntPtr.Zero) return;
        var rect = Rectangle.FromLTRB((int)anchor.Left, (int)anchor.Top, (int)anchor.Right, (int)anchor.Bottom);
        var target = Adjacent(work, rect, edge, (int)Math.Ceiling(width * dpi),
            (int)Math.Ceiling(height * dpi), (int)Math.Round(gap * dpi));
        if (GetWindowRect(handle, out var current) && current.Left == target.X && current.Top == target.Y) return;
        SetWindowPos(handle, IntPtr.Zero, target.X, target.Y, 0, 0, NoSize | NoZOrder | NoActivate);
    }

    internal static int BottomAutoHideHeight(Rectangle screen, int fallbackHeight)
    {
        const uint bottomEdge = 3, getAutoHideBarForMonitor = 11;
        var bar = new AppBarData
        {
            Size = (uint)Marshal.SizeOf<AppBarData>(),
            Edge = bottomEdge,
            Bounds = new Rect { Left = screen.Left, Top = screen.Top, Right = screen.Right, Bottom = screen.Bottom }
        };
        IntPtr window = SHAppBarMessage(getAutoHideBarForMonitor, ref bar);
        if (window == IntPtr.Zero) return 0;
        return GetWindowRect(window, out var bounds) && bounds.Bottom > bounds.Top
            ? bounds.Bottom - bounds.Top : fallbackHeight;
    }

    internal static bool HasFullscreen(IntPtr own, Screen monitor)
    {
        var front = GetForegroundWindow();
        if (front == IntPtr.Zero || front == own || front == GetShellWindow() || IsIconic(front)) return false;
        // Ekranı kaplayan şeffaf katmanlar (NVIDIA GeForce Overlay, oyun içi FPS katmanları) tam ekran uygulama değildir:
        // tıklamayı geçiren (WS_EX_TRANSPARENT) ya da katmanlı araç penceresi (LAYERED + TOOLWINDOW) olanları say.
        int extended = GetWindowLongW(front, -20);
        if ((extended & 0x20) != 0 || (extended & 0x80080) == 0x80080) return false;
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
