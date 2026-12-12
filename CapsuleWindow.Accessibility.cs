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
        FocusWorkspace();
    }

    private void FocusWorkspace()
    {
        var current = Array.Find(workspace, item => item.Pane.Visibility == Visibility.Visible);
        if (current.Tab is { IsVisible: true }) Keyboard.Focus(current.Tab);
        else if (current.Pane is null || !current.Pane.MoveFocus(new TraversalRequest(FocusNavigationDirection.First)))
            Keyboard.Focus(Header);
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

    internal static int WorkspaceDirection(Key key, ModifierKeys modifiers) => key != Key.Tab ? 0 : modifiers switch
    {
        ModifierKeys.Control => 1,
        ModifierKeys.Control | ModifierKeys.Shift => -1,
        _ => 0
    };

    internal static int LauncherIndex(Key key, ModifierKeys modifiers)
    {
        if (modifiers != ModifierKeys.Control) return -1;
        int digit = key switch
        {
            >= Key.D0 and <= Key.D9 => key - Key.D0,
            >= Key.NumPad0 and <= Key.NumPad9 => key - Key.NumPad0,
            _ => -1
        };
        return digit < 0 ? -1 : digit == 0 ? 9 : digit - 1;
    }

    internal bool TryLauncherKey(Key key, ModifierKeys modifiers, bool repeated)
    {
        if (!ShortcutsPane.IsVisible || openMenus != 0) return false;
        int index = LauncherIndex(key, modifiers);
        if (index < 0 || index >= ShortcutList.Items.Count || shortcutPaths[index] is null) return false;
        if (!repeated) LaunchShortcut(index);
        return true;
    }

    private void KeyboardCommand(object sender, KeyEventArgs e)
    {
        if (!keyboardMode) return;
        if (TryLauncherKey(e.Key, Keyboard.Modifiers, e.IsRepeat)) { e.Handled = true; return; }
        int direction = WorkspaceDirection(e.Key, Keyboard.Modifiers);
        if (e.Key == Key.A && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && orderedActivities.Length > 0)
        {
            OpenActivityList();
            e.Handled = true;
        }
        else if (direction != 0)
        {
            CycleWorkspace(direction);
            FocusWorkspace();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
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
