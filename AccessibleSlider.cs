using System;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;

namespace Kiyan;

public sealed class AccessibleSlider : Slider
{
    internal Action? CommitValue { get; set; }

    private Key? heldKey;
    internal bool IsAdjusting => IsMouseCaptureWithin || heldKey.HasValue;

    internal void BeginAdjustment(Key key, ModifierKeys modifiers)
    {
        if (modifiers == ModifierKeys.None && key is Key.Left or Key.Right or Key.Up or Key.Down
            or Key.Home or Key.End or Key.PageUp or Key.PageDown)
            heldKey = key;
    }

    internal void EndAdjustment(Key key)
    {
        if (heldKey != key) return;
        heldKey = null;
        if (IsEnabled) CommitValue?.Invoke();
    }

    internal void CancelAdjustment() => heldKey = null;

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (!e.Handled) BeginAdjustment(e.Key, Keyboard.Modifiers);
    }

    protected override void OnPreviewKeyUp(KeyEventArgs e)
    {
        base.OnPreviewKeyUp(e);
        EndAdjustment(e.Key);
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        CancelAdjustment();
        base.OnLostKeyboardFocus(e);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer(AccessibleSlider owner) : SliderAutomationPeer(owner), IRangeValueProvider
    {
        public override object GetPattern(PatternInterface patternInterface) =>
            patternInterface == PatternInterface.RangeValue ? this : base.GetPattern(patternInterface);

        public bool IsReadOnly => !owner.IsEnabled;
        public double Value => owner.Value;
        public double Minimum => owner.Minimum;
        public double Maximum => owner.Maximum;
        public double SmallChange => owner.SmallChange;
        public double LargeChange => owner.LargeChange;

        public void SetValue(double value)
        {
            if (!owner.IsEnabled) throw new ElementNotEnabledException();
            if (!double.IsFinite(value) || value < Minimum || value > Maximum)
                throw new ArgumentOutOfRangeException(nameof(value));
            owner.SetCurrentValue(ValueProperty, value);
            owner.CommitValue?.Invoke();
        }
    }
}
