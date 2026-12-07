using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace Kiyan;

internal sealed class OverlayHotkey(Func<bool> canInvoke, Action toggle,
    Func<IntPtr, bool>? register = null, Action<IntPtr>? unregister = null) : IDisposable
{
    internal const int Message = 0x0312, Id = 0x4B48;
    internal const uint Alt = 0x0001, KeyH = 0x48;
    private const uint NoRepeat = 0x4000;
    private IntPtr attemptedWindow;
    internal bool Registered { get; private set; }
    internal bool RegistrationFailed => attemptedWindow != IntPtr.Zero && !Registered;

    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr window, int id);

    internal void Update(IntPtr window, bool eligible)
    {
        if (!eligible || window == IntPtr.Zero) { Dispose(); return; }
        if (attemptedWindow == window) return;
        Dispose();
        attemptedWindow = window;
        Registered = register?.Invoke(window) ?? RegisterHotKey(window, Id, Alt | NoRepeat, KeyH);
        if (Registered) ComponentDispatcher.ThreadPreprocessMessage += OnWindowMessage;
    }

    public void Dispose()
    {
        if (Registered)
        {
            Registered = false;
            ComponentDispatcher.ThreadPreprocessMessage -= OnWindowMessage;
            if (unregister is not null) unregister(attemptedWindow);
            else UnregisterHotKey(attemptedWindow, Id);
        }
        attemptedWindow = IntPtr.Zero;
    }

    private void OnWindowMessage(ref MSG message, ref bool handled)
    {
        if (handled || !Registered || message.message != Message || message.hwnd != attemptedWindow
            || message.wParam != new IntPtr(Id)) return;
        long chord = message.lParam.ToInt64();
        if ((chord & 0x000f) != Alt || ((chord >> 16) & 0xffff) != KeyH) return;
        handled = true;
        if (canInvoke()) toggle();
        else Dispose();
    }
}
