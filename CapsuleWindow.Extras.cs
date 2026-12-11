using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace Kiyan;

public partial class CapsuleWindow
{
    private readonly DispatcherTimer lyricTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(300) };
    private DesktopClockWindow? desktopClock;
    private PetWindow? pet;
    private readonly List<TaskbarWindow> taskbars = [];
    private string taskbarScreens = "";
    private IReadOnlyList<LyricLine> lyricLines = [];
    private string? lyricKey;
    private CancellationTokenSource? lyricRequest;
    private double lyricBase;
    private long lyricStamp;
    private bool lyricPlaying;
    private string? currentLyric;

    internal string? CurrentLyric => currentLyric;
    internal int TaskbarCount => taskbars.Count;

    private TaskbarMedia? MediaSnapshot() => hasMedia ? new(TrackTitle.Text, mediaArtwork, isPlaying) : null;
    internal IReadOnlyList<LyricLine> LyricLines => lyricLines;
    internal bool PetVisible => pet?.IsVisible == true;
    internal bool DesktopClockVisible => desktopClock?.IsVisible == true;

    private void InitializeExtras()
    {
        lyricTimer.Tick += (_, _) => UpdateLyric();
        Loaded += (_, _) => ApplyExtras();
        Closed += (_, _) =>
        {
            lyricTimer.Stop();
            lyricRequest?.Cancel();
            desktopClock?.Close();
            pet?.Close();
            foreach (var bar in taskbars.ToArray()) bar.Close();
        };
    }

    private WelcomeWindow? welcome;

    private void ApplyExtras()
    {
        if (closing || !IsLoaded) return;
        if (!preferences.WelcomeShown && !IsDemo && welcome is null)
        {
            welcome = new WelcomeWindow(() => SetPreferences(preferences with { WelcomeShown = true }),
                () => { SetPreferences(preferences with { WelcomeShown = true }); OpenSettings("about"); });
            welcome.Closed += (_, _) => welcome = null;
            welcome.Show();
        }
        // Masaüstü saati
        if (preferences.DesktopClock && !test)
        {
            if (desktopClock is null)
            {
                desktopClock = new DesktopClockWindow(new SettingsHost(this), wallClock);
                desktopClock.Closed += (_, _) => desktopClock = null;
                desktopClock.Show();
            }
            else desktopClock.Apply();
        }
        else desktopClock?.Close();

        // Özel görev çubuğu
        var screens = !preferences.Taskbar || test ? [] : preferences.TaskbarAllScreens
            ? System.Windows.Forms.Screen.AllScreens : new[] { System.Windows.Forms.Screen.PrimaryScreen! };
        string wanted = string.Join("|", screens.Select(screen => screen.DeviceName));
        if (wanted != taskbarScreens)
        {
            foreach (var bar in taskbars.ToArray()) bar.Close();
            taskbars.Clear();
            taskbarScreens = wanted;
            foreach (var screen in screens)
            {
                var bar = new TaskbarWindow(new SettingsHost(this), screen, MediaSnapshot,
                    () => Dispatcher.BeginInvoke(new Action(async () => await ChangeAsync(() => media.SendAsync(MediaAction.Toggle)))));
                taskbars.Add(bar);
                bar.Show();
            }
        }
        else foreach (var bar in taskbars) bar.Apply();

        // Sanal arkadaş
        if (preferences.Pet != PetKind.None)
        {
            pet ??= new PetWindow();
            pet.Kind = preferences.Pet;
        }
        else if (pet is not null) { pet.Close(); pet = null; }
        PlaceCompanions();

        // Şarkı sözleri
        LyricText.Visibility = preferences.Lyrics || RadarMessage is not null ? Visibility.Visible : Visibility.Collapsed;
        // Geniş adada radar "⋯" menüsünde; düğme yalnız kart düzeninde görünür.
        RadarButton.Visibility = preferences.MusicRadarOn && !wideMediaApplied ? Visibility.Visible : Visibility.Collapsed;
        if (!preferences.Lyrics) ClearLyrics();
        lyricTimer.IsEnabled = preferences.Lyrics && lyricLines.Count > 0;
        UpdateHeaderText();
    }

    /// <summary>Evcil hayvanı adanın kenarına yerleştirir; ince çizgi, yan kenar, açık panel ve tam ekranda gizler.</summary>
    private void PlaceCompanions()
    {
        if (pet is null) return;
        bool eligible = !test && IsVisible && !expanded && !ThinNow && noticeText is null
            && preferences.Edge is DockEdge.Top or DockEdge.Bottom && handle != IntPtr.Zero;
        if (!eligible) { if (pet.IsVisible) pet.Hide(); return; }
        if (!Native.WindowBounds(handle, out var bounds)) return;
        if (!pet.IsVisible) pet.Show();
        pet.Follow(bounds, preferences.Edge == DockEdge.Top, Native.DpiScale(handle));
    }

    private void ClearLyrics()
    {
        if (lyricKey is null && lyricLines.Count == 0 && currentLyric is null && lyricRequest is null) return;
        lyricRequest?.Cancel();
        lyricRequest = null;
        lyricTimer.Stop();
        lyricKey = null;
        lyricLines = [];
        currentLyric = null;
        LyricText.ToolTip = null;
        if (RadarMessage is null) LyricText.Text = "";
        TrackDetail.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, "MutedInk");
        UpdateHeaderText();
    }

    private void TrackLyrics(Track track)
    {
        lyricBase = track.Position;
        lyricStamp = Environment.TickCount64;
        lyricPlaying = track.Playing;
        if (track.Sources == 0 || !preferences.Lyrics)
        {
            ClearLyrics();
            return;
        }
        if (IsDemo) { UpdateLyric(); return; }
        // Track.Detail çevrilmemiş ham değerdir; Loc.T ile karşılaştırmak İngilizcede yer tutucuyu sanatçı sanıyordu.
        string artist = track.Detail == TrackChange.NoArtistDetail ? "" : track.Detail;
        string key = artist + "\n" + track.Title;
        if (key == lyricKey) { UpdateLyric(); return; }
        lyricKey = key;
        lyricLines = [];
        currentLyric = null;
        LyricText.Text = "";
        lyricRequest?.Cancel();
        if (artist.Length == 0) { lyricTimer.IsEnabled = false; return; }
        var request = lyricRequest = new CancellationTokenSource();
        _ = LoadLyricsAsync(artist, track.Title, track.Duration, key, request.Token);
    }

    private async System.Threading.Tasks.Task LoadLyricsAsync(string artist, string title, double duration, string key, CancellationToken cancel)
    {
        try
        {
            var lines = await Lyrics.FindAsync(artist, title, duration, cancel);
            if (cancel.IsCancellationRequested || key != lyricKey) return;
            lyricLines = lines;
            LyricText.ToolTip = lines.Count == 0 ? Loc.T("Bu parça için senkron söz bulunamadı") : Loc.T("Senkron sözler · LRCLIB");
            lyricTimer.IsEnabled = preferences.Lyrics && lines.Count > 0;
            UpdateLyric();
        }
        catch (OperationCanceledException) { }
    }

    internal void UpdateLyric()
    {
        if (lyricLines.Count == 0)
        {
            if (currentLyric is null) return;
            currentLyric = null;
            LyricText.Text = "";
            UpdateHeaderText();
            return;
        }
        double position = lyricBase + (lyricPlaying ? (Environment.TickCount64 - lyricStamp) / 1000.0 : 0);
        string? line = Lyrics.At(lyricLines, position);
        if (line == currentLyric && !(preferences.LyricsExpanded && expanded)) return;
        currentLyric = line;
        if (preferences.LyricsExpanded && expanded)
        {
            // Genişletilmiş adada akan söz: sanatçı satırında o anki satır (vurgulu), ortada sıradaki satır (soluk).
            TrackDetail.Text = line ?? "";
            TrackDetail.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, "Accent");
            if (RadarMessage is null) LyricText.Text = Lyrics.Next(lyricLines, position) ?? "";
            LyricText.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, "MutedInk");
            return;
        }
        TrackDetail.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, "MutedInk");
        LyricText.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, "Accent");
        if (RadarMessage is null) LyricText.Text = line ?? "";
        if (preferences.LyricsCompact && !expanded) UpdateHeaderText();
    }

    /// <summary>Öz test için: söz satırlarını doğrudan yükler.</summary>
    internal void UseLyrics(IReadOnlyList<LyricLine> lines, double position, bool playing)
    {
        lyricLines = lines;
        lyricBase = position;
        lyricStamp = Environment.TickCount64;
        lyricPlaying = playing;
        currentLyric = null;
        UpdateLyric();
    }
}
