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
    private bool showLapDurations;

    private void ToggleLapView(object sender, RoutedEventArgs e)
    {
        showLapDurations = !showLapDurations;
        LapView.Content = Loc.T(showLapDurations ? "Tur süresi" : "Toplam");
        RefreshLapRows();
    }

    private void RefreshLapRows()
    {
        LapHistory.ItemsSource = timer.Laps.Select((time, index) =>
        {
            var value = showLapDurations && index > 0 ? time - timer.Laps[index - 1] : time;
            return $"{Loc.T("Tur")} {index + 1}  ·  {FormatStopwatch(value)}";
        }).ToArray();
    }

    private void Preset(object sender, RoutedEventArgs e)
    {
        pomodoro = 0;
        if (sender is Button { Tag: string minutes } && int.TryParse(minutes, out var length))
        {
            lastCountdown = TimeSpan.FromMinutes(length);
            timer.SetMode(lastCountdown);
        }
        RefreshTimer();
    }

    private TimeSpan lastCountdown = TimeSpan.FromMinutes(5);
    private bool completionAnnounced;

    private void StartStopwatchMode(object sender, RoutedEventArgs e)
    {
        if (timer.Target is null) return;
        pomodoro = 0;
        timer.SetMode(null);
        RefreshTimer();
    }

    private void StartCountdownMode(object sender, RoutedEventArgs e)
    {
        if (timer.Target is null) timer.SetMode(lastCountdown);
        RefreshTimer();
    }
    private void ResetTimer(object sender, RoutedEventArgs e) { pomodoro = 0; timer.Reset(); RefreshTimer(); }

    // Pomodoro: 0 kapalı; tek sayılar odak, çift sayılar mola. 8. adım (4 odak sonrası) uzun mola.
    private int pomodoro;
    internal int PomodoroStep => pomodoro;
    internal bool PomodoroBreak => pomodoro > 0 && pomodoro % 2 == 0;

    private void StartPomodoro(object sender, RoutedEventArgs e) => BeginPomodoroStep(1);

    internal void BeginPomodoroStep(int step)
    {
        pomodoro = step;
        var length = step % 2 == 1 ? TimeSpan.FromMinutes(25) : step % 8 == 0 ? TimeSpan.FromMinutes(15) : TimeSpan.FromMinutes(5);
        lastCountdown = length;
        timer.SetMode(length);
        timer.Toggle();
        RefreshTimer();
    }

    /// <summary>Bir pomodoro adımı bitince sıradakine geçer ve bildirir.</summary>
    private void AdvancePomodoro()
    {
        // Kuyruktaki geçişten önce kullanıcı sıfırlamış veya başka bir sayaç seçmiş olabilir.
        if (closing || pomodoro == 0 || timer.Running || timer.Display != TimeSpan.Zero) return;
        int next = pomodoro + 1;
        bool rest = next % 2 == 0;
        if (IsVisible && !expanded) ShowNotice(Glyphs.Timer, rest ? (next % 8 == 0 ? Loc.T("Uzun mola · 15 dk") : Loc.T("Mola zamanı · 5 dk")) : Loc.T("Odak zamanı · 25 dk"), milliseconds: 4000);
        BeginPomodoroStep(next);
    }
    private void ToggleTimer(object sender, RoutedEventArgs e) { timer.Toggle(); RefreshTimer(); }
    private void ExtendCountdown(object sender, RoutedEventArgs e)
    {
        if (pomodoro != 0) return;
        timer.AddMinute();
        RefreshTimer();
    }

    private void AddLap(object sender, RoutedEventArgs e) { timer.Lap(); RefreshTimer(); }

    internal void RefreshTimer(bool periodic = false)
    {
        timer.Tick();
        var value = timer.Display;
        bool countdown = timer.Target is not null;
        bool showTimer = expanded && TimerPane.IsVisible;
        bool complete = countdown && value == TimeSpan.Zero;
        bool started = timer.Elapsed > TimeSpan.Zero;
        string display = countdown ? FormatTime(Math.Ceiling(value.TotalSeconds)) : FormatStopwatch(value);

        string label = pomodoro == 0 ? Loc.T("Zaman") : PomodoroBreak ? Loc.T("Mola") : Loc.T("Odak");
        string? previousHeader = countdownHeader;
        countdownHeader = !countdown ? null : complete && pomodoro == 0 ? Loc.T("Zaman · Süre doldu")
            : timer.Running || started ? $"{label} · {display}" : null;
        if (complete && !completionAnnounced)
        {
            completionAnnounced = true;
            if (preferences.TimerSound && !test) System.Media.SystemSounds.Asterisk.Play();
            if (pomodoro > 0) { Dispatcher.BeginInvoke(new Action(AdvancePomodoro)); return; }
        }
        else if (!complete) completionAnnounced = false;
        if (IsVisible && (!periodic || previousHeader != countdownHeader)) UpdateHeaderText();
        // Tam ekran veya kullanıcı gizlemesi geri sayım ve mola geçişini durdurmaz.
        var interval = TimeSpan.FromMilliseconds(showTimer ? 50 : IsVisible ? 250 : 1000);
        if (timerRefresh.Interval != interval) timerRefresh.Interval = interval;
        timerRefresh.IsEnabled = !closing && timer.Running && (showTimer || countdown);
        if (!showTimer) return;

        if (TimerTime.Text != display) TimerTime.Text = display;
        if (timer.Target is { } target)
            CountdownMeter.Value = Math.Clamp((1 - value.TotalMilliseconds / target.TotalMilliseconds) * 100, 0, 100);
        TimerTime.FontSize = countdown ? 34 : display.Length > 9 ? 24 : 28;
        // Kullanıcı eylemleri ve bitiş tam güncelleme yapar. Ara karelerde yalnız süre ve çubuk değişir.
        if (periodic && timer.Running) return;
        TimerToggle.Content = timer.Running ? Loc.T("Duraklat") : started ? Loc.T("Sürdür") : Loc.T("Başlat");
        Ui.SetIcon(TimerToggle, Glyphs.Parse(timer.Running ? Glyphs.Pause : Glyphs.Play));
        Ui.SetFilled(TimerToggle, !timer.Running);
        TimerToggle.IsEnabled = !complete;
        AddMinuteButton.Visibility = pomodoro == 0 && timer.CanExtend ? Visibility.Visible : Visibility.Collapsed;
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

        string status = complete ? Loc.T("Süre doldu") : timer.Running ? Loc.T("Sürüyor") : started ? Loc.T("Duraklatıldı") : Loc.T("Hazır");
        if (TimerStatus.Text != status)
        {
            TimerStatus.Text = status;
            UIElementAutomationPeer.FromElement(TimerStatus)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }

        if (displayedLaps == timer.Laps.Count) return;
        displayedLaps = timer.Laps.Count;
        RefreshLapRows();
        LapEmpty.Visibility = displayedLaps == 0 ? Visibility.Visible : Visibility.Collapsed;
        LapScroll.Visibility = displayedLaps == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (displayedLaps > 0) LapScroll.ScrollToEnd();
    }

    private static string FormatStopwatch(TimeSpan time) => time.Ticks < TimeSpan.TicksPerHour
        ? time.ToString(@"mm\:ss\.fff")
        : $"{time.Ticks / TimeSpan.TicksPerHour}:{time.Minutes:00}:{time.Seconds:00}.{time.Milliseconds:000}";
}
