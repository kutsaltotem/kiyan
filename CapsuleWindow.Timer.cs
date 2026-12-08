using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace Kiyan;

public partial class CapsuleWindow
{
    private string? countdownHeader;
    private int displayedLaps;

    private void Preset(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string minutes } && int.TryParse(minutes, out var length))
        {
            lastCountdown = TimeSpan.FromMinutes(length);
            timer.SetMode(lastCountdown);
        }
        RefreshTimer();
    }

    private TimeSpan lastCountdown = TimeSpan.FromMinutes(5);
    private bool completionAnnounced;

    private void StartStopwatchMode(object sender, RoutedEventArgs e) { timer.SetMode(null); RefreshTimer(); }
    private void StartCountdownMode(object sender, RoutedEventArgs e)
    {
        if (timer.Target is null) timer.SetMode(lastCountdown);
        RefreshTimer();
    }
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

        countdownHeader = !countdown ? null : complete ? Loc.T("Zaman · Süre doldu")
            : timer.Running || started ? $"Zaman · {display}" : null;
        if (complete && !completionAnnounced)
        {
            completionAnnounced = true;
            if (preferences.TimerSound && !test) System.Media.SystemSounds.Asterisk.Play();
        }
        else if (!complete) completionAnnounced = false;
        UpdateHeaderText();
        timerRefresh.IsEnabled = IsVisible && timer.Running && (showTimer || countdown && !expanded);
        if (!showTimer) return;

        TimerTime.Text = display;
        TimerTime.FontSize = countdown ? 34 : display.Length > 9 ? 24 : 28;
        TimerToggle.Content = timer.Running ? Loc.T("Duraklat") : started ? Loc.T("Sürdür") : Loc.T("Başlat");
        Ui.SetIcon(TimerToggle, Glyphs.Parse(timer.Running ? Glyphs.Pause : Glyphs.Play));
        Ui.SetFilled(TimerToggle, !timer.Running);
        TimerToggle.IsEnabled = !complete;
        LapButton.Visibility = countdown ? Visibility.Collapsed : Visibility.Visible;
        LapButton.IsEnabled = timer.Running && timer.Laps.Count < TimerState.MaxLaps;
        LapPanel.Visibility = countdown ? Visibility.Collapsed : Visibility.Visible;
        CountdownMeter.Visibility = countdown ? Visibility.Visible : Visibility.Collapsed;
        PresetRow.Visibility = countdown && !timer.Running && !started ? Visibility.Visible : Visibility.Collapsed;
        CountdownMeter.Margin = new Thickness(30, 0, 30, PresetRow.Visibility == Visibility.Visible ? 0 : 12);
        CountdownMode.SetResourceReference(BackgroundProperty, countdown ? "Accent" : "ControlFill");
        CountdownMode.SetResourceReference(ForegroundProperty, countdown ? "AccentInk" : "Ink");
        StopwatchMode.SetResourceReference(BackgroundProperty, countdown ? "ControlFill" : "Accent");
        StopwatchMode.SetResourceReference(ForegroundProperty, countdown ? "Ink" : "AccentInk");
        if (timer.Target is { } target)
            CountdownMeter.Value = Math.Clamp((1 - value.TotalMilliseconds / target.TotalMilliseconds) * 100, 0, 100);

        string status = complete ? Loc.T("Süre doldu") : timer.Running ? Loc.T("Sürüyor") : started ? Loc.T("Duraklatıldı") : Loc.T("Hazır");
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

    private static string FormatStopwatch(TimeSpan time) => time.ToString(time.TotalHours >= 1 ? @"h\:mm\:ss\.fff" : @"mm\:ss\.fff");
}
