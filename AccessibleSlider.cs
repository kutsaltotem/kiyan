using System;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;

namespace Kiyan;

public sealed class AccessibleSlider : Slider
{
    internal Action? CommitFromAutomation { get; set; }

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
            owner.CommitFromAutomation?.Invoke();
        }
    }
}
