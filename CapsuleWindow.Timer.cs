using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace Kiyan;

public partial class CapsuleWindow
{
    private string mediaHeader = "Kiyan · Medya";
    private string? countdownHeader;
    private int displayedLaps;

    private void Preset(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string minutes } && int.TryParse(minutes, out var length))
            timer.SetMode(TimeSpan.FromMinutes(length));
        RefreshTimer();
    }

    private void StartStopwatchMode(object sender, RoutedEventArgs e) { timer.SetMode(null); RefreshTimer(); }
    private void ResetTimer(object sender, RoutedEventArgs e) { timer.Reset(); RefreshTimer(); }
    private void ToggleTimer(object sender, RoutedEventArgs e) { timer.Toggle(); RefreshTimer(); }
    private void AddLap(object sender, RoutedEventArgs e) { timer.Lap(); RefreshTimer(); }

    internal void RefreshTimer()
    {
        timer.Tick();
        var value = timer.Display;
        bool countdown = timer.Target is not null;
        bool showTimer = expanded && TimerPane.IsVisible;
        bool complete = countdown && value == TimeSpan.Zero;
        bool started = timer.Elapsed > TimeSpan.Zero;
        string display = countdown ? FormatTime(Math.Ceiling(value.TotalSeconds)) : FormatStopwatch(value);

        countdownHeader = !countdown ? null : complete ? "Zaman · Süre doldu"
            : timer.Running || started ? $"Zaman · {display}" : null;
        UpdateHeaderText();
        timerRefresh.IsEnabled = IsVisible && timer.Running && (showTimer || countdown && !expanded);
        if (!showTimer) return;

        TimerTime.Text = display;
        TimerToggle.Content = timer.Running ? "Duraklat" : started ? "Sürdür" : "Başlat";
        TimerToggle.IsEnabled = !complete;
        LapButton.Visibility = countdown ? Visibility.Collapsed : Visibility.Visible;
        LapButton.IsEnabled = timer.Running && timer.Laps.Count < TimerState.MaxLaps;
        LapPanel.Visibility = countdown ? Visibility.Collapsed : Visibility.Visible;
        CountdownMeter.Visibility = countdown ? Visibility.Visible : Visibility.Collapsed;
        Grid.SetColumnSpan(TimerControls, countdown ? 2 : 1);
        if (timer.Target is { } target)
            CountdownMeter.Value = Math.Clamp((1 - value.TotalMilliseconds / target.TotalMilliseconds) * 100, 0, 100);

        string status = complete ? "Süre doldu" : timer.Running ? "Sürüyor" : started ? "Duraklatıldı" : "Hazır";
        if (TimerStatus.Text != status)
        {
            TimerStatus.Text = status;
            UIElementAutomationPeer.FromElement(TimerStatus)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }

        if (displayedLaps == timer.Laps.Count) return;
        displayedLaps = timer.Laps.Count;
        LapHistory.ItemsSource = timer.Laps.Select((time, index) => $"Tur {index + 1}  ·  {FormatStopwatch(time)}").ToArray();
        LapEmpty.Visibility = displayedLaps == 0 ? Visibility.Visible : Visibility.Collapsed;
        LapScroll.Visibility = displayedLaps == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (displayedLaps > 0) LapScroll.ScrollToEnd();
    }

    private void UpdateHeaderText() => HeaderText.Text = !expanded && countdownHeader is { } time ? time : mediaHeader;

    private static string FormatStopwatch(TimeSpan time) => time.ToString(time.TotalHours >= 1 ? @"h\:mm\:ss\.fff" : @"mm\:ss\.fff");
}
