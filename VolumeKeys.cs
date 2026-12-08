using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Kiyan;

/// <summary>
/// Klavyenin ses tuşlarını (sesi aç, kıs, sessiz) yakalar ve sesi Kiyan üzerinden değiştirir.
/// Tuş Windows'a ulaşmadığından Windows'un kendi ses açılır penceresi hiç gösterilmez.
/// </summary>
internal sealed class VolumeKeys : IDisposable
{
    internal const int VolumeMute = 0xAD, VolumeDown = 0xAE, VolumeUp = 0xAF;
    private const int KeyboardLowLevel = 13, KeyDown = 0x0100, KeyUp = 0x0101, SysKeyDown = 0x0104, SysKeyUp = 0x0105;
    private readonly Action<int> handle;
    private readonly HookProc callback;
    private IntPtr hook;

    internal VolumeKeys(Action<int> handle)
    {
        this.handle = handle;
        callback = Hook;
    }

    internal bool Active => hook != IntPtr.Zero;

    internal bool Start()
    {
        if (hook != IntPtr.Zero) return true;
        using var process = Process.GetCurrentProcess();
        using var module = process.MainModule;
        hook = SetWindowsHookEx(KeyboardLowLevel, callback, GetModuleHandle(module?.ModuleName), 0);
        return hook != IntPtr.Zero;
    }

    public void Dispose()
    {
        if (hook == IntPtr.Zero) return;
        UnhookWindowsHookEx(hook);
        hook = IntPtr.Zero;
    }

    /// <summary>Sesi değiştirecek tuşun yakalanıp yakalanmayacağına karar verir (test edilebilir).</summary>
    internal static bool Intercepts(int virtualKey) => virtualKey is VolumeMute or VolumeDown or VolumeUp;

    private IntPtr Hook(int code, IntPtr message, IntPtr data)
    {
        if (code >= 0)
        {
            var info = Marshal.PtrToStructure<KeyInfo>(data);
            int kind = message.ToInt32();
            if (Intercepts((int)info.Key) && kind is KeyDown or KeyUp or SysKeyDown or SysKeyUp)
            {
                if (kind is KeyDown or SysKeyDown) handle((int)info.Key);
                return new IntPtr(1);
            }
        }
        return CallNextHookEx(hook, code, message, data);
    }

    private delegate IntPtr HookProc(int code, IntPtr message, IntPtr data);

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyInfo { public uint Key, Scan, Flags, Time; public IntPtr Extra; }

    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr module, uint thread);
    [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string? name);
}

/// <summary>Test için: tuşları yalnızca sayan, zinciri bozmayan düşük düzey klavye gözlemcisi.</summary>
internal sealed class KeyObserver : IDisposable
{
    private readonly HookProc callback;
    private IntPtr hook;
    internal int VolumeKeysSeen { get; private set; }

    internal KeyObserver() => callback = Hook;

    internal bool Start()
    {
        using var process = Process.GetCurrentProcess();
        using var module = process.MainModule;
        hook = SetWindowsHookEx(13, callback, GetModuleHandle(module?.ModuleName), 0);
        return hook != IntPtr.Zero;
    }

    public void Dispose() { if (hook != IntPtr.Zero) UnhookWindowsHookEx(hook); hook = IntPtr.Zero; }

    private IntPtr Hook(int code, IntPtr message, IntPtr data)
    {
        if (code >= 0 && message.ToInt32() == 0x0100 && VolumeKeys.Intercepts(Marshal.ReadInt32(data))) VolumeKeysSeen++;
        return CallNextHookEx(hook, code, message, data);
    }

    internal static void Send(byte key)
    {
        keybd_event(key, 0, 0, UIntPtr.Zero);
        keybd_event(key, 0, 2, UIntPtr.Zero);
    }

    private delegate IntPtr HookProc(int code, IntPtr message, IntPtr data);
    [DllImport("user32.dll")] private static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr module, uint thread);
    [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string? name);
    [DllImport("user32.dll")] private static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
}
