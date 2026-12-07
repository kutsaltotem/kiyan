using System;
using System.Windows.Controls;
using System.Windows.Input;

namespace Kiyan;

public sealed class CapsuleHeaderButton : Button
{
    internal bool DoubleClickToExpand { get; set; }
    internal bool Expanded { get; set; }
    internal bool DoubleClickLayout { get; set; }
    internal Func<bool>? PointerOverBlank { get; set; }
    internal Action? LayoutToggle { get; set; }

    internal bool AcceptPointerDown(int clickCount) => !DoubleClickToExpand || Expanded || clickCount % 2 == 0;

    internal bool HandleLayoutClick(bool blank, int clickCount)
    {
        if (!DoubleClickLayout || Expanded || !blank) return false;
        if (clickCount == 2) LayoutToggle?.Invoke();
        return true;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (HandleLayoutClick(PointerOverBlank?.Invoke() == true, e.ClickCount)) e.Handled = true;
        else if (AcceptPointerDown(e.ClickCount)) base.OnMouseLeftButtonDown(e);
        else e.Handled = true;
    }
}
