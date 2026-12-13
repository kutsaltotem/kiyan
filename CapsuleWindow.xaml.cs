using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Screen = System.Windows.Forms.Screen;

namespace Kiyan;

public partial class CapsuleWindow : Window
{
    private readonly IMedia media;
    private readonly Func<DateTimeOffset> wallClock;
    private readonly IAudioOutput audio;
    private readonly IAudioPeak audioPeak;
    private readonly DispatcherTimer peakTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(90) };
    private readonly Func<bool> animationsEnabled;
    private readonly Func<ShortcutKind, string?> pickShortcut;
    private readonly Action<string> startShortcut;
    private readonly string?[] shortcutPaths = new string?[Shortcuts.Count];
    private readonly DispatcherTimer audioTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly TimerState timer;
    private readonly DispatcherTimer timerRefresh = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(50) };
    private readonly bool test;
    private readonly Func<Screen, bool> fullscreen;
    private readonly DispatcherTimer placementTimer = new() { Interval = TimeSpan.FromMilliseconds(350) };
    private readonly DispatcherTimer pointerTimer = new(DispatcherPriority.Background);
    private readonly EdgeHover edgeHover = new();
    private readonly MouseShake mouseShake = new();
    private readonly OverlayHotkey visibilityHotkey;
    private readonly (Button Tab, FrameworkElement Pane)[] workspace;
    private readonly DispatcherTimer mediaTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly DispatcherTimer popupTimer = new() { Interval = TimeSpan.FromSeconds(3.5) };
    private SettingsWindow? settingsWindow;
    private int openMenus;
    private readonly System.Collections.Generic.HashSet<ContextMenu> visibleMenus = new();
    private bool seenInside;
    private long? leftPanelAt;
    private bool autoPopup;
    private long lastPopup = long.MinValue / 2;
    private double trackDuration;
    private bool showTotalDuration;
    private int trackSources;
    private OverlayPreferences preferences = new();
    private IntPtr handle;
    private bool expanded;
    private bool pinned;
    private bool hiddenByGesture;
    private bool closing;
    private string? shakeDisplay;
    private bool reading;
    private bool sending;

    internal CapsuleWindow(IMedia media, bool test = false, TimerState? timer = null, IAudioOutput? audio = null,
        Func<ShortcutKind, string?>? pickShortcut = null, Action<string>? startShortcut = null,
        IClipboard? clipboard = null, ClipboardShelf? shelf = null, Func<bool>? animationsEnabled = null,
        IAudioPeak? audioPeak = null, Func<DateTimeOffset>? wallClock = null, Func<Screen, bool>? fullscreen = null)
    {
        this.media = media;
        this.wallClock = wallClock ?? (() => DateTimeOffset.Now);
        visibilityHotkey = new(CanUseVisibilityHotkey, ToggleOverlayVisibility);
        this.animationsEnabled = animationsEnabled ?? (() => SystemParameters.ClientAreaAnimation);
        bool simulated = test || media is DemoMedia;
        this.audioPeak = audioPeak ?? (simulated ? new DemoAudioPeak() : new WindowsAudioPeak());
        this.clipboard = clipboard ?? (simulated ? new DemoClipboard() : new WindowsClipboard());
        this.shelf = shelf ?? new ClipboardShelf(simulated ? null : ClipboardShelf.LocalPath);
        this.pickShortcut = pickShortcut ?? (simulated ? _ => null : Shortcuts.Pick);
        this.startShortcut = startShortcut ?? (simulated ? _ => { } : Shortcuts.Start);
        this.audio = audio ?? (test || media is DemoMedia ? new DemoAudio() : new WindowsAudio());
        this.timer = timer ?? new TimerState();
        if (this.timer.Target is null && this.timer.Elapsed == TimeSpan.Zero) this.timer.SetMode(TimeSpan.FromMinutes(5));
        this.test = test;
        this.fullscreen = fullscreen ?? (screen => !test && Native.HasFullscreen(handle, screen));
        if (!test && media is not DemoMedia) Loc.Language = OverlayPreferences.Load().Language;
        InitializeComponent();
        Loc.Apply(this);
        Header.PointerOverBlank = () => EmptyHeaderSpace.IsMouseOver || ThinHeader.IsVisible && !LineMark.IsMouseOver;
        Header.LayoutToggle = () => SetPreferences(preferences with { ThinLine = !preferences.ThinLine });
        Timeline.CommitValue = async () => await CommitSeekAsync();
        AudioSlider.CommitValue = CommitVolume;
        workspace = [(MediaTab, MediaPane), (TimerTab, TimerPane), (ClipboardTab, ClipboardPane),
            (ShortcutsTab, ShortcutsPane)];
        InitializeWorkspaceTabs();
        InitializeClipChips();
        InitializeNotices();
        InitializeExtras();
        InitializeRadar();
        InitializeTray();
        InitializeTicker();
        InitializeScreenshots();
        InitializePrivacy();
        InitializeSignals();
        InitializeLiveSources();
        InitializeRemoteSources();
        InitializeNvidiaLog();
        InitializeDevices();
        InitializeDownloads();
        InitializeBarBridge();
        SelectPane(MediaPane);
        if (test) { Left = -20000; Top = -20000; }
        else if (!simulated) preferences = OverlayPreferences.Load();
        visibilityHotkey.Configure(preferences.HotkeyModifiers, preferences.HotkeyKey);
        if (!simulated && preferences.ShortcutPaths is { } saved)
            for (int i = 0; i < Math.Min(saved.Length, shortcutPaths.Length); i++)
                if (saved[i] is { } path && Shortcuts.IsAllowed(path)) shortcutPaths[i] = path;
        this.shelf.MaxItems = preferences.ClipLimit;
        this.shelf.RetentionDays = preferences.ClipRetention;
        if (!simulated) WindowsClipboard.Exclusions = preferences.ClipExclusions.Split(',', StringSplitOptions.RemoveEmptyEntries);
        ApplyPalette(preferences.Colors);
        ApplyTabAppearance();
        ApplySeekStyle();
        RefreshShortcuts();
        var layout = ApplyLayout();
        AutomationProperties.SetItemStatus(Header, "Daraltıldı");
        Width = layout.Width;
        Height = layout.Height;
        SourceInitialized += (_, _) =>
        {
            handle = new WindowInteropHelper(this).Handle;
            Native.AllowActivation(handle, false);
            ComponentDispatcher.ThreadPreprocessMessage += ReadHorizontalWheel;
            PlaceAndCheck();
        };
        Loaded += async (_, _) =>
        {
            if (!test) { placementTimer.Start(); mediaTimer.Start(); UpdatePointerTimer(); }
            UpdateVisibilityHotkey();
            UpdateCapture();
            await RefreshAsync();
        };
        SizeChanged += (_, _) => PlaceAndCheck();
        IsVisibleChanged += (_, _) =>
        {
            if (!IsVisible)
            {
                // WPF açılır menüleri ve ayna ayrı pencerelerdir. Gizli kamerayı açık bırakma.
                foreach (var menu in visibleMenus.ToArray()) menu.IsOpen = false;
                mirror?.Close();
                ResetNotice();
                DropStatus.Visibility = Visibility.Collapsed;
            }
            horizontalScroll.Reset();
            if (IsLoaded && !closing) UpdatePointerTimer();
            UpdatePeakMeter();
            RefreshTimer();
        };
        SystemParameters.StaticPropertyChanged += AccessibilitySettingsChanged;
        Deactivated += (_, _) => EndKeyboardMode();
        Closing += (_, _) => { closing = true; visibilityHotkey.Dispose(); settingsWindow?.Close(); };
        Closed += (_, _) =>
        {
            ComponentDispatcher.ThreadPreprocessMessage -= ReadHorizontalWheel;
            SystemParameters.StaticPropertyChanged -= AccessibilitySettingsChanged;
            StopWatchingWindowsColors();
            layoutCheck.Stop();
            placementTimer.Stop(); pointerTimer.Stop(); mediaTimer.Stop(); timerRefresh.Stop(); audioTimer.Stop(); clipTimer.Stop();
            popupTimer.Stop();
            peakTimer.Stop();
            this.audioPeak.Dispose();
        };
        audioTimer.Tick += (_, _) => RefreshAudio();
        peakTimer.Tick += (_, _) => RefreshPeak();
        timerRefresh.Tick += (_, _) => RefreshTimer(periodic: true);
        layoutCheck.Tick += (_, _) =>
        {
            layoutCheck.Stop();
            if (closing || !IsVisible) return;
            ReturnFromBar();
            EnsureLayoutSize();
            SyncWindowSize();
        };
        placementTimer.Tick += (_, _) => { UpdateVisibilityHotkey(); SyncTaskbars(); PlaceAndCheck(); };
        pointerTimer.Tick += (_, _) => CheckPointer();
        clipTimer.Tick += (_, _) => PollClipboard();
        mediaTimer.Tick += async (_, _) => await RefreshAsync();
        popupTimer.Tick += (_, _) => FinishPopup();
    }

    internal async Task RefreshAsync()
    {
        if (reading) return;
        reading = true;
        try
        {
            Track track;
            try { track = await media.ReadAsync(); }
            catch (Exception error) when (error is InvalidOperationException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException
                or TimeoutException or OperationCanceledException)
            {
                track = new("Oturum bekleniyor", "Windows medya oturumu tekrar denenecek");
            }
            bool notify = TrackChange.ShouldNotify(lastTrack, track);
            if (lastTrack?.SessionId != track.SessionId || lastTrack.App != track.App || lastTrack.Title != track.Title || lastTrack.Detail != track.Detail || !track.CanSeek)
                Timeline.CancelAdjustment();
            lastTrack = track;
            playbackClock = new(track.Position, Environment.TickCount64, PlaybackClock.EffectiveRate(track.Playing, track.PlaybackRate));
            UpdateMediaAppearance(track);
            TrackTitle.Text = Loc.T(track.Title);
            TrackDetail.Text = Loc.T(track.Detail);
            // Dynamic Edge gibi: oturum varken önceki/sonraki her zaman denenebilir; oynatıcı reddederse bilgi satırı söyler.
            Previous.IsEnabled = track.CanPrevious || track.Sources > 0;
            Play.IsEnabled = track.CanToggle;
            Next.IsEnabled = track.CanNext || track.Sources > 0;
            Stop.IsEnabled = track.CanStop;
            OpenPlayer.IsEnabled = track.CanOpenSource;
            SetPlayVisual(track.Playing);
            PlayingBolt.Visibility = track.Playing ? Visibility.Visible : Visibility.Collapsed;
            trackSources = track.Sources;
            // Rozet soluk görünmez (Dynamic Edge gibi) ama yalnız birden fazla oturum varken tıklanabilir görünür.
            Source.IsEnabled = track.Sources > 0;
            Source.Cursor = track.Sources > 1 ? Cursors.Hand : Cursors.Arrow;
            Source.Focusable = track.Sources > 1;
            AutomationProperties.SetHelpText(Source, track.Sources > 1 ? Loc.T("Tıklayınca sonraki medya oturumuna geçer") : "");
            Source.Content = track.Sources == 0 ? Loc.T("Oturum yok") : track.App.Length > 0 ? track.App : Loc.T("Kaynak");
            Source.ToolTip = track.Sources > 1 ? (Loc.Language == UiLanguage.English ? $"{track.Sources} media sessions · click for next" : $"{track.Sources} medya oturumu · tıklayınca sonrakine geç") : Loc.T("Windows medya oturumu");
            if (trackDuration != track.Duration || !track.CanSeek) ResetSeekPreview();
            trackDuration = track.Duration;
            if (!Timeline.IsAdjusting)
            {
                Timeline.Maximum = Math.Max(1, track.Duration);
                Timeline.Value = track.Position;
            }
            Timeline.IsEnabled = track.CanSeek;
            Timeline.Tag = track.Playing;
            UpdateRemaining(Timeline.Value);
            TrackLyrics(track);
            UpdateHeaderText();
            UpdateTicker();
            if (notify) NotifyTrackChange();
            UpdateWideExtras();
        }
        finally { reading = false; }
    }

    private async Task ChangeAsync(Func<Task<bool>> action)
    {
        if (sending || reading) return;
        sending = true;
        try
        {
            bool sent = await action();
            await RefreshAsync();
            if (!sent) TrackDetail.Text = Loc.T("Oynatıcı bu komutu kabul etmedi");
        }
        catch (Exception error) when (error is InvalidOperationException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException
                or TimeoutException or OperationCanceledException)
        {
            TrackDetail.Text = Loc.T("Oynatıcı şu anda yanıt vermiyor");
        }
        finally { sending = false; }
    }

    private async void PreviousTrack(object sender, RoutedEventArgs e) => await ChangeAsync(() => media.SendAsync(MediaAction.Previous));
    private async void TogglePlayback(object sender, RoutedEventArgs e) => await ChangeAsync(() => media.SendAsync(MediaAction.Toggle));
    private async void NextTrack(object sender, RoutedEventArgs e) => await ChangeAsync(() => media.SendAsync(MediaAction.Next));
    private async void StopTrack(object sender, RoutedEventArgs e) => await ChangeAsync(() => media.SendAsync(MediaAction.Stop));
    private async void NextSource(object sender, RoutedEventArgs e)
    {
        if (trackSources > 1) await ChangeAsync(media.NextSourceAsync);
    }

    private void SetPlayVisual(bool playing)
    {
        Play.Content = playing ? Loc.T("Duraklat") : Loc.T("Oynat");
        Ui.SetIcon(Play, Glyphs.Parse(playing ? Glyphs.Pause : Glyphs.Play));
        Ui.SetFilled(Play, true);
        AutomationProperties.SetName(Play, (string)Play.Content);
        UpdatePlayPadding();
    }

    private void UpdatePlayPadding()
    {
        Play.Padding = new Thickness(wideMediaApplied ? 13 : 10);
    }

    internal void AddPlaybackModes(ContextMenu menu)
    {
        if (lastTrack is not { Sources: > 0 } track) return;

        MenuItem Choice(string text, bool selected, Func<Task<bool>> send)
        {
            var item = new MenuItem { Header = Loc.T(text), IsCheckable = true, IsChecked = selected };
            item.Click += async (_, _) =>
            {
                if (lastTrack?.SessionId != track.SessionId || lastTrack.App != track.App) return;
                await ChangeAsync(send);
            };
            return item;
        }

        MenuItem Option(string text, bool selected, MediaAction action) =>
            Choice(text, selected, () => media.SendAsync(action));

        if (track.CanSetRate)
        {
            var speeds = new MenuItem { Header = Loc.T("Oynatma hızı") };
            foreach (double rate in new[] { .5, .75, 1, 1.25, 1.5, 1.75, 2 })
                speeds.Items.Add(Choice($"{rate:0.##}×", Math.Abs(rate - track.PlaybackRate) < .001,
                    () => media.SetRateAsync(rate)));
            menu.Items.Add(speeds);
        }
        if (lyricFailed && preferences.Lyrics && lyricKey is { } failedKey)
        {
            var retry = new MenuItem { Header = Loc.T("Sözleri yeniden yükle") };
            retry.Click += (_, _) =>
            {
                if (!lyricFailed || !preferences.Lyrics || lyricKey != failedKey || lastTrack is null) return;
                ClearLyrics();
                TrackLyrics(lastTrack);
            };
            menu.Items.Add(retry);
        }
        if (track.Shuffle is bool shuffle)
            menu.Items.Add(Option("Karışık çal", shuffle, shuffle ? MediaAction.ShuffleOff : MediaAction.ShuffleOn));
        if (track.Repeat is { } repeat)
        {
            var modes = new MenuItem { Header = Loc.T("Tekrar") };
            modes.Items.Add(Option("Kapalı", repeat == Windows.Media.MediaPlaybackAutoRepeatMode.None, MediaAction.RepeatOff));
            modes.Items.Add(Option("Parçayı tekrarla", repeat == Windows.Media.MediaPlaybackAutoRepeatMode.Track, MediaAction.RepeatTrack));
            modes.Items.Add(Option("Listeyi tekrarla", repeat == Windows.Media.MediaPlaybackAutoRepeatMode.List, MediaAction.RepeatList));
            menu.Items.Add(modes);
        }
    }

    private void PlayContext(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        var menu = TrackMenu(new ContextMenu { PlacementTarget = Play });
        var stop = new MenuItem { Header = Loc.T("Oynatmayı durdur"), IsEnabled = Stop.IsEnabled };
        stop.Click += async (_, _) => await ChangeAsync(() => media.SendAsync(MediaAction.Stop));
        menu.Items.Add(stop);
        AddPlaybackModes(menu);
        AddActivityMenu(menu);
        var source = new MenuItem { Header = Loc.T("Sonraki medya kaynağı"), IsEnabled = trackSources > 1 };
        source.Click += async (_, _) => await ChangeAsync(media.NextSourceAsync);
        menu.Items.Add(source);
        menu.IsOpen = true;
    }

    private void OpenPlayerSource(object sender, RoutedEventArgs e)
    {
        if (!OpenPlayer.IsEnabled || reading || sending) return;
        if (!test && media is not DemoMedia && Screen.AllScreens.Any(screen => Native.HasFullscreen(handle, screen)))
        {
            TrackDetail.Text = Loc.T("Tam ekran kapanınca oynatıcıyı açabilirsin");
            return;
        }
        try
        {
            if (!media.OpenSource()) TrackDetail.Text = Loc.T("Bu oynatıcı Windows uygulama listesinde bulunamadı");
        }
        catch (Exception error) when (error is System.Runtime.InteropServices.COMException
            or InvalidOperationException or UnauthorizedAccessException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            TrackDetail.Text = Loc.T("Windows bu oynatıcıyı açamadı");
        }
    }
    private const string SeekHint = "Tekerlekle 5 saniye ileri / geri sar";
    private long previewSecond = -1;

    private void ResetSeekPreview(object? sender = null, MouseEventArgs? e = null)
    {
        if (previewSecond < 0) return;
        previewSecond = -1;
        Timeline.ToolTip = Loc.T(SeekHint);
    }

    private void PreviewSeekTime(object sender, MouseEventArgs e) => PreviewSeekAt(e.GetPosition(Timeline));

    internal void PreviewSeekAt(Point point)
    {
        if (!Timeline.IsEnabled || trackDuration <= 0 ||
            Timeline.Template.FindName("PART_Track", Timeline) is not System.Windows.Controls.Primitives.Track track) return;
        double value = track.ValueFromPoint(Timeline.TranslatePoint(point, track));
        if (!double.IsFinite(value)) return;
        long second = (long)Math.Clamp(value, 0, trackDuration);
        if (previewSecond == second) return;
        previewSecond = second;
        Timeline.ToolTip = $"{FormatTime(second)} · {Loc.T(SeekHint)}";
    }

    private async void SeekByMouse(object sender, MouseButtonEventArgs e) => await CommitSeekAsync();
    internal Task CommitSeekAsync() => Timeline.IsEnabled
        ? ChangeAsync(() => media.SeekAsync(Timeline.Value))
        : Task.CompletedTask;

    private void PositionChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (TimeCurrent is not null) TimeCurrent.Text = FormatTime(e.NewValue);
        UpdateRemaining(e.NewValue);
    }

    private void ToggleTimeMode(object sender, RoutedEventArgs e)
    {
        showTotalDuration = !showTotalDuration;
        UpdateRemaining(Timeline.Value);
    }

    private void UpdateRemaining(double position)
    {
        if (TimeTotal is null) return;
        TimeMode.IsEnabled = trackDuration > 0;
        string total = FormatTime(trackDuration);
        string remaining = FormatTime(Math.Max(0, trackDuration - position));
        TimeTotal.Text = trackDuration <= 0 ? "0:00" : showTotalDuration ? total : "-" + remaining;
        string label = Loc.T(showTotalDuration ? "Toplam" : "Kalan süre");
        string action = Loc.T(showTotalDuration ? "Kalan süreyi göster" : "Toplam süreyi göster");
        AutomationProperties.SetName(TimeMode, $"{label} {TimeTotal.Text}");
        AutomationProperties.SetHelpText(TimeMode, TimeMode.IsEnabled ? action : "");
        TimeMode.ToolTip = !TimeMode.IsEnabled ? null : $"{action} · {(showTotalDuration ? remaining : total)}";
    }

    internal static string FormatTime(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds < 0) return "0:00";
        long total = (long)Math.Min(seconds, TimeSpan.MaxValue.TotalSeconds);
        return total >= 3600 ? $"{total / 3600}:{total / 60 % 60:00}:{total % 60:00}" : $"{total / 60}:{total % 60:00}";
    }

    private void ShowMedia(object sender, RoutedEventArgs e) => SelectPane(MediaPane);
    private void ShowTimer(object sender, RoutedEventArgs e) => SelectPane(TimerPane);
    private void ShowShortcuts(object sender, RoutedEventArgs e) => SelectPane(ShortcutsPane);

    private void ShowAudio(object sender, RoutedEventArgs e)
    {
        if (!MediaPane.IsVisible || sender == AudioTab) SelectPane(MediaPane);
        bool open = sender == AudioTab || AudioPane.Visibility != Visibility.Visible;
        AudioPane.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        VolumeButton.SetResourceReference(BackgroundProperty, open ? "Selected" : "ControlFill");
        audioTimer.IsEnabled = expanded && open;
        if (open) RefreshMicButton();
        if (open) RefreshAudio();
    }

    private void AudioPaneLeave(object sender, MouseEventArgs e)
    {
        // Çıkış / karıştırıcı menüsü açıkken fare menüye geçer; paneli kapatma.
        if (AudioSlider.IsMouseCaptureWithin || VolumeButton.IsMouseOver || openMenus > 0) return;
        AudioPane.Visibility = Visibility.Collapsed;
        VolumeButton.SetResourceReference(BackgroundProperty, "ControlFill");
        audioTimer.IsEnabled = false;
    }

    private void PreviousTabClick(object sender, RoutedEventArgs e) => CycleWorkspace(-1);
    private void NextTabClick(object sender, RoutedEventArgs e) => CycleWorkspace(1);

    private void TabRowClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource != TabRow && e.OriginalSource != TabStrip) return;
        edgeHover.Reset(waitForExit: true);
        Expand(false);
    }

    private void SelectPane(FrameworkElement pane)
    {
        foreach (var (tab, content) in workspace)
        {
            bool selected = content == pane;
            content.Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
            if (selected) tab.SetResourceReference(BackgroundProperty, "Accent");
            else tab.Background = Brushes.Transparent;
            tab.SetResourceReference(ForegroundProperty, selected ? "AccentInk" : "MutedInk");
            AutomationProperties.SetItemStatus(tab, selected ? Loc.T("Seçili") : "");
        }
        AudioPane.Visibility = Visibility.Collapsed;
        VolumeButton.SetResourceReference(BackgroundProperty, "ControlFill");
        audioTimer.IsEnabled = false;
        UpdatePeakMeter();
        RefreshTimer();
        if (pane == ShortcutsPane) RefreshShortcuts();
        if (pane == ClipboardPane) LoadClips();
        if (IsInitialized) ResizeForPane();
    }

    private void RefreshShortcuts()
    {
        int slots = Math.Clamp(preferences.LaunchSlots, 1, Shortcuts.Count);
        bool compact = slots > 5;
        var rows = shortcutPaths.Take(slots).Select((path, index) => new ShortcutRow(index, compact,
            path is null ? Loc.Language == UiLanguage.English ? $"Shortcut {index + 1} · empty" : $"Kısayol {index + 1} · boş" : Shortcuts.Label(path), path is not null,
            path is null ? null : AppIcons.For(path),
            path is null || Directory.Exists(path) ? Glyphs.Parse(Glyphs.Folder) : null)).ToArray();
        ShortcutList.ItemsSource = rows;
        QuickLaunch.ItemsSource = rows.Where(row => row.Configured).ToArray();
        settingsWindow?.Refresh();
    }

    private void OpenShortcut(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int index }) LaunchShortcut(index);
    }

    private void LaunchShortcut(int index)
    {
        if (shortcutPaths[index] is { } path)
        {
            string? problem = Shortcuts.Launch(path, startShortcut) is { } message ? Loc.T(message) : null;
            ShortcutStatus.Text = problem ?? "";
            if (problem is not null && MediaPane.IsVisible) TrackDetail.Text = problem;
        }
    }

    private void EditShortcut(object sender, RoutedEventArgs e)
    {
        edgeHover.Reset(waitForExit: true);
        var button = (Button)sender;
        int index = (int)button.Tag;
        var menu = TrackMenu(new ContextMenu { PlacementTarget = button });
        // Hızlı seçim: kurulu popüler uygulamalar tek tıkla (dosya gezmeden).
        var quick = new MenuItem { Header = Loc.T("Hızlı seçim") };
        foreach (var (name, path) in Shortcuts.Popular())
        {
            var item = new MenuItem { Header = Loc.T(name) };
            if (AppIcons.For(path) is { } icon) item.Icon = new Image { Source = icon, Width = 16, Height = 16 };
            item.Click += (_, _) => { menu.IsOpen = false; UpdateShortcut(index, path); };
            quick.Items.Add(item);
        }
        if (quick.Items.Count > 0) { menu.Items.Add(quick); menu.Items.Add(new Separator()); }
        Add("Uygulama seç…", () => AssignShortcut(index, ShortcutKind.Application));
        Add("Klasör seç…", () => AssignShortcut(index, ShortcutKind.Folder));
        if (shortcutPaths[index] is not null)
        {
            if (ShortcutDestinations(index) is { } destinations) menu.Items.Add(destinations);
            Add("Kısayolu kaldır", () => UpdateShortcut(index, null));
        }
        button.ContextMenu = menu;
        menu.IsOpen = true;

        void Add(string label, Action select)
        {
            var item = new MenuItem { Header = Loc.T(label) };
            item.Click += (_, _) => { menu.IsOpen = false; Dispatcher.BeginInvoke(select); };
            menu.Items.Add(item);
        }
    }

    internal MenuItem? ShortcutDestinations(int index)
    {
        if (ShortcutList.Items.Count < 2 || shortcutPaths[index] is not { } source) return null;
        var menu = new MenuItem { Header = Loc.T("Taşı veya yer değiştir") };
        foreach (ShortcutRow row in ShortcutList.Items)
        {
            int target = row.Index;
            if (target == index) continue;
            string? previous = shortcutPaths[target];
            string action = previous is null ? Loc.T("Boş yuvaya taşı") : Loc.T("Yer değiştir");
            string label = previous is null ? $"{target + 1} · {action}" : $"{target + 1} · {action} · {row.Label}";
            var item = new MenuItem { Header = label.Replace("_", "__") };
            AutomationProperties.SetName(item, label);
            item.Click += (_, _) =>
            {
                if (index >= ShortcutList.Items.Count || target >= ShortcutList.Items.Count
                    || shortcutPaths[index] != source || shortcutPaths[target] != previous) return;
                var updated = (string?[])shortcutPaths.Clone();
                (updated[index], updated[target]) = (previous, source);
                SaveShortcuts(updated);
            };
            menu.Items.Add(item);
        }
        return menu;
    }

    internal void AssignShortcut(int index, ShortcutKind kind)
    {
        // Dosya seçme penceresi açıkken imleç panelden çıkar; otomatik geri çekilme paneli (ve seçimi) kapatmasın.
        string? path;
        openMenus++;
        try { path = pickShortcut(kind); }
        finally { openMenus--; leftPanelAt = null; }
        if (path is null) return;
        if (!Shortcuts.Exists(path, kind))
        {
            ShortcutStatus.Text = Loc.T("Yerel bir uygulama, Windows kısayolu veya klasör seç.");
            return;
        }
        UpdateShortcut(index, path);
    }

    internal void UpdateShortcut(int index, string? path)
    {
        string?[] updated = (string?[])shortcutPaths.Clone();
        updated[index] = path;
        SaveShortcuts(updated);
    }

    private void SaveShortcuts(string?[] updated)
    {
        try
        {
            var value = preferences with { ShortcutPaths = updated };
            if (!test && media is not DemoMedia) value.Save();
            preferences = value;
            updated.CopyTo(shortcutPaths, 0);
            ShortcutStatus.Text = "";
            RefreshShortcuts();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            ShortcutStatus.Text = Loc.T("Kısayol kaydedilemedi.");
        }
    }

    private void EditShortcutContext(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        EditShortcut(sender, e);
    }

    internal sealed record ShortcutRow(int Index, bool Compact, string Label, bool Configured, ImageSource? Icon = null, Geometry? Glyph = null)
    {
        public string Accelerator => Configured ? $"Ctrl+{(Index + 1) % 10}" : "";
        public string LaunchHint => $"{Label} · {Accelerator}";
        public double Tile => Compact ? 40 : 48;
        public double Cell => Compact ? 42 : 50;
        public Thickness TilePadding => new(Compact ? 12 : 15);
        public string EditLabel => Configured ? Loc.T("Düzenle") : Loc.T("Seç…");
        public string EditName => Loc.Language == UiLanguage.English
            ? $"{(Configured ? "Edit" : "Choose")} shortcut {Index + 1}"
            : $"{Index + 1}. kısayolu {(Configured ? "düzenle" : "seç")}";
        public Visibility OpenVisibility => Configured ? Visibility.Visible : Visibility.Hidden;
        public double EditSize => Configured ? 18 : Tile;
        public Thickness EditPadding => new(Configured ? 4.5 : Compact ? 13 : 16);
        public HorizontalAlignment EditAlignment => Configured ? HorizontalAlignment.Right : HorizontalAlignment.Center;
        public VerticalAlignment EditVerticalAlignment => Configured ? VerticalAlignment.Bottom : VerticalAlignment.Center;
        public Geometry EditGlyph => Glyphs.Parse(Configured ? Glyphs.Edit : Glyphs.Plus);
    }

    private void RefreshAudio()
    {
        try
        {
            var state = audio.Read();
            if (!AudioSlider.IsAdjusting) AudioSlider.Value = state.Percent;
            if (!AudioSlider.IsAdjusting) AudioLevel.Text = $"%{state.Percent}";
            Mute.Content = state.Muted ? Loc.T("Sesi aç") : Loc.T("Sessize al");
            Ui.SetIcon(Mute, Glyphs.Parse(state.Muted ? Glyphs.Muted : Glyphs.Speaker));
            Ui.SetIcon(VolumeButton, Glyphs.Parse(state.Muted ? Glyphs.Muted : Glyphs.Speaker));
            Mute.IsEnabled = AudioSlider.IsEnabled = true;
        }
        catch (Exception error) when (error is System.Runtime.InteropServices.COMException or InvalidOperationException or UnauthorizedAccessException)
        {
            AudioLevel.Text = Loc.T("Ses aygıtı yok");
            Mute.IsEnabled = AudioSlider.IsEnabled = false;
        }
    }

    private void UpdatePeakMeter()
    {
        bool visible = IsVisible && expanded && MediaPane.Visibility == Visibility.Visible;
        if (peakTimer.IsEnabled == visible) return;
        peakTimer.IsEnabled = visible;
        if (visible) RefreshPeak();
        else
        {
            audioPeak.Dispose();
            PeakMeter.Value = 0;
        }
    }

    internal void RefreshPeak()
    {
        double? peak = audioPeak.Read();
        PeakLabel.Text = peak is null ? Loc.T("Çıkış algılanmadı") : Loc.T("Çıkış sinyali");
        PeakMeter.Value = peak is { } value ? Math.Round(value * 100) : 0;
        PeakMeter.Visibility = peak is null ? Visibility.Hidden : Visibility.Visible;
    }

    private void ChangeAudio(Action change)
    {
        SuppressVolumeNotice();
        try { change(); }
        catch (Exception error) when (error is System.Runtime.InteropServices.COMException or InvalidOperationException or UnauthorizedAccessException)
        {
            AudioLevel.Text = Loc.T("Ses aygıtına ulaşılamadı");
            return;
        }
        RefreshAudio();
    }

    internal void CommitVolume() => ChangeAudio(() => audio.SetLevel((int)Math.Round(AudioSlider.Value)));
    private void SetVolumeByMouse(object sender, MouseButtonEventArgs e) => CommitVolume();
    private void VolumePreview(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (AudioLevel is not null) AudioLevel.Text = $"%{Math.Round(e.NewValue)}";
    }

    private void ToggleMute(object sender, RoutedEventArgs e) => ChangeAudio(() => audio.SetMute(!audio.Read().Muted));

    private void AudioWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Delta == 0) return;
        e.Handled = true;
        AdjustVolume(Math.Sign(e.Delta) * 2);
        if (sender == VolumeButton && AudioPane.Visibility != Visibility.Visible) ShowAudio(VolumeButton, e);
    }

    internal void AdjustVolume(int delta) => ChangeAudio(() => audio.SetLevel(audio.Read().Percent + delta));

    private void TogglePanel(object sender, RoutedEventArgs e)
    {
        edgeHover.Reset(waitForExit: true);
        // Bildirim görünürken tıklama, bildirimin kendi eylemini de çalıştırır (ör. ekran görüntüsünü rafa al).
        var action = !expanded && noticeText is not null ? noticeAction : null;
        noticeAction = null;
        Expand(!expanded);
        action?.Invoke();
    }

    private void TogglePin(object sender, RoutedEventArgs e) => SetPinned(!pinned);

    private void SetPinned(bool value)
    {
        pinned = value;
        if (value) { autoPopup = false; popupTimer.Stop(); }
        PinPanel.Content = value ? Loc.T("Sabit") : Loc.T("Sabitle");
        PinPanel.ToolTip = value ? Loc.T("Sabitlemeyi kaldır") : Loc.T("Sabitle");
        PinPanel.SetResourceReference(BackgroundProperty, value ? "Accent" : "ControlFill");
        PinPanel.SetResourceReference(ForegroundProperty, value ? "AccentInk" : "Ink");
        AutomationProperties.SetName(PinPanel, value ? Loc.T("Medya panelinin sabitlemesini kaldır") : Loc.T("Medya panelini sabitle"));
        AutomationProperties.SetItemStatus(PinPanel, value ? Loc.T("Sabit") : "");
    }

    private void Expand(bool open)
    {
        if (DiagnoseExpand && !test)
            AppLog.Info($"Expand({open}) ← " + string.Join(" ← ", new System.Diagnostics.StackTrace().GetFrames().Skip(1).Take(4)
                .Select(f => f.GetMethod()?.Name)));
        expanded = open;
        seenInside = false;
        leftPanelAt = null;
        if (!open)
        {
            autoPopup = barOpened = false;
            popupTimer.Stop();
            if (!keyboardMode && handle != IntPtr.Zero) Native.AllowActivation(handle, false);
            if (ClipSearch.Visibility == Visibility.Visible) { ClipSearch.Clear(); ClipSearch.Visibility = Visibility.Collapsed; }
        }
        else ResetNotice();
        Header.Expanded = open;
        horizontalScroll.Reset();
        if (open) Panel.Visibility = Visibility.Visible;
        else if (pinned) SetPinned(false);
        RefreshTimer();
        UpdatePeakMeter();
        audioTimer.IsEnabled = open && AudioPane.Visibility == Visibility.Visible;
        if (audioTimer.IsEnabled) RefreshAudio();
        UpdatePointerTimer();
        var layout = ApplyLayout();
        AutomationProperties.SetItemStatus(Header, open ? Loc.T("Genişletildi") : Loc.T("Daraltıldı"));
        bool stagger = preferences.StaggeredMotion && open;
        // Açılışta hafif yaylı (Dynamic Edge / iOS hissi), kapanışta yumuşak hızlanma.
        IEasingFunction spring = open ? new BackEase { Amplitude = stagger ? .32 : .16, EasingMode = EasingMode.EaseOut }
            : new CubicEase { EasingMode = EasingMode.EaseIn };
        Animate(WidthProperty, layout.Width, stagger ? 360 : 230, easing: spring);
        Animate(HeightProperty, layout.Height, stagger ? 360 : 230, () =>
        {
            if (!expanded) { Panel.Visibility = Visibility.Collapsed; ReturnFromBar(); }
        }, spring);
        if (animationsEnabled())
            Panel.BeginAnimation(OpacityProperty, new DoubleAnimation(open ? 1 : 0, TimeSpan.FromMilliseconds(open ? 180 : 95))
            {
                BeginTime = TimeSpan.FromMilliseconds(stagger ? 150 : 0),
                EasingFunction = new CubicEase { EasingMode = open ? EasingMode.EaseOut : EasingMode.EaseIn }
            });
        else
        {
            Panel.BeginAnimation(OpacityProperty, null);
            Panel.Opacity = open ? 1 : 0;
        }
    }

    private void Animate(DependencyProperty property, double to, int milliseconds, Action? finished = null, IEasingFunction? easing = null)
    {
        if (!animationsEnabled())
        {
            SetCurrentValue(property, to);
            BeginAnimation(property, null);
            finished?.Invoke();
            return;
        }
        // Son geçişten sonra WPF'nin bildirdiği boyutu gerçek sekmeyle bir kez karşılaştır.
        layoutCheck.Stop();
        layoutCheck.Interval = TimeSpan.FromMilliseconds(milliseconds + 350);
        layoutCheck.Start();
        var start = (double)GetValue(property);
        var animation = new DoubleAnimation(start, to, TimeSpan.FromMilliseconds(milliseconds))
        { EasingFunction = easing ?? new CubicEase { EasingMode = EasingMode.EaseOut } };
        // Bitince animasyonu bırakıp değeri kalıcı yap ve gerçek pencere boyutunu eşitle: WPF, pencerenin genişliği ve
        // yüksekliği aynı anda canlandırılınca yükseklik değişikliğini bazen pencereye iletmiyor (yarı açık çentik).
        animation.Completed += (_, _) =>
        {
            BeginAnimation(property, null);
            SetValue(property, to);
            Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(SyncWindowSize));
        };
        if (finished is not null) animation.Completed += (_, _) => finished();
        if (DiagnoseExpand && !test)
        {
            AppLog.Info($"Animate {property.Name} {start:0}→{to:0} {milliseconds}ms (Actual {ActualWidth:0}×{ActualHeight:0})");
            animation.Completed += (_, _) => AppLog.Info($"Bitti {property.Name} → {GetValue(property):0} (Actual {ActualWidth:0}×{ActualHeight:0})");
        }
        BeginAnimation(property, animation, HandoffBehavior.SnapshotAndReplace);
    }

    private string? followedDisplay;

    // Açık panel imleçle dolaşmaz, açıldığı ekranda kalır.
    internal static string? FollowDisplay(bool follow, bool open, string? previous, string? pointer) =>
        !follow ? null : open ? previous : pointer ?? previous;

    private Screen Display()
    {
        string? cursor = preferences.FollowCursor && !expanded && !test && handle != IntPtr.Zero
            && Native.ReadPointer(handle, out var pointer, out _) ? Screen.FromPoint(pointer).DeviceName : null;
        followedDisplay = FollowDisplay(preferences.FollowCursor, expanded, followedDisplay, cursor);
        var screens = Screen.AllScreens;
        return screens.FirstOrDefault(screen => barDisplay is not null && screen.DeviceName == barDisplay)
            ?? screens.FirstOrDefault(screen => screen.DeviceName == followedDisplay)
            ?? screens.FirstOrDefault(screen => screen.DeviceName == preferences.Monitor)
            ?? Screen.PrimaryScreen ?? screens[0];
    }

    internal double UiScale => Math.Clamp(preferences.TextScale, 85, 130) / 100.0;

    private void PlaceAndCheck()
    {
        if (handle == IntPtr.Zero || hiddenByGesture) return;
        var screen = Display();
        if (preferences.HideFullscreen && fullscreen(screen))
        {
            EndKeyboardMode();
            ResetHover();
            if (IsVisible)
            {
                if (expanded && !pinned) Expand(false);
                Hide();
                SnapToLayout();
                // Kapanma animasyonu burada kesilir; şerit için geçilen ekranda takılı kalma.
                if (!expanded) barDisplay = null;
            }
            PlaceCompanions();
            return;
        }
        var work = AvailableWorkArea(screen);
        if (!test) FitWorkspace(work.Width, Native.DpiScale(handle));
        if (!IsVisible && IsLoaded) { SnapToLayout(); Show(); }
        else if (!expanded && !layoutCheck.IsEnabled) EnsureLayoutSize();
        Native.Place(handle, work, ActualWidth > 0 ? ActualWidth : Width,
            ActualHeight > 0 ? ActualHeight : Height, preferences.Edge,
            CurrentLayout().Inset * UiScale, HorizontalOffset, test,
            // Menü ya da seçim/onay penceresi açıkken kapsül yerinde kalır ama onların üstüne çıkmaz.
            raise: openMenus == 0 && Dialogs.Open == 0);
        PlaceCompanions();
    }

    /// <summary>WPF boyut özelliği ile gerçek pencere boyutu ayrıştıysa pencereyi özelliğe göre yeniden boyutlandırır.</summary>
    private void SyncWindowSize()
    {
        // Öz testte de çalışır: test, gerçek uygulamadaki bu güvenlik ağıyla birlikte ölçmeli (GitHub makinesinde de görülüyor).
        if (handle == IntPtr.Zero || HasAnimatedProperties) return;
        if (Math.Abs(ActualWidth - Width) < 1 && Math.Abs(ActualHeight - Height) < 1) return;
        double scale = Native.DpiScale(handle);
        AppLog.Info($"Pencere boyutu eşitlendi: {ActualWidth:0}×{ActualHeight:0} → {Width:0}×{Height:0}");
        Native.Resize(handle, (int)Math.Round(Width * scale), (int)Math.Round(Height * scale));
        PlaceAndCheck();
    }

    private readonly DispatcherTimer layoutCheck = new(DispatcherPriority.Background);
    private static readonly bool DiagnoseExpand = Environment.GetEnvironmentVariable("KIYAN_DIAG") == "1";

    /// <summary>Animasyonları bırakıp pencereyi geçerli düzenin son boyutuna oturtur (gizlenirken / yeniden gösterilirken).</summary>
    private void SnapToLayout()
    {
        var layout = ApplyLayout();
        BeginAnimation(WidthProperty, null);
        BeginAnimation(HeightProperty, null);
        Width = layout.Width;
        Height = layout.Height;
        Panel.BeginAnimation(OpacityProperty, null);
        Panel.Opacity = expanded ? 1 : 0;
        Panel.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
        layoutCheck.Stop();
    }

    /// <summary>
    /// Geçiş bitince açık veya kapalı kapsülü güncel sekmenin hedef boyutuna getir.
    /// </summary>
    private void EnsureLayoutSize()
    {
        var target = CurrentLayout();
        double scale = UiScale;
        if (!HasAnimatedProperties && Math.Abs(ActualWidth - target.Width * scale) <= .5
            && Math.Abs(ActualHeight - target.Height * scale) <= .5 && Panel.IsVisible == expanded) return;
        AppLog.Info($"Kapsül boyutu düzeltildi: {ActualWidth:0}×{ActualHeight:0} (özellik {Width:0}×{Height:0}) → {target.Width * scale:0}×{target.Height * scale:0}");
        SnapToLayout();
    }

    private void ResetHover()
    {
        bool wasOpened = edgeHover.IsOpen;
        edgeHover.Reset(waitForExit: true);
        if (wasOpened && !pinned) Expand(false);
    }

    private void CheckPointer()
    {
        if (handle == IntPtr.Zero) return;
        bool shake = preferences.Shake != ShakeSensitivity.Off && !keyboardMode;
        bool hover = preferences.EdgeTrigger && IsVisible;
        if (IsVisible)
        {
            CheckRetract();
            CheckIdleHide();
        }
        if (!shake && !hover) { mouseShake.Reset(); return; }
        var screen = Display();
        if (Native.HasFullscreen(handle, screen) || !Native.ReadPointer(handle, out var point, out bool overPanel))
        {
            ResetHover();
            mouseShake.Reset();
            return;
        }
        long now = Environment.TickCount64;
        if (shake && !Screen.AllScreens.Any(other => other.DeviceName != screen.DeviceName && Native.HasFullscreen(handle, other))
            && System.Windows.Forms.Control.MouseButtons == System.Windows.Forms.MouseButtons.None)
        {
            string display = Screen.FromPoint(point).DeviceName;
            if (display != shakeDisplay) mouseShake.Reset();
            shakeDisplay = display;
            if (mouseShake.Sample(point, now, preferences.Shake)) { ToggleOverlayVisibility(); return; }
        }
        else mouseShake.Reset();

        if (hover)
        {
            double scale = Native.DpiScale(handle);
            var compact = DockLayout.For(preferences.Edge, preferences.Shape, false, ThinNow);
            int inset = (int)Math.Round(compact.Inset * UiScale * scale);
            UpdateHover(now,
                EdgeHover.InZone(screen.Bounds, AvailableWorkArea(screen), point, preferences.Edge, scale,
                    HorizontalOffset, inset, compact.Width * UiScale, preferences.EdgeZone), overPanel);
        }
    }

    internal static bool NeedsPointer(OverlayPreferences settings, bool visible, bool open, bool popup) =>
        settings.Shake != ShakeSensitivity.Off || visible && (settings.EdgeTrigger || settings.IdleHide
            || open && (settings.AutoRetract || popup));

    private void UpdatePointerTimer()
    {
        bool shake = preferences.Shake != ShakeSensitivity.Off;
        pointerTimer.Interval = TimeSpan.FromMilliseconds(shake ? 50 : 75);
        pointerTimer.IsEnabled = !test && !closing && NeedsPointer(preferences, IsVisible, expanded, autoPopup || barOpened);
        if (!preferences.IdleHide || expanded) SetIdleVisibility(true);
    }

    private ContextMenu TrackMenu(ContextMenu menu)
    {
        ClickWatcher? watch = null;
        menu.Opened += (_, _) =>
        {
            if (!IsVisible || closing) { menu.IsOpen = false; return; }
            if (!visibleMenus.Add(menu)) return;
            openMenus++;
            if (test) return;
            // Kapsül odak almadığından WPF başka uygulamadaki tıklamayı algılamayabilir.
            watch = new ClickWatcher((x, y) => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (menu.IsOpen && !PointerOverMenu(menu, x, y)) menu.IsOpen = false;
            })));
        };
        menu.Closed += (_, _) =>
        {
            watch?.Dispose();
            watch = null;
            if (!visibleMenus.Remove(menu)) return;
            openMenus--;
            leftPanelAt = null;
            if (IsVisible && !closing) PlaceAndCheck();
        };
        return menu;
    }

    /// <summary>İmleç menünün ya da açık alt menülerinin üzerinde mi (ekran koordinatıyla; IsMouseOver popup'ta güvenilmez).</summary>
    private static bool PointerOverMenu(ContextMenu menu, int x, int y)
    {
        return Hit(menu) || IsSubmenuHit(menu);
        bool Hit(FrameworkElement element)
        {
            if (!element.IsVisible || PresentationSource.FromVisual(element) is null) return false;
            var topLeft = element.PointToScreen(new Point(0, 0));
            var bottomRight = element.PointToScreen(new Point(element.ActualWidth, element.ActualHeight));
            return x >= topLeft.X && x <= bottomRight.X && y >= topLeft.Y && y <= bottomRight.Y;
        }
        bool IsSubmenuHit(ItemsControl parent) => parent.Items.OfType<MenuItem>().Any(item => item.IsSubmenuOpen
            && (System.Windows.Controls.Primitives.Popup?)item.Template.FindName("PART_Popup", item) is { Child: FrameworkElement child }
            && (Hit(child) || IsSubmenuHit(item)));
    }

    private static bool IsSubmenuUnderMouse(ItemsControl menu) =>
        menu.Items.OfType<MenuItem>().Any(item => item.IsSubmenuOpen && (item.IsMouseOver || IsSubmenuUnderMouse(item)));

    private void CheckRetract()
    {
        if (!expanded || pinned || keyboardMode || openMenus > 0 || edgeHover.IsOpen) { leftPanelAt = null; return; }
        if (!preferences.AutoRetract && !autoPopup && !barOpened) return;
        if (Mouse.LeftButton == MouseButtonState.Pressed || Timeline.IsMouseCaptureWithin || AudioSlider.IsMouseCaptureWithin) return;
        if (!Native.ReadPointer(handle, out var pointer, out bool over)) return;
        long now = Environment.TickCount64;
        if (over || OverBarStrip(pointer)) { seenInside = true; leftPanelAt = null; if (autoPopup) { autoPopup = false; popupTimer.Stop(); } return; }
        if (!seenInside) return;
        int delay = preferences.HoverResponse switch { EdgeResponse.Fast => 260, EdgeResponse.Deliberate => 800, _ => 450 };
        if (now - (leftPanelAt ??= now) >= delay) Expand(false);
    }

    private void NotifyTrackChange()
    {
        if (!preferences.TrackPopup || test || expanded || hiddenByGesture || !IsVisible) return;
        if (Screen.AllScreens.Any(screen => Native.HasFullscreen(handle, screen))) return;
        long now = Environment.TickCount64;
        if (now - lastPopup < 8000) return;
        lastPopup = now;
        SelectPane(MediaPane);
        Expand(true);
        autoPopup = true;
        UpdatePointerTimer();
        popupTimer.Stop();
        popupTimer.Start();
    }

    private void FinishPopup()
    {
        popupTimer.Stop();
        if (!autoPopup) return;
        autoPopup = false;
        if (expanded && !pinned && !IsMouseOver) Expand(false);
    }

    internal void ToggleOverlayVisibility()
    {
        hiddenByGesture = !hiddenByGesture;
        ResetHover();
        if (hiddenByGesture) Hide();
        else PlaceAndCheck();
        PlaceCompanions();
        if (traceF10) AppLog.Info($"F10 toggle: visible={IsVisible}");
    }

    private readonly bool traceF10 = Environment.GetEnvironmentVariable("KIYAN_TRACE_F10") == "1";
    private bool CanUseVisibilityHotkey() => preferences.VisibilityHotkey && !test && media is not DemoMedia
        && !closing && !keyboardMode && handle != IntPtr.Zero
        && !Screen.AllScreens.Any(screen => Native.HasFullscreen(handle, screen));

    private void UpdateVisibilityHotkey()
    {
        bool registered = visibilityHotkey.Registered;
        visibilityHotkey.Update(handle, CanUseVisibilityHotkey());
        if (traceF10 && registered != visibilityHotkey.Registered && preferences.HotkeyModifiers == 0 && preferences.HotkeyKey == OverlayHotkey.KeyF10)
            AppLog.Info($"F10 registered={visibilityHotkey.Registered}, visible={IsVisible}");
        if (visibilityHotkey.RegistrationFailed && hiddenByGesture && preferences.Shake == ShakeSensitivity.Off)
            ToggleOverlayVisibility();
    }

    internal void UpdateHover(long now, bool atEdge, bool overPanel)
    {
        if (expanded && (pinned || !edgeHover.IsOpen)) return;
        if (edgeHover.Update(now, atEdge, overPanel, preferences.HoverResponse) is { } open) Expand(open);
    }

    private void OpenOptions(object sender, RoutedEventArgs e)
    {
        edgeHover.Reset(waitForExit: true);
        if (test) return;
        OpenSettings();
    }

    internal void OpenSettings(string? page = null)
    {
        if (settingsWindow is null)
        {
            settingsWindow = new SettingsWindow(new SettingsHost(this));
            settingsWindow.Closed += (_, _) => settingsWindow = null;
            settingsWindow.Show();
        }
        else
        {
            if (settingsWindow.WindowState == WindowState.Minimized) settingsWindow.WindowState = WindowState.Normal;
        }
        // Kapsül odak almadığından Windows yeni pencereyi öne getirmeyebilir (görev çubuğunda kalır).
        settingsWindow.Activate();
        Native.BringToFront(new System.Windows.Interop.WindowInteropHelper(settingsWindow).Handle);
        if (page is not null) settingsWindow.ShowPage(page);
    }

    private void OpenQuickMenu(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        edgeHover.Reset(waitForExit: true);
        var menu = BuildOptionsMenu((Button)sender, Native.Foreground);
        Loc.Apply(menu);
        menu.IsOpen = true;
    }

    internal ContextMenu BuildOptionsMenu(Button target, IntPtr foregroundBeforeMenu)
    {
        var menu = TrackMenu(new ContextMenu { PlacementTarget = target });
        var settingsItem = new MenuItem { Header = Loc.T("Tüm ayarlar…") };
        settingsItem.Click += (_, _) => Dispatcher.BeginInvoke(new Action(() => OpenSettings()));
        foreach (var screen in Screen.AllScreens)
        {
            var item = new MenuItem
            {
                Header = (screen.Primary ? Loc.T("Ana ekran") : Loc.T("Diğer ekran")) +
                    $" · {screen.Bounds.Width} × {screen.Bounds.Height} · {screen.DeviceName}",
                IsCheckable = true,
                IsChecked = screen.DeviceName == Display().DeviceName
            };
            item.Click += (_, _) =>
            {
                SetPreferences(preferences with { Monitor = screen.DeviceName });
            };
            menu.Items.Add(item);
        }
        var dock = new MenuItem { Header = Loc.T("Konum") };
        dock.Items.Add(Choice(Loc.T("Üst"), preferences.Edge == DockEdge.Top, () => SetPreferences(preferences with { Edge = DockEdge.Top })));
        dock.Items.Add(Choice(Loc.T("Alt"), preferences.Edge == DockEdge.Bottom, () => SetPreferences(preferences with { Edge = DockEdge.Bottom })));
        dock.Items.Add(Choice(Loc.T("Sol"), preferences.Edge == DockEdge.Left, () => SetPreferences(preferences with { Edge = DockEdge.Left })));
        dock.Items.Add(Choice(Loc.T("Sağ"), preferences.Edge == DockEdge.Right, () => SetPreferences(preferences with { Edge = DockEdge.Right })));
        dock.Items.Add(BuildOffsetMenu(menu));
        menu.Items.Add(dock);
        menu.Items.Add(Choice(Loc.T("Kenarda bekleyince aç"), preferences.EdgeTrigger,
            () => SetPreferences(preferences with { EdgeTrigger = !preferences.EdgeTrigger })));
        var timing = new MenuItem { Header = Loc.T("Kenar bekleme süresi") };
        timing.Items.Add(Choice(Loc.T("Hızlı"), preferences.HoverResponse == EdgeResponse.Fast,
            () => SetPreferences(preferences with { HoverResponse = EdgeResponse.Fast })));
        timing.Items.Add(Choice(Loc.T("Dengeli"), preferences.HoverResponse == EdgeResponse.Balanced,
            () => SetPreferences(preferences with { HoverResponse = EdgeResponse.Balanced })));
        timing.Items.Add(Choice(Loc.T("Yavaş"), preferences.HoverResponse == EdgeResponse.Deliberate,
            () => SetPreferences(preferences with { HoverResponse = EdgeResponse.Deliberate })));
        menu.Items.Add(timing);
        menu.Items.Add(Choice(Loc.T("Çift tıklamayla genişlet"), preferences.DoubleClickToExpand,
            () => SetPreferences(preferences with { DoubleClickToExpand = !preferences.DoubleClickToExpand })));
        var shake = new MenuItem { Header = Loc.T("Fareyi sallayarak göster veya gizle") };
        shake.Items.Add(ShakeChoice(Loc.T("Kapalı"), ShakeSensitivity.Off));
        shake.Items.Add(ShakeChoice(Loc.T("Düşük hassasiyet"), ShakeSensitivity.Low));
        shake.Items.Add(ShakeChoice(Loc.T("Orta hassasiyet"), ShakeSensitivity.Normal));
        shake.Items.Add(ShakeChoice(Loc.T("Yüksek hassasiyet"), ShakeSensitivity.High));
        menu.Items.Add(shake);
        if (media is not DemoMedia)
        {
            string chord = OverlayHotkey.Describe(preferences.HotkeyModifiers, preferences.HotkeyKey);
            var hotkey = Choice(visibilityHotkey.RegistrationFailed ? $"{chord} kullanılamıyor" : $"{chord} ile göster veya gizle",
                preferences.VisibilityHotkey, () =>
                {
                    SetPreferences(preferences with { VisibilityHotkey = !preferences.VisibilityHotkey });
                    UpdateVisibilityHotkey();
                    if (visibilityHotkey.RegistrationFailed) TrackDetail.Text = Loc.T("Windows Alt+H kısayolunu kaydedemedi");
                });
            menu.Items.Add(hotkey);
        }
        if (clipboard is WindowsClipboard)
            menu.Items.Add(Choice(Loc.T("Panoyu otomatik kaydet"), preferences.CaptureClipboard,
                () => SetPreferences(preferences with { CaptureClipboard = !preferences.CaptureClipboard })));
        var appearance = new MenuItem { Header = Loc.T("Görünüm") };
        appearance.Items.Add(Choice(Loc.T("Koyu"), preferences.Colors == ColorMode.Dark, () => SetPreferences(preferences with { Colors = ColorMode.Dark })));
        appearance.Items.Add(Choice(Loc.T("Açık"), preferences.Colors == ColorMode.Light, () => SetPreferences(preferences with { Colors = ColorMode.Light })));
        appearance.Items.Add(Choice(Loc.T("Windows temasını izle"), preferences.Colors == ColorMode.Windows,
            () => SetPreferences(preferences with { Colors = ColorMode.Windows })));
        var accents = new MenuItem { Header = Loc.T("Vurgu rengi") };
        accents.Items.Add(AccentMenuItem("Nane", AccentChoice.Mint));
        accents.Items.Add(AccentMenuItem("Mavi", AccentChoice.Blue));
        accents.Items.Add(AccentMenuItem("Mor", AccentChoice.Violet));
        accents.Items.Add(AccentMenuItem("Kehribar", AccentChoice.Amber));
        accents.Items.Add(AccentMenuItem("Gül", AccentChoice.Rose));
        accents.Items.Add(AccentMenuItem("Windows vurgu rengini izle", AccentChoice.Windows));
        accents.Items.Add(AccentMenuItem("Albüm kapağı", AccentChoice.Artwork));
        appearance.Items.Add(accents);
        var shape = new MenuItem { Header = Loc.T("Üst kenar biçimi") };
        shape.Items.Add(Choice(Loc.T("Kapsül"), preferences.Shape == TopShape.Capsule,
            () => SetPreferences(preferences with { Shape = TopShape.Capsule })));
        shape.Items.Add(Choice(Loc.T("Çentik"), preferences.Shape == TopShape.Notch,
            () => SetPreferences(preferences with { Shape = TopShape.Notch })));
        appearance.Items.Add(shape);
        appearance.Items.Add(Choice(Loc.T("Kapalıyken ince şerit"), preferences.ThinLine,
            () => SetPreferences(preferences with { ThinLine = !preferences.ThinLine })));
        appearance.Items.Add(Choice(Loc.T("Boş alana çift tıklayınca biçimi değiştir"), preferences.DoubleClickThinLine,
            () => SetPreferences(preferences with { DoubleClickThinLine = !preferences.DoubleClickThinLine })));
        appearance.Items.Add(Choice(Loc.T("Albüm kapağını arka plana yansıt"), preferences.ArtworkAmbience,
            () => SetPreferences(preferences with { ArtworkAmbience = !preferences.ArtworkAmbience })));
        var clocks = new MenuItem { Header = Loc.T("Kapsülde saat") };
        clocks.Items.Add(Choice("Boşta saati kapat", preferences.Clock == IdleClockStyle.Off,
            () => SetPreferences(preferences with { Clock = IdleClockStyle.Off })));
        clocks.Items.Add(Choice("Büyük saat", preferences.Clock == IdleClockStyle.Bold,
            () => SetPreferences(preferences with { Clock = IdleClockStyle.Bold })));
        clocks.Items.Add(Choice("Noktalı saat", preferences.Clock == IdleClockStyle.Dots,
            () => SetPreferences(preferences with { Clock = IdleClockStyle.Dots })));
        clocks.Items.Add(Choice(Loc.T("Medya oynarken saati göster"), preferences.ClockWhilePlaying,
            () => SetPreferences(preferences with { ClockWhilePlaying = !preferences.ClockWhilePlaying })));
        appearance.Items.Add(clocks);
        var tabs = new MenuItem { Header = Loc.T("Sekme biçimi") };
        tabs.Items.Add(Choice(Loc.T("Metin"), preferences.Tabs == TabAppearance.Labels,
            () => SetPreferences(preferences with { Tabs = TabAppearance.Labels })));
        tabs.Items.Add(Choice(Loc.T("Simge"), preferences.Tabs == TabAppearance.Icons,
            () => SetPreferences(preferences with { Tabs = TabAppearance.Icons })));
        tabs.Items.Add(Choice(Loc.T("Nokta"), preferences.Tabs == TabAppearance.Dots,
            () => SetPreferences(preferences with { Tabs = TabAppearance.Dots })));
        appearance.Items.Add(tabs);
        menu.Items.Add(appearance);
        var keyboard = new MenuItem
        {
            Header = keyboardMode ? Loc.T("Klavye odağını bırak") : Loc.T("Klavye ile kullan"),
            ToolTip = "Tab ile gezin, Esc ile odağı bırak"
        };
        keyboard.Click += (_, _) =>
        {
            menu.IsOpen = false;
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,
                new Action(() =>
                {
                    if (keyboardMode) EndKeyboardMode(returnFocus: true);
                    else RequestKeyboardMode(foregroundBeforeMenu);
                }));
        };
        menu.Items.Add(keyboard);
        menu.Items.Add(settingsItem);
        menu.Items.Add(new Separator());
        var quit = new MenuItem { Header = Loc.T("Kiyan’ı kapat") };
        quit.Click += (_, _) => Close();
        menu.Items.Add(quit);
        SettingsMenuSearch.Attach(menu);
        return menu;

        MenuItem ShakeChoice(string label, ShakeSensitivity sensitivity) =>
            Choice(label, preferences.Shake == sensitivity, () => SetPreferences(preferences with { Shake = sensitivity }));

        MenuItem AccentMenuItem(string label, AccentChoice accent) =>
            Choice(label, preferences.Accent == accent, () => SetPreferences(preferences with { Accent = accent }));
    }

    private DockLayout ApplyLayout()
    {
        ApplyMediaArrangement();
        var layout = CurrentLayout();
        Header.DoubleClickToExpand = preferences.DoubleClickToExpand;
        Header.DoubleClickLayout = preferences.DoubleClickThinLine && preferences.Edge is DockEdge.Top or DockEdge.Bottom;
        Header.ToolTip = preferences.DoubleClickToExpand && !expanded ? Loc.T("Çift tıklayarak aç") : null;
        Header.Opacity = expanded ? 0 : 1;
        Header.IsHitTestVisible = Header.Focusable = !expanded;
        double thickness = Math.Clamp(preferences.LineThickness, 2, 8);
        if (layout.Vertical)
        {
            LineMark.Width = DockLayout.SideLineWidth; LineMark.Height = DockLayout.SideLineHeight - 16;
            LineBar.Width = thickness; LineBar.Height = double.NaN;
            LineBar.HorizontalAlignment = preferences.Edge == DockEdge.Left ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            LineBar.VerticalAlignment = VerticalAlignment.Stretch;
        }
        else
        {
            LineMark.Width = 96; LineMark.Height = 12;
            LineBar.Height = thickness; LineBar.Width = double.NaN;
            LineBar.HorizontalAlignment = HorizontalAlignment.Stretch;
            LineBar.VerticalAlignment = preferences.Edge == DockEdge.Bottom ? VerticalAlignment.Bottom : VerticalAlignment.Top;
        }
        LineBar.CornerRadius = new CornerRadius(thickness / 2);
        double uiScale = UiScale;
        Shell.LayoutTransform = uiScale == 1 ? Transform.Identity : new ScaleTransform(uiScale, uiScale);
        WideHeader.Visibility = layout.HasGrip || layout.HasThinLine ? Visibility.Collapsed : Visibility.Visible;
        SideGrip.Visibility = layout.HasGrip ? Visibility.Visible : Visibility.Collapsed;
        NotchAccent.Visibility = layout.HasNotch ? Visibility.Visible : Visibility.Collapsed;
        ThinHeader.Visibility = layout.HasThinLine ? Visibility.Visible : Visibility.Collapsed;
        EmptyHeaderSpace.Visibility = Header.DoubleClickLayout && !expanded && !layout.HasThinLine
            ? Visibility.Visible : Visibility.Collapsed;
        if (layout.HasThinLine)
        {
            Shell.Background = Brushes.Transparent;
            Shell.BorderThickness = new Thickness(0);
        }
        else
        {
            Shell.SetResourceReference(Border.BackgroundProperty, "Surface");
            Shell.BorderThickness = new Thickness(1);
        }
        if (Shell.CornerRadius != layout.Corners)
        {
            Shell.CornerRadius = layout.Corners;
            UpdateWashClip();
        }
        HeaderRow.Height = new GridLength(layout.HeaderHeight);
        UpdateHeaderText();
        return uiScale == 1 ? layout : layout with { Width = layout.Width * uiScale, Height = layout.Height * uiScale, Inset = layout.Inset * uiScale };
    }

    private double idleOpacity = 1;

    private void CheckIdleHide()
    {
        bool idle = preferences.IdleHide && !expanded && !hasMedia && countdownHeader is null && noticeText is null && !keyboardMode;
        bool visible = true;
        if (idle && Native.ReadPointer(handle, out var pointer, out bool over) && Native.WindowBounds(handle, out var bounds))
        {
            double reach = 70 * Native.DpiScale(handle);
            visible = over || pointer.X > bounds.Left - reach && pointer.X < bounds.Right + reach
                && pointer.Y > bounds.Top - reach && pointer.Y < bounds.Bottom + reach;
        }
        SetIdleVisibility(visible);
    }

    internal void SetIdleVisibility(bool visible)
    {
        double target = visible ? 1 : 0;
        if (target == idleOpacity) return;
        Shell.IsHitTestVisible = visible;
        idleOpacity = target;
        if (animationsEnabled()) Shell.BeginAnimation(OpacityProperty, new DoubleAnimation(target, TimeSpan.FromMilliseconds(220)));
        else { Shell.BeginAnimation(OpacityProperty, null); Shell.Opacity = target; }
        PlaceCompanions();
    }

    private static MenuItem Choice(string title, bool selected, Action choose)
    {
        var item = new MenuItem { Header = title, IsCheckable = true, IsChecked = selected };
        item.Click += (_, _) => choose();
        return item;
    }

    internal void SetPreferences(OverlayPreferences value)
    {
        bool resizeOpen = preferences.Edge != value.Edge || preferences.WideIsland != value.WideIsland
            || preferences.TextScale != value.TextScale;
        bool edgeChanged = preferences.FollowCursor != value.FollowCursor || preferences.EdgeTrigger != value.EdgeTrigger ||
            preferences.Edge != value.Edge || preferences.Monitor != value.Monitor ||
            preferences.HoverResponse != value.HoverResponse || preferences.ThinLine != value.ThinLine;
        bool captureChanged = preferences.CaptureClipboard != value.CaptureClipboard;
        bool shakeChanged = preferences.Shake != value.Shake;
        bool pointerChanged = edgeChanged || shakeChanged || preferences.IdleHide != value.IdleHide
            || preferences.AutoRetract != value.AutoRetract;
        if (preferences.AutoRetract != value.AutoRetract) leftPanelAt = null;
        bool tabsChanged = preferences.Tabs != value.Tabs || preferences.TimerTabOn != value.TimerTabOn
            || preferences.ClipboardTabOn != value.ClipboardTabOn || preferences.LaunchTabOn != value.LaunchTabOn;
        bool startupChanged = preferences.LaunchAtStartup != value.LaunchAtStartup;
        bool slotsChanged = preferences.LaunchSlots != value.LaunchSlots;
        visibilityHotkey.Configure(value.HotkeyModifiers, value.HotkeyKey);
        preferences = value;
        shelf.MaxItems = value.ClipLimit;
        shelf.RetentionDays = value.ClipRetention;
        if (!IsDemo) WindowsClipboard.Exclusions = value.ClipExclusions.Split(',', StringSplitOptions.RemoveEmptyEntries);
        if (startupChanged && !test && media is not DemoMedia) Startup.Apply(value.LaunchAtStartup);
        ApplySeekStyle();
        if (slotsChanged) RefreshShortcuts();
        if (captureChanged) UpdateCapture();
        if (edgeChanged) ResetHover();
        if (shakeChanged) mouseShake.Reset();
        if (pointerChanged) UpdatePointerTimer();
        ApplyPalette(preferences.Colors);
        if (tabsChanged) ApplyTabAppearance();
        var layout = ApplyLayout();
        if (!expanded || resizeOpen)
        {
            Animate(WidthProperty, layout.Width, 190);
            Animate(HeightProperty, layout.Height, 190);
        }
        PlaceAndCheck();
        SavePreferences();
        ApplyOsdHiding();
        ApplyExtras();
        UpdateTicker();
        UpdateScreenshotWatcher();
        UpdatePrivacyTimer();
        UpdateKeyboardTimer();
        UpdateLiveSources();
        UpdateRemoteSources();
        UpdateNvidiaLog();
        UpdateDeviceWatchers();
        UpdateDownloadWatcher();
        settingsWindow?.Refresh();
    }

    internal OverlayPreferences Preferences => preferences;
    internal bool IsDemo => test || media is DemoMedia;
    internal bool CanCaptureClipboard => clipboard is WindowsClipboard;
    internal bool HotkeyUnavailable => visibilityHotkey.RegistrationFailed;
    internal string? ShortcutPath(int index) => shortcutPaths[index];

    internal void PreviewPanel()
    {
        if (hiddenByGesture) ToggleOverlayVisibility();
        if (!expanded) Expand(true);
    }

    private void ApplySeekStyle() => Timeline.SetResourceReference(StyleProperty, preferences.Seek switch
    {
        // Geniş adada klasik çizgi kalın ve tutamaksız (üzerine gelince görünür).
        SeekStyle.Wave => "SeekWave", SeekStyle.Equalizer => "SeekEq", _ => wideMediaApplied ? "SeekBold" : "SeekClassic"
    });

    private void SavePreferences()
    {
        if (IsDemo) return;
        try { preferences.Save(); }
        catch (IOException) { TrackDetail.Text = Loc.T("Tercih bu oturum için geçerli"); }
        catch (UnauthorizedAccessException) { TrackDetail.Text = Loc.T("Tercih bu oturum için geçerli"); }
    }

}
