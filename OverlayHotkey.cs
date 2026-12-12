using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace Kiyan;

internal sealed class OverlayHotkey(Func<bool> canInvoke, Action toggle,
    Func<IntPtr, bool>? register = null, Action<IntPtr>? unregister = null) : IDisposable
{
    internal const int Message = 0x0312, Id = 0x4B48;
    internal const uint Alt = 0x0001, KeyH = 0x48;
    internal const uint KeyF10 = 0x79;
    internal static bool Allows(uint modifiers, uint key) => key != 0 && ((modifiers & 0xf) != 0 || key == KeyF10);
    private const uint NoRepeat = 0x4000;
    private IntPtr attemptedWindow;
    internal bool Registered { get; private set; }
    private uint modifiers = Alt, key = KeyH;

    /// <summary>Kısayolu değiştirir; kayıtlıysa yeni tuşla yeniden kaydedilir.</summary>
    internal void Configure(uint newModifiers, uint newKey)
    {
        newModifiers &= 0x000f;
        if (!Allows(newModifiers, newKey)) { newModifiers = Alt; newKey = KeyH; }
        if (newModifiers == modifiers && newKey == key) return;
        IntPtr window = attemptedWindow;
        Dispose();
        modifiers = newModifiers;
        key = newKey;
        if (window != IntPtr.Zero) Update(window, true);
    }

    internal static string Describe(uint modifiers, uint key)
    {
        var parts = new System.Collections.Generic.List<string>();
        if ((modifiers & 0x2) != 0) parts.Add("Ctrl");
        if ((modifiers & 0x1) != 0) parts.Add("Alt");
        if ((modifiers & 0x4) != 0) parts.Add("Shift");
        if ((modifiers & 0x8) != 0) parts.Add("Win");
        parts.Add(System.Windows.Input.KeyInterop.KeyFromVirtualKey((int)key).ToString() switch
        {
            var name when name.Length == 2 && name[0] == 'D' && char.IsDigit(name[1]) => name[1..],
            var name => name
        });
        return string.Join("+", parts);
    }
    internal bool RegistrationFailed => attemptedWindow != IntPtr.Zero && !Registered;

    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr window, int id);

    internal void Update(IntPtr window, bool eligible)
    {
        if (!eligible || window == IntPtr.Zero) { Dispose(); return; }
        if (attemptedWindow == window) return;
        Dispose();
        attemptedWindow = window;
        Registered = register?.Invoke(window) ?? RegisterHotKey(window, Id, modifiers | NoRepeat, key);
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
        if ((chord & 0x000f) != modifiers || ((chord >> 16) & 0xffff) != key) return;
        handled = true;
        if (canInvoke()) toggle();
        else Dispose();
    }
}
