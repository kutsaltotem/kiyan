using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Kiyan;

/// <summary>Klavye düzeni / Caps Lock bildirimi, şarj ve düşük pil bildirimi, zaman çizgisinde tekerlekle sarma.</summary>
public partial class CapsuleWindow
{
    private readonly DispatcherTimer keyboardTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(300) };
    private IntPtr keyboardWindow;
    private int keyboardLayout;
    private bool? capsLock;
    private int lowBatteryWarned = 101;

    private void InitializeSignals()
    {
        keyboardTimer.Tick += (_, _) => CheckKeyboard();
        Loaded += (_, _) =>
        {
            if (IsDemo) return;
            UpdateKeyboardTimer();
            lastOnline = System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online;
            SystemEvents.PowerModeChanged += PowerChanged;
        };
        Closed += (_, _) => { keyboardTimer.Stop(); SystemEvents.PowerModeChanged -= PowerChanged; };
    }

    private void UpdateKeyboardTimer() => keyboardTimer.IsEnabled = preferences.KeyboardNotice && !IsDemo;

    private void CheckKeyboard()
    {
        IntPtr foreground = Native.Foreground;
        int layout = (int)((long)GetKeyboardLayout(GetWindowThreadProcessId(foreground, out _)) & 0xFFFF);
        bool caps = (GetKeyState(0x14) & 1) != 0;
        // Pencere değişince düzen farklı olabilir (Windows düzeni pencere başına tutabilir); yalnız aynı pencerede değişimi bildir.
        bool sameWindow = foreground == keyboardWindow;
        if (sameWindow && keyboardLayout != 0 && layout != 0 && layout != keyboardLayout) AnnounceLayout(layout);
        if (capsLock is { } before && before != caps)
            ShowNotice(Glyphs.Keyboard, caps ? Loc.T("Caps Lock açık") : Loc.T("Caps Lock kapalı"));
        keyboardWindow = foreground;
        if (layout != 0) keyboardLayout = layout;
        capsLock = caps;
    }

    internal void AnnounceLayout(int languageId)
    {
        string name;
        try { name = CultureInfo.GetCultureInfo(languageId).NativeName; }
        catch (CultureNotFoundException) { name = $"0x{languageId:X4}"; }
        string shortName = name.Length > 24 ? name[..24] + "…" : name;
        ShowNotice(Glyphs.Keyboard, Loc.T("Klavye") + " · " + shortName);
    }

    private void PowerChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode != PowerModes.StatusChange) return;
        Dispatcher.BeginInvoke(new Action(AnnounceBattery));
    }

    private bool? lastOnline;

    internal void AnnounceBattery()
    {
        if (!preferences.BatteryNotice) return;
        var power = System.Windows.Forms.SystemInformation.PowerStatus;
        if (power.BatteryChargeStatus.HasFlag(System.Windows.Forms.BatteryChargeStatus.NoSystemBattery) || power.BatteryLifePercent is < 0 or > 1) return;
        int level = (int)Math.Round(power.BatteryLifePercent * 100);
        bool online = power.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online;
        if (lastOnline is { } before && before != online)
        {
            ShowNotice(online ? Glyphs.Plug : Glyphs.Battery, (online ? Loc.T("Şarj oluyor") : Loc.T("Pilde")) + $"  %{level}",
                milliseconds: 2600, battery: level);
            if (online) lowBatteryWarned = 101;
        }
        else if (!online && level <= 20 && level < lowBatteryWarned - 9)
        {
            lowBatteryWarned = level;
            ShowNotice(Glyphs.Battery, Loc.T("Pil azaldı") + $"  %{level}", milliseconds: 4000, battery: level);
        }
        lastOnline = online;
    }

    private async void SeekByWheel(object sender, MouseWheelEventArgs e)
    {
        if (!Timeline.IsEnabled || e.Delta == 0) return;
        e.Handled = true;
        Timeline.Value = Math.Clamp(Timeline.Value + Math.Sign(e.Delta) * 5, 0, Timeline.Maximum);
        await CommitSeekAsync();
    }

    [DllImport("user32.dll")] private static extern IntPtr GetKeyboardLayout(uint thread);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32.dll")] private static extern short GetKeyState(int key);
}
