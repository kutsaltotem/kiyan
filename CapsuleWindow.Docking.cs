using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Screen = System.Windows.Forms.Screen;
using Rectangle = System.Drawing.Rectangle;

namespace Kiyan;

public partial class CapsuleWindow
{
    private string? bottomBarMonitor;
    private long bottomBarChecked;
    private int bottomBarHeight;

    internal int HorizontalOffset => preferences.Edge switch
    {
        DockEdge.Bottom => preferences.BottomOffset,
        DockEdge.Left or DockEdge.Right => preferences.SideOffset,
        _ => preferences.TopOffset
    };

    private Rectangle AvailableWorkArea(Screen monitor)
    {
        var work = monitor.WorkingArea;
        if (test || preferences.Edge != DockEdge.Bottom) return work;
        long now = Environment.TickCount64;
        if (bottomBarMonitor != monitor.DeviceName || now - bottomBarChecked >= 2000)
        {
            bottomBarMonitor = monitor.DeviceName;
            bottomBarChecked = now;
            bottomBarHeight = Native.BottomAutoHideHeight(monitor.Bounds, (int)Math.Ceiling(48 * Native.DpiScale(handle)));
        }
        return ReserveAutoHideArea(work, monitor.Bounds, bottomBarHeight);
    }

    internal static Rectangle ReserveAutoHideArea(Rectangle work, Rectangle bounds, int pixels)
    {
        if (pixels <= 0) return work;
        int bottom = Math.Clamp(bounds.Bottom - pixels, work.Top, work.Bottom);
        return Rectangle.FromLTRB(work.Left, work.Top, work.Right, bottom);
    }

    internal MenuItem BuildOffsetMenu(ContextMenu owner)
    {
        DockEdge edge = preferences.Edge;
        var menu = new MenuItem { Header = Loc.T("Yatay konum"), IsEnabled = edge is DockEdge.Top or DockEdge.Bottom };
        if (!menu.IsEnabled) return menu;
        var content = new StackPanel { Margin = new Thickness(5, 3, 8, 4) };
        var caption = new TextBlock();
        var slider = new Slider
        {
            Minimum = -100, Maximum = 100, Width = 180, Value = HorizontalOffset, SmallChange = 5,
            LargeChange = 20, TickFrequency = 5, IsSnapToTickEnabled = true, IsMoveToPointEnabled = true
        };
        AutomationProperties.SetName(slider, Loc.T("Kiyan yatay konumu"));
        UpdateCaption(HorizontalOffset);
        content.Children.Add(caption);
        content.Children.Add(slider);
        menu.Items.Add(new MenuItem { Header = content, StaysOpenOnClick = true, Focusable = false });
        bool changed = false;
        slider.ValueChanged += (_, e) =>
        {
            int value = (int)Math.Round(e.NewValue);
            preferences = edge == DockEdge.Bottom ? preferences with { BottomOffset = value }
                : preferences with { TopOffset = value };
            changed = true;
            UpdateCaption(value);
            PlaceAndCheck();
        };
        owner.Closed += (_, _) => { if (changed) SavePreferences(); };
        return menu;

        void UpdateCaption(int offset) => caption.Text = offset == 0 ? Loc.T("Ortada")
            : $"{(offset < 0 ? Loc.T("Sol") : Loc.T("Sağ"))} · %{Math.Abs(offset)}";
    }
}
