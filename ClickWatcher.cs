using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Kiyan;

/// <summary>
/// Yalnız bir menü açıkken kurulan, fare tıklamalarını gözleyen (engellemeyen) düşük düzey kanca. Kapsül odak almadığı için
/// WPF, başka uygulamaya tıklanınca menüyü kapatmıyordu. Geri çağırma yalnız konumu bildirir ve hemen zinciri sürdürür;
/// iş Dispatcher'da yapılır. Menü kapanınca kanca kaldırılır.
/// </summary>
internal sealed class ClickWatcher : IDisposable
{
    private const int MouseLowLevel = 14, LeftDown = 0x0201, RightDown = 0x0204, MiddleDown = 0x0207;
    private readonly Action<int, int> clicked;
    private readonly HookProc callback;
    private IntPtr hook;

    internal ClickWatcher(Action<int, int> clicked)
    {
        this.clicked = clicked;
        callback = Hook;
        using var process = Process.GetCurrentProcess();
        using var module = process.MainModule;
        hook = SetWindowsHookEx(MouseLowLevel, callback, GetModuleHandle(module?.ModuleName), 0);
    }

    private IntPtr Hook(int code, IntPtr message, IntPtr data)
    {
        if (code >= 0 && message.ToInt32() is LeftDown or RightDown or MiddleDown)
            clicked(Marshal.ReadInt32(data), Marshal.ReadInt32(data, 4));
        return CallNextHookEx(hook, code, message, data);
    }

    public void Dispose()
    {
        if (hook != IntPtr.Zero) UnhookWindowsHookEx(hook);
        hook = IntPtr.Zero;
    }

    private delegate IntPtr HookProc(int code, IntPtr message, IntPtr data);
    [DllImport("user32.dll")] private static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr module, uint thread);
    [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string? name);
}
