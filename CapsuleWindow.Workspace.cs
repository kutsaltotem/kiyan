using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace Kiyan;

public partial class CapsuleWindow
{
    private readonly HorizontalTabScroll horizontalScroll = new();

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
