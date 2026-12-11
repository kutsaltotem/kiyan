using System;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Screen = System.Windows.Forms.Screen;

namespace Kiyan;

public partial class CapsuleWindow
{
    private bool keyboardMode;
    private IntPtr previousForeground;

    internal void RequestKeyboardMode(IntPtr previous)
    {
        if (test || handle == IntPtr.Zero || !IsVisible
            || Screen.AllScreens.Any(screen => Native.HasFullscreen(handle, screen))) return;
        edgeHover.Reset(waitForExit: true);
        if (!expanded) Expand(true);
        previousForeground = previous;
        keyboardMode = true;
        UpdateVisibilityHotkey();
        Native.AllowActivation(handle, true);
        if (!Activate()) { EndKeyboardMode(); return; }
        Keyboard.Focus(Array.Find(workspace, item => item.Pane.Visibility == Visibility.Visible).Tab ?? (IInputElement)Header);
    }

    private void EndKeyboardMode(bool returnFocus = false)
    {
        if (!keyboardMode) return;
        keyboardMode = false;
        UpdateVisibilityHotkey();
        Native.AllowActivation(handle, false);
        IntPtr prior = previousForeground;
        previousForeground = IntPtr.Zero;
        if (!returnFocus || Native.Foreground != handle || Native.RestoreForeground(handle, prior)) return;
        Hide();
        Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(PlaceAndCheck));
    }

    private void KeyboardCommand(object sender, KeyEventArgs e)
    {
        if (!keyboardMode) return;
        if (e.Key == Key.Escape)
        {
            EndKeyboardMode(returnFocus: true);
            e.Handled = true;
        }
        else if (e.Key is Key.Left or Key.Right && workspace.Any(item => item.Tab.IsKeyboardFocused))
        {
            CycleWorkspace(e.Key == Key.Right ? 1 : -1, focus: true);
            e.Handled = true;
        }
    }

    internal void ApplyMotionSettings()
    {
        if (animationsEnabled()) return;
        StopLyricRoll();
        SnapToLayout();
        Shell.BeginAnimation(OpacityProperty, null);
        Shell.Opacity = idleOpacity;
        RadarButton.BeginAnimation(OpacityProperty, null);
        FadeInTrackVisuals(includeTitle: true);
    }

    private void AccessibilitySettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.ClientAreaAnimation))
            Dispatcher.BeginInvoke(new Action(ApplyMotionSettings));
        if (e.PropertyName == nameof(SystemParameters.HighContrast))
            Dispatcher.BeginInvoke(new Action(() => ApplyPalette(preferences.Colors)));
    }
}
