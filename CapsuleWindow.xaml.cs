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
    private readonly DispatcherTimer placementTimer = new() { Interval = TimeSpan.FromMilliseconds(350) };
    private readonly DispatcherTimer pointerTimer = new(DispatcherPriority.Background);
    private readonly EdgeHover edgeHover = new();
    private readonly MouseShake mouseShake = new();
    private readonly OverlayHotkey visibilityHotkey;
    private readonly (Button Tab, FrameworkElement Pane)[] workspace;
    private readonly DispatcherTimer mediaTimer = new() { Interval = TimeSpan.FromSeconds(2) };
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
        IAudioPeak? audioPeak = null, Func<DateTimeOffset>? wallClock = null)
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
        this.test = test;
        InitializeComponent();
        Header.PointerOverBlank = () => EmptyHeaderSpace.IsMouseOver || ThinHeader.IsVisible && !LineMark.IsMouseOver;
        Header.LayoutToggle = () => SetPreferences(preferences with { ThinLine = !preferences.ThinLine });
        Timeline.CommitFromAutomation = async () => await CommitSeekAsync();
        AudioSlider.CommitFromAutomation = CommitVolume;
        workspace = [(MediaTab, MediaPane), (TimerTab, TimerPane), (AudioTab, AudioPane),
            (ShortcutsTab, ShortcutsPane), (ClipboardTab, ClipboardPane)];
        InitializeWorkspaceTabs();
        SelectPane(MediaPane);
        if (test) { Left = -20000; Top = -20000; }
        else preferences = OverlayPreferences.Load();
        if (!simulated && preferences.ShortcutPaths is { } saved)
            for (int i = 0; i < Math.Min(saved.Length, shortcutPaths.Length); i++)
                if (saved[i] is { } path && Shortcuts.IsAllowed(path)) shortcutPaths[i] = path;
        ApplyPalette(preferences.Colors);
        ApplyTabAppearance();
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
        IsVisibleChanged += (_, _) => { horizontalScroll.Reset(); UpdatePeakMeter(); RefreshTimer(); };
        SystemParameters.StaticPropertyChanged += AccessibilitySettingsChanged;
        Deactivated += (_, _) => EndKeyboardMode();
        Closing += (_, _) => { closing = true; visibilityHotkey.Dispose(); };
        Closed += (_, _) =>
        {
            ComponentDispatcher.ThreadPreprocessMessage -= ReadHorizontalWheel;
            SystemParameters.StaticPropertyChanged -= AccessibilitySettingsChanged;
            StopWatchingWindowsColors();
            placementTimer.Stop(); pointerTimer.Stop(); mediaTimer.Stop(); timerRefresh.Stop(); audioTimer.Stop(); clipTimer.Stop();
            peakTimer.Stop();
            this.audioPeak.Dispose();
        };
        audioTimer.Tick += (_, _) => RefreshAudio();
        peakTimer.Tick += (_, _) => RefreshPeak();
        timerRefresh.Tick += (_, _) => RefreshTimer();
        placementTimer.Tick += (_, _) => { UpdateVisibilityHotkey(); PlaceAndCheck(); };
        pointerTimer.Tick += (_, _) => CheckPointer();
        clipTimer.Tick += (_, _) => PollClipboard();
        mediaTimer.Tick += async (_, _) => await RefreshAsync();
    }

    internal async Task RefreshAsync()
    {
        if (reading) return;
        reading = true;
        try
        {
            Track track = await media.ReadAsync();
            UpdateMediaAppearance(track);
            TrackTitle.Text = track.Title;
            TrackDetail.Text = track.Detail;
            Previous.IsEnabled = track.CanPrevious;
            Play.IsEnabled = track.CanToggle;
            Next.IsEnabled = track.CanNext;
            Stop.IsEnabled = track.CanStop;
            OpenPlayer.IsEnabled = track.CanOpenSource;
            Play.Content = track.Playing ? "Duraklat" : "Oynat";
            Source.IsEnabled = track.Sources > 1;
            if (!Timeline.IsMouseCaptureWithin)
            {
                Timeline.Maximum = Math.Max(1, track.Duration);
                Timeline.Value = track.Position;
            }
            Timeline.IsEnabled = track.CanSeek;
            TimeTotal.Text = FormatTime(track.Duration);
        }
        catch (Exception error) when (error is InvalidOperationException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
        {
            UpdateMediaAppearance(null);
            TrackTitle.Text = "Oturum bekleniyor";
            TrackDetail.Text = "Windows medya oturumu tekrar denenecek";
            Previous.IsEnabled = Play.IsEnabled = Next.IsEnabled = Stop.IsEnabled =
                Timeline.IsEnabled = Source.IsEnabled = OpenPlayer.IsEnabled = false;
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
            if (!sent) TrackDetail.Text = "Oynatıcı bu komutu kabul etmedi";
        }
        catch (Exception error) when (error is InvalidOperationException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
        {
            TrackDetail.Text = "Oynatıcı şu anda yanıt vermiyor";
        }
        finally { sending = false; }
    }

    private async void PreviousTrack(object sender, RoutedEventArgs e) => await ChangeAsync(() => media.SendAsync(MediaAction.Previous));
    private async void TogglePlayback(object sender, RoutedEventArgs e) => await ChangeAsync(() => media.SendAsync(MediaAction.Toggle));
    private async void NextTrack(object sender, RoutedEventArgs e) => await ChangeAsync(() => media.SendAsync(MediaAction.Next));
    private async void StopTrack(object sender, RoutedEventArgs e) => await ChangeAsync(() => media.SendAsync(MediaAction.Stop));
    private async void NextSource(object sender, RoutedEventArgs e) => await ChangeAsync(media.NextSourceAsync);

    private void OpenPlayerSource(object sender, RoutedEventArgs e)
    {
        if (!OpenPlayer.IsEnabled || reading || sending) return;
        if (!test && media is not DemoMedia && Screen.AllScreens.Any(screen => Native.HasFullscreen(handle, screen)))
        {
            TrackDetail.Text = "Tam ekran kapanınca oynatıcıyı açabilirsin";
            return;
        }
        try
        {
            if (!media.OpenSource()) TrackDetail.Text = "Bu oynatıcı Windows uygulama listesinde bulunamadı";
        }
        catch (Exception error) when (error is System.Runtime.InteropServices.COMException
            or InvalidOperationException or UnauthorizedAccessException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            TrackDetail.Text = "Windows bu oynatıcıyı açamadı";
        }
    }
    private async void SeekByMouse(object sender, MouseButtonEventArgs e) => await CommitSeekAsync();
    private async void SeekByKey(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End)
            await CommitSeekAsync();
    }

    internal Task CommitSeekAsync() => Timeline.IsEnabled
        ? ChangeAsync(() => media.SeekAsync(Timeline.Value))
        : Task.CompletedTask;

    private void PositionChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (TimeCurrent is not null) TimeCurrent.Text = FormatTime(e.NewValue);
    }

    private static string FormatTime(double seconds)
    {
        var time = TimeSpan.FromSeconds(seconds);
        return time.TotalHours >= 1 ? time.ToString(@"h\:mm\:ss") : time.ToString(@"m\:ss");
    }

    private void ShowMedia(object sender, RoutedEventArgs e) => SelectPane(MediaPane);
    private void ShowTimer(object sender, RoutedEventArgs e) => SelectPane(TimerPane);
    private void ShowAudio(object sender, RoutedEventArgs e) => SelectPane(AudioPane);
    private void ShowShortcuts(object sender, RoutedEventArgs e) => SelectPane(ShortcutsPane);

    private void SelectPane(FrameworkElement pane)
    {
        foreach (var (tab, content) in workspace)
        {
            bool selected = content == pane;
            content.Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
            tab.SetResourceReference(BackgroundProperty, selected ? "Accent" : "ControlFill");
            tab.SetResourceReference(ForegroundProperty, selected ? "AccentInk" : "Ink");
            AutomationProperties.SetItemStatus(tab, selected ? "Seçili" : "");
        }
        audioTimer.IsEnabled = expanded && pane == AudioPane;
        UpdatePeakMeter();
        RefreshTimer();
        if (pane == AudioPane) RefreshAudio();
        if (pane == ShortcutsPane) RefreshShortcuts();
        if (pane == ClipboardPane) LoadClips();
    }

    private void RefreshShortcuts() => ShortcutList.ItemsSource = shortcutPaths.Select((path, index) =>
        new ShortcutRow(index, path is null ? $"Kısayol {index + 1} · boş" : Shortcuts.Label(path), path is not null)).ToArray();

    private void OpenShortcut(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int index } && shortcutPaths[index] is { } path)
            ShortcutStatus.Text = Shortcuts.Launch(path, startShortcut) ?? "";
    }

    private void EditShortcut(object sender, RoutedEventArgs e)
    {
        edgeHover.Reset(waitForExit: true);
        var button = (Button)sender;
        int index = (int)button.Tag;
        var menu = new ContextMenu { PlacementTarget = button };
        Add("Uygulama seç…", () => AssignShortcut(index, ShortcutKind.Application));
        Add("Klasör seç…", () => AssignShortcut(index, ShortcutKind.Folder));
        if (shortcutPaths[index] is not null) Add("Kısayolu kaldır", () => UpdateShortcut(index, null));
        button.ContextMenu = menu;
        menu.IsOpen = true;

        void Add(string label, Action select)
        {
            var item = new MenuItem { Header = label };
            item.Click += (_, _) => { menu.IsOpen = false; Dispatcher.BeginInvoke(select); };
            menu.Items.Add(item);
        }
    }

    internal void AssignShortcut(int index, ShortcutKind kind)
    {
        string? path = pickShortcut(kind);
        if (path is null) return;
        if (!Shortcuts.Exists(path, kind))
        {
            ShortcutStatus.Text = "Yerel bir uygulama, Windows kısayolu veya klasör seç.";
            return;
        }
        UpdateShortcut(index, path);
    }

    internal void UpdateShortcut(int index, string? path)
    {
        string?[] updated = (string?[])shortcutPaths.Clone();
        updated[index] = path;
        try
        {
            var value = preferences with { ShortcutPaths = updated };
            if (!test && media is not DemoMedia) value.Save();
            preferences = value;
            shortcutPaths[index] = path;
            ShortcutStatus.Text = "";
            RefreshShortcuts();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            ShortcutStatus.Text = "Kısayol kaydedilemedi.";
        }
    }

    internal sealed record ShortcutRow(int Index, string Label, bool Configured)
    {
        public string EditLabel => Configured ? "Düzenle" : "Seç…";
        public string EditName => $"{Index + 1}. kısayolu {(Configured ? "düzenle" : "seç")}";
    }

    private void RefreshAudio()
    {
        try
        {
            var state = audio.Read();
            if (!AudioSlider.IsMouseCaptureWithin) AudioSlider.Value = state.Percent;
            if (!AudioSlider.IsMouseCaptureWithin) AudioLevel.Text = $"%{state.Percent}";
            Mute.Content = state.Muted ? "Sesi aç" : "Sessize al";
            Mute.IsEnabled = AudioSlider.IsEnabled = true;
        }
        catch (Exception error) when (error is System.Runtime.InteropServices.COMException or InvalidOperationException or UnauthorizedAccessException)
        {
            AudioLevel.Text = "Ses aygıtı yok";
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
        PeakLabel.Text = peak is null ? "Çıkış algılanmadı" : "Çıkış sinyali";
        PeakMeter.Value = peak is { } value ? Math.Round(value * 100) : 0;
        PeakMeter.Visibility = peak is null ? Visibility.Hidden : Visibility.Visible;
    }

    private void ChangeAudio(Action change)
    {
        try { change(); }
        catch (Exception error) when (error is System.Runtime.InteropServices.COMException or InvalidOperationException or UnauthorizedAccessException)
        {
            AudioLevel.Text = "Ses aygıtına ulaşılamadı";
            return;
        }
        RefreshAudio();
    }

    internal void CommitVolume() => ChangeAudio(() => audio.SetLevel((int)Math.Round(AudioSlider.Value)));
    private void SetVolumeByMouse(object sender, MouseButtonEventArgs e) => CommitVolume();
    private void SetVolumeByKey(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End) CommitVolume();
    }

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
    }

    internal void AdjustVolume(int delta) => ChangeAudio(() => audio.SetLevel(audio.Read().Percent + delta));

    private void TogglePanel(object sender, RoutedEventArgs e)
    {
        edgeHover.Reset(waitForExit: true);
        Expand(!expanded);
    }

    private void TogglePin(object sender, RoutedEventArgs e) => SetPinned(!pinned);

    private void SetPinned(bool value)
    {
        pinned = value;
        PinPanel.Content = value ? "Sabit" : "Sabitle";
        PinPanel.SetResourceReference(BackgroundProperty, value ? "Accent" : "ControlFill");
        PinPanel.SetResourceReference(ForegroundProperty, value ? "AccentInk" : "Ink");
        AutomationProperties.SetName(PinPanel, value ? "Medya panelinin sabitlemesini kaldır" : "Medya panelini sabitle");
        AutomationProperties.SetItemStatus(PinPanel, value ? "Sabit" : "");
    }

    private void Expand(bool open)
    {
        expanded = open;
        Header.Expanded = open;
        horizontalScroll.Reset();
        if (open) Panel.Visibility = Visibility.Visible;
        else if (pinned) SetPinned(false);
        RefreshTimer();
        UpdatePeakMeter();
        audioTimer.IsEnabled = open && AudioPane.Visibility == Visibility.Visible;
        if (audioTimer.IsEnabled) RefreshAudio();
        var layout = ApplyLayout();
        AutomationProperties.SetItemStatus(Header, open ? "Genişletildi" : "Daraltıldı");
        Animate(WidthProperty, layout.Width, 230);
        Animate(HeightProperty, layout.Height, 230, () =>
        {
            if (!expanded) Panel.Visibility = Visibility.Collapsed;
        });
        if (animationsEnabled())
            Panel.BeginAnimation(OpacityProperty, new DoubleAnimation(open ? 1 : 0, TimeSpan.FromMilliseconds(open ? 180 : 95)));
        else
        {
            Panel.BeginAnimation(OpacityProperty, null);
            Panel.Opacity = open ? 1 : 0;
        }
    }

    private void Animate(DependencyProperty property, double to, int milliseconds, Action? finished = null)
    {
        if (!animationsEnabled())
        {
            SetCurrentValue(property, to);
            BeginAnimation(property, null);
            finished?.Invoke();
            return;
        }
        var start = (double)GetValue(property);
        var animation = new DoubleAnimation(start, to, TimeSpan.FromMilliseconds(milliseconds))
        { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        if (finished is not null) animation.Completed += (_, _) => finished();
        BeginAnimation(property, animation, HandoffBehavior.SnapshotAndReplace);
    }

    private Screen Display() => Screen.AllScreens.FirstOrDefault(screen => screen.DeviceName == preferences.Monitor)
        ?? Screen.PrimaryScreen ?? Screen.AllScreens[0];

    private void PlaceAndCheck()
    {
        if (handle == IntPtr.Zero || hiddenByGesture) return;
        var screen = Display();
        if (!test && Native.HasFullscreen(handle, screen))
        {
            EndKeyboardMode();
            ResetHover();
            if (IsVisible) Hide();
            return;
        }
        if (!IsVisible && IsLoaded) Show();
        Native.Place(handle, AvailableWorkArea(screen), ActualWidth > 0 ? ActualWidth : Width,
            ActualHeight > 0 ? ActualHeight : Height, preferences.Edge,
            DockLayout.For(preferences.Edge, preferences.Shape, expanded, preferences.ThinLine).Inset, HorizontalOffset, test);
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
            var compact = DockLayout.For(preferences.Edge, preferences.Shape, false, preferences.ThinLine);
            int inset = (int)Math.Round(compact.Inset * scale);
            UpdateHover(now,
                EdgeHover.InZone(screen.Bounds, AvailableWorkArea(screen), point, preferences.Edge, scale,
                    HorizontalOffset, inset, compact.Width), overPanel);
        }
    }

    private void UpdatePointerTimer()
    {
        bool shake = preferences.Shake != ShakeSensitivity.Off;
        pointerTimer.Interval = TimeSpan.FromMilliseconds(shake ? 50 : 75);
        pointerTimer.IsEnabled = !test && (shake || preferences.EdgeTrigger);
    }

    internal void ToggleOverlayVisibility()
    {
        hiddenByGesture = !hiddenByGesture;
        ResetHover();
        if (hiddenByGesture) Hide();
        else PlaceAndCheck();
    }

    private bool CanUseVisibilityHotkey() => preferences.VisibilityHotkey && !test && media is not DemoMedia
        && !closing && !keyboardMode && handle != IntPtr.Zero
        && !Screen.AllScreens.Any(screen => Native.HasFullscreen(handle, screen));

    private void UpdateVisibilityHotkey()
    {
        visibilityHotkey.Update(handle, CanUseVisibilityHotkey());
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
        var menu = BuildOptionsMenu((Button)sender, Native.Foreground);
        menu.IsOpen = true;
    }

    internal ContextMenu BuildOptionsMenu(Button target, IntPtr foregroundBeforeMenu)
    {
        var menu = new ContextMenu { PlacementTarget = target };
        foreach (var screen in Screen.AllScreens)
        {
            var item = new MenuItem
            {
                Header = (screen.Primary ? "Ana ekran" : "Diğer ekran") +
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
        var dock = new MenuItem { Header = "Konum" };
        dock.Items.Add(Choice("Üst", preferences.Edge == DockEdge.Top, () => SetPreferences(preferences with { Edge = DockEdge.Top })));
        dock.Items.Add(Choice("Alt", preferences.Edge == DockEdge.Bottom, () => SetPreferences(preferences with { Edge = DockEdge.Bottom })));
        dock.Items.Add(Choice("Sol", preferences.Edge == DockEdge.Left, () => SetPreferences(preferences with { Edge = DockEdge.Left })));
        dock.Items.Add(Choice("Sağ", preferences.Edge == DockEdge.Right, () => SetPreferences(preferences with { Edge = DockEdge.Right })));
        dock.Items.Add(BuildOffsetMenu(menu));
        menu.Items.Add(dock);
        menu.Items.Add(Choice("Kenarda bekleyince aç", preferences.EdgeTrigger,
            () => SetPreferences(preferences with { EdgeTrigger = !preferences.EdgeTrigger })));
        var timing = new MenuItem { Header = "Kenar bekleme süresi" };
        timing.Items.Add(Choice("Hızlı", preferences.HoverResponse == EdgeResponse.Fast,
            () => SetPreferences(preferences with { HoverResponse = EdgeResponse.Fast })));
        timing.Items.Add(Choice("Dengeli", preferences.HoverResponse == EdgeResponse.Balanced,
            () => SetPreferences(preferences with { HoverResponse = EdgeResponse.Balanced })));
        timing.Items.Add(Choice("Yavaş", preferences.HoverResponse == EdgeResponse.Deliberate,
            () => SetPreferences(preferences with { HoverResponse = EdgeResponse.Deliberate })));
        menu.Items.Add(timing);
        menu.Items.Add(Choice("Çift tıklamayla genişlet", preferences.DoubleClickToExpand,
            () => SetPreferences(preferences with { DoubleClickToExpand = !preferences.DoubleClickToExpand })));
        var shake = new MenuItem { Header = "Fareyi sallayarak göster veya gizle" };
        shake.Items.Add(ShakeChoice("Kapalı", ShakeSensitivity.Off));
        shake.Items.Add(ShakeChoice("Düşük hassasiyet", ShakeSensitivity.Low));
        shake.Items.Add(ShakeChoice("Orta hassasiyet", ShakeSensitivity.Normal));
        shake.Items.Add(ShakeChoice("Yüksek hassasiyet", ShakeSensitivity.High));
        menu.Items.Add(shake);
        if (media is not DemoMedia)
        {
            var hotkey = Choice(visibilityHotkey.RegistrationFailed ? "Alt+H kullanılamıyor" : "Alt+H ile göster veya gizle",
                preferences.VisibilityHotkey, () =>
                {
                    SetPreferences(preferences with { VisibilityHotkey = !preferences.VisibilityHotkey });
                    UpdateVisibilityHotkey();
                    if (visibilityHotkey.RegistrationFailed) TrackDetail.Text = "Windows Alt+H kısayolunu kaydedemedi";
                });
            menu.Items.Add(hotkey);
        }
        if (clipboard is WindowsClipboard)
            menu.Items.Add(Choice("Panoyu otomatik kaydet", preferences.CaptureClipboard,
                () => SetPreferences(preferences with { CaptureClipboard = !preferences.CaptureClipboard })));
        var appearance = new MenuItem { Header = "Görünüm" };
        appearance.Items.Add(Choice("Koyu", preferences.Colors == ColorMode.Dark, () => SetPreferences(preferences with { Colors = ColorMode.Dark })));
        appearance.Items.Add(Choice("Açık", preferences.Colors == ColorMode.Light, () => SetPreferences(preferences with { Colors = ColorMode.Light })));
        appearance.Items.Add(Choice("Windows temasını izle", preferences.Colors == ColorMode.Windows,
            () => SetPreferences(preferences with { Colors = ColorMode.Windows })));
        var accents = new MenuItem { Header = "Vurgu rengi" };
        accents.Items.Add(AccentMenuItem("Nane", AccentChoice.Mint));
        accents.Items.Add(AccentMenuItem("Mavi", AccentChoice.Blue));
        accents.Items.Add(AccentMenuItem("Mor", AccentChoice.Violet));
        accents.Items.Add(AccentMenuItem("Kehribar", AccentChoice.Amber));
        accents.Items.Add(AccentMenuItem("Gül", AccentChoice.Rose));
        accents.Items.Add(AccentMenuItem("Windows vurgu rengini izle", AccentChoice.Windows));
        appearance.Items.Add(accents);
        var shape = new MenuItem { Header = "Üst kenar biçimi" };
        shape.Items.Add(Choice("Kapsül", preferences.Shape == TopShape.Capsule,
            () => SetPreferences(preferences with { Shape = TopShape.Capsule })));
        shape.Items.Add(Choice("Çentik", preferences.Shape == TopShape.Notch,
            () => SetPreferences(preferences with { Shape = TopShape.Notch })));
        appearance.Items.Add(shape);
        appearance.Items.Add(Choice("Kapalıyken ince şerit", preferences.ThinLine,
            () => SetPreferences(preferences with { ThinLine = !preferences.ThinLine })));
        appearance.Items.Add(Choice("Boş alana çift tıklayınca biçimi değiştir", preferences.DoubleClickThinLine,
            () => SetPreferences(preferences with { DoubleClickThinLine = !preferences.DoubleClickThinLine })));
        appearance.Items.Add(Choice("Albüm kapağını arka plana yansıt", preferences.ArtworkAmbience,
            () => SetPreferences(preferences with { ArtworkAmbience = !preferences.ArtworkAmbience })));
        var clocks = new MenuItem { Header = "Kapsülde saat" };
        clocks.Items.Add(Choice("Boşta saati kapat", preferences.Clock == IdleClockStyle.Off,
            () => SetPreferences(preferences with { Clock = IdleClockStyle.Off })));
        clocks.Items.Add(Choice("Büyük saat", preferences.Clock == IdleClockStyle.Bold,
            () => SetPreferences(preferences with { Clock = IdleClockStyle.Bold })));
        clocks.Items.Add(Choice("Noktalı saat", preferences.Clock == IdleClockStyle.Dots,
            () => SetPreferences(preferences with { Clock = IdleClockStyle.Dots })));
        clocks.Items.Add(Choice("Medya oynarken saati göster", preferences.ClockWhilePlaying,
            () => SetPreferences(preferences with { ClockWhilePlaying = !preferences.ClockWhilePlaying })));
        appearance.Items.Add(clocks);
        var tabs = new MenuItem { Header = "Sekme biçimi" };
        tabs.Items.Add(Choice("Metin", preferences.Tabs == TabAppearance.Labels,
            () => SetPreferences(preferences with { Tabs = TabAppearance.Labels })));
        tabs.Items.Add(Choice("Simge", preferences.Tabs == TabAppearance.Icons,
            () => SetPreferences(preferences with { Tabs = TabAppearance.Icons })));
        tabs.Items.Add(Choice("Nokta", preferences.Tabs == TabAppearance.Dots,
            () => SetPreferences(preferences with { Tabs = TabAppearance.Dots })));
        appearance.Items.Add(tabs);
        menu.Items.Add(appearance);
        var keyboard = new MenuItem
        {
            Header = keyboardMode ? "Klavye odağını bırak" : "Klavye ile kullan",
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
        menu.Items.Add(new Separator());
        var quit = new MenuItem { Header = "Kiyan’ı kapat" };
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
        var layout = DockLayout.For(preferences.Edge, preferences.Shape, expanded, preferences.ThinLine);
        Header.DoubleClickToExpand = preferences.DoubleClickToExpand;
        Header.DoubleClickLayout = preferences.DoubleClickThinLine && preferences.Edge is DockEdge.Top or DockEdge.Bottom;
        Header.ToolTip = preferences.DoubleClickToExpand && !expanded ? "Çift tıklayarak aç" : null;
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
        Shell.CornerRadius = layout.Corners;
        HeaderRow.Height = new GridLength(layout.HeaderHeight);
        UpdateHeaderText();
        return layout;
    }

    private static MenuItem Choice(string title, bool selected, Action choose)
    {
        var item = new MenuItem { Header = title, IsCheckable = true, IsChecked = selected };
        item.Click += (_, _) => choose();
        return item;
    }

    internal void SetPreferences(OverlayPreferences value)
    {
        bool edgeChanged = preferences.EdgeTrigger != value.EdgeTrigger ||
            preferences.Edge != value.Edge || preferences.Monitor != value.Monitor ||
            preferences.HoverResponse != value.HoverResponse || preferences.ThinLine != value.ThinLine;
        bool captureChanged = preferences.CaptureClipboard != value.CaptureClipboard;
        bool shakeChanged = preferences.Shake != value.Shake;
        bool tabsChanged = preferences.Tabs != value.Tabs;
        preferences = value;
        if (captureChanged) UpdateCapture();
        if (edgeChanged) ResetHover();
        if (shakeChanged) mouseShake.Reset();
        if (edgeChanged || shakeChanged) UpdatePointerTimer();
        ApplyPalette(preferences.Colors);
        if (tabsChanged) ApplyTabAppearance();
        var layout = ApplyLayout();
        if (!expanded)
        {
            Animate(WidthProperty, layout.Width, 190);
            Animate(HeightProperty, layout.Height, 190);
        }
        PlaceAndCheck();
        SavePreferences();
    }

    private void SavePreferences()
    {
        if (test) return;
        try { preferences.Save(); }
        catch (IOException) { TrackDetail.Text = "Tercih bu oturum için geçerli"; }
        catch (UnauthorizedAccessException) { TrackDetail.Text = "Tercih bu oturum için geçerli"; }
    }

}
