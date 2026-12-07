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
    private static readonly string[] workspaceIcons =
    [
        "M 1,10 L 4,10 L 6,3 L 10,16 L 13,7 L 16,10 L 19,10",
        "M 10,2 A 8,8 0 1 1 9.99,2 Z M 10,6 V 10 L 13,12",
        "M 2,7 H 6 L 10,3 V 17 L 6,13 H 2 Z M 13,7 Q 16,10 13,13 M 15,4 Q 21,10 15,16",
        "M 2,6 H 8 L 10,8 H 18 V 16 H 2 Z M 2,6 V 4 H 8",
        "M 7,4 H 4 V 18 H 16 V 4 H 13 M 7,2 H 13 V 6 H 7 Z M 7,10 H 13 M 7,13 H 13"
    ];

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

    private void ApplyTabAppearance()
    {
        var mode = preferences.Tabs;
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
            tab.Width = mode switch { TabAppearance.Icons => 43, TabAppearance.Dots => 30, _ => double.NaN };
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

    private void CycleWorkspace(int direction, bool focus = false)
    {
        int current = Array.FindIndex(workspace, item =>
            focus ? item.Tab.IsKeyboardFocused : item.Pane.Visibility == Visibility.Visible);
        int next = (current + direction + workspace.Length) % workspace.Length;
        SelectPane(workspace[next].Pane);
        if (focus) Keyboard.Focus(workspace[next].Tab);
    }
}
