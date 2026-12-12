using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace Kiyan;

public partial class CapsuleWindow
{
    private readonly HorizontalTabScroll horizontalScroll = new();
    private static readonly string[] workspaceIcons = [Glyphs.Music, Glyphs.Timer, Glyphs.Clipboard, Glyphs.Apps];

    private void InitializeWorkspaceTabs()
    {
        for (int i = 0; i < workspace.Length; i++)
        {
            var tab = workspace[i].Tab;
            string label = (string)tab.Content;
            var icon = Geometry.Parse(workspaceIcons[i]);
            icon.Freeze();
            tab.Tag = new TabVisual(label, icon);
            AutomationProperties.SetName(tab, label);
            tab.ToolTip ??= label;
        }
    }

    private bool TabEnabled(FrameworkElement pane) =>
        pane == MediaPane || pane == TimerPane && preferences.TimerTabOn || pane == ClipboardPane && preferences.ClipboardTabOn
        || pane == ShortcutsPane && preferences.LaunchTabOn;

    private void ApplyTabAppearance()
    {
        var mode = preferences.Tabs == TabAppearance.Hidden ? TabAppearance.Icons : preferences.Tabs;
        bool hidden = preferences.Tabs == TabAppearance.Hidden;
        TabRow.Visibility = hidden ? Visibility.Collapsed : Visibility.Visible;
        TabRowHeight.Height = new GridLength(hidden ? 0 : 32);
        foreach (var (tab, pane) in workspace) tab.Visibility = TabEnabled(pane) ? Visibility.Visible : Visibility.Collapsed;
        if (Array.Find(workspace, item => item.Pane.Visibility == Visibility.Visible).Pane is { } current && !TabEnabled(current))
            SelectPane(MediaPane);
        DataTemplate? template = mode switch
        {
            TabAppearance.Icons => (DataTemplate)Resources["WorkspaceTabIcon"],
            TabAppearance.Dots => (DataTemplate)Resources["WorkspaceTabDot"],
            _ => null
        };
        foreach (var (tab, _) in workspace)
        {
            var visual = (TabVisual)tab.Tag;
            tab.ContentTemplate = template;
            tab.Content = template is null ? visual.Label : visual;
            tab.Width = mode switch { TabAppearance.Icons => 32, TabAppearance.Dots => 22, _ => double.NaN };
            if (template is null) tab.ClearValue(System.Windows.Controls.Control.PaddingProperty);
            else tab.Padding = new Thickness(0);
        }
    }

    internal sealed record TabVisual(string Label, Geometry Icon);

    private void BrowseTabs(object sender, MouseWheelEventArgs e)
    {
        if (!expanded || e.Delta == 0) return;
        horizontalScroll.Reset();
        CycleWorkspace(-Math.Sign(e.Delta));
        e.Handled = true;
    }

    private void ReadHorizontalWheel(ref MSG message, ref bool handled)
    {
        if (handled || message.message != HorizontalTabScroll.Message || message.hwnd != handle) return;
        if (!expanded || !Panel.IsVisible || Panel.IsMouseCaptureWithin || (message.wParam.ToInt64() & 0xffff) != 0)
        {
            horizontalScroll.Reset();
            return;
        }
        Point pointer = Panel.PointFromScreen(HorizontalTabScroll.Position(message));
        if (!new Rect(Panel.RenderSize).Contains(pointer))
        {
            horizontalScroll.Reset();
            return;
        }
        int direction = horizontalScroll.Step(HorizontalTabScroll.Delta(message), message.time);
        if (direction != 0) CycleWorkspace(direction);
        handled = true;
    }

    internal void CycleWorkspace(int direction, bool focus = false)
    {
        int current = Array.FindIndex(workspace, item =>
            focus ? item.Tab.IsKeyboardFocused : item.Pane.Visibility == Visibility.Visible);
        int next = current;
        for (int step = 0; step < workspace.Length; step++)
        {
            next = (next + direction + workspace.Length) % workspace.Length;
            if (TabEnabled(workspace[next].Pane)) break;
        }
        SelectPane(workspace[next].Pane);
        if (focus) Keyboard.Focus(workspace[next].Tab);
    }
}
