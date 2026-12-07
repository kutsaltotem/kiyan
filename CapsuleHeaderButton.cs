using System.Windows.Controls;
using System.Windows.Input;

namespace Kiyan;

public sealed class CapsuleHeaderButton : Button
{
    internal bool DoubleClickToExpand { get; set; }
    internal bool Expanded { get; set; }

    internal bool AcceptPointerDown(int clickCount) => !DoubleClickToExpand || Expanded || clickCount % 2 == 0;

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (AcceptPointerDown(e.ClickCount)) base.OnMouseLeftButtonDown(e);
        else e.Handled = true;
    }
}
