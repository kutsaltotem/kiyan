using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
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
    private readonly TimerState timer;
    private readonly DispatcherTimer timerRefresh = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private readonly bool test;
    private readonly DispatcherTimer placementTimer = new() { Interval = TimeSpan.FromMilliseconds(350) };
    private readonly DispatcherTimer mediaTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly string configFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kiyan", "monitor.txt");
    private IntPtr handle;
    private string selectedDisplay = "";
    private bool expanded;
    private bool reading;
    private bool sending;

    internal CapsuleWindow(IMedia media, bool test = false, TimerState? timer = null)
    {
        this.media = media;
        this.timer = timer ?? new TimerState();
        this.test = test;
        InitializeComponent();
        if (test) { Left = -20000; Top = -20000; }
        else ReadDisplay();
        SourceInitialized += (_, _) =>
        {
            handle = new WindowInteropHelper(this).Handle;
            Native.KeepFocus(handle);
            PlaceAndCheck();
        };
        Loaded += async (_, _) =>
        {
            if (!test) { placementTimer.Start(); mediaTimer.Start(); }
            await RefreshAsync();
        };
        SizeChanged += (_, _) => PlaceAndCheck();
        Closed += (_, _) => { placementTimer.Stop(); mediaTimer.Stop(); timerRefresh.Stop(); };
        timerRefresh.Tick += (_, _) => RefreshTimer();
        placementTimer.Tick += (_, _) => PlaceAndCheck();
        mediaTimer.Tick += async (_, _) => await RefreshAsync();
    }

    internal async Task RefreshAsync()
    {
        if (reading) return;
        reading = true;
        try
        {
            Track track = await media.ReadAsync();
            HeaderText.Text = track.CanToggle || track.Playing ? track.Title : "Kiyan · Medya";
            TrackTitle.Text = track.Title;
            TrackDetail.Text = track.Detail;
            Cover.Fill = track.Artwork is null ? null : new ImageBrush(track.Artwork) { Stretch = Stretch.UniformToFill };
            Cover.Visibility = track.Artwork is null ? Visibility.Collapsed : Visibility.Visible;
            Previous.IsEnabled = track.CanPrevious;
            Play.IsEnabled = track.CanToggle;
            Next.IsEnabled = track.CanNext;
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
            HeaderText.Text = "Kiyan · Medya";
            TrackTitle.Text = "Oturum bekleniyor";
            TrackDetail.Text = "Windows medya oturumu tekrar denenecek";
            Cover.Visibility = Visibility.Collapsed;
            Previous.IsEnabled = Play.IsEnabled = Next.IsEnabled = Timeline.IsEnabled = Source.IsEnabled = false;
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
    private async void NextSource(object sender, RoutedEventArgs e) => await ChangeAsync(media.NextSourceAsync);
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

    private void ShowMedia(object sender, RoutedEventArgs e) => SelectPane(false);
    private void ShowTimer(object sender, RoutedEventArgs e) => SelectPane(true);

    private void SelectPane(bool showTimer)
    {
        MediaPane.Visibility = showTimer ? Visibility.Collapsed : Visibility.Visible;
        TimerPane.Visibility = showTimer ? Visibility.Visible : Visibility.Collapsed;
        if (showTimer) RefreshTimer();
    }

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
        TimerTime.Text = timer.Target is null ? value.ToString(@"mm\:ss\.ff") : FormatTime(Math.Ceiling(value.TotalSeconds));
        TimerToggle.Content = timer.Running ? "Duraklat" : "Başlat";
        TimerToggle.IsEnabled = timer.Target is null || value > TimeSpan.Zero || timer.Running;
        LapButton.IsEnabled = timer.Target is null && timer.Running;
        LastLap.Text = timer.Laps.Count > 0
            ? $"Tur {timer.Laps.Count}  ·  " + timer.Laps[^1].ToString(@"mm\:ss\.ff")
            : timer.Target is not null && value == TimeSpan.Zero ? "Süre doldu" : "";
        timerRefresh.IsEnabled = timer.Running;
    }

    private void TogglePanel(object sender, RoutedEventArgs e) => Expand(!expanded);

    private void Expand(bool open)
    {
        expanded = open;
        if (open) Panel.Visibility = Visibility.Visible;
        Animate(WidthProperty, open ? 404 : 236, 230);
        Animate(HeightProperty, open ? 255 : 46, 230, () =>
        {
            if (!expanded) Panel.Visibility = Visibility.Collapsed;
        });
        Panel.BeginAnimation(OpacityProperty, new DoubleAnimation(open ? 1 : 0,
            TimeSpan.FromMilliseconds(open ? 180 : 95)));
    }

    private void Animate(DependencyProperty property, double to, int milliseconds, Action? finished = null)
    {
        var start = (double)GetValue(property);
        var animation = new DoubleAnimation(start, to, TimeSpan.FromMilliseconds(milliseconds))
        { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        if (finished is not null) animation.Completed += (_, _) => finished();
        BeginAnimation(property, animation, HandoffBehavior.SnapshotAndReplace);
    }

    private Screen Display() => Screen.AllScreens.FirstOrDefault(screen => screen.DeviceName == selectedDisplay)
        ?? Screen.PrimaryScreen ?? Screen.AllScreens[0];

    private void PlaceAndCheck()
    {
        if (handle == IntPtr.Zero) return;
        var screen = Display();
        if (!test && Native.HasFullscreen(handle, screen))
        {
            if (IsVisible) Hide();
            return;
        }
        if (!test && !IsVisible && IsLoaded) Show();
        Native.Place(handle, screen, ActualWidth > 0 ? ActualWidth : Width, test);
    }

    private void OpenOptions(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = (Button)sender };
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
                selectedDisplay = screen.DeviceName;
                SaveDisplay();
                PlaceAndCheck();
            };
            menu.Items.Add(item);
        }
        menu.Items.Add(new Separator());
        var quit = new MenuItem { Header = "Kiyan’ı kapat" };
        quit.Click += (_, _) => Close();
        menu.Items.Add(quit);
        menu.IsOpen = true;
    }

    private void ReadDisplay()
    {
        try { if (File.Exists(configFile)) selectedDisplay = File.ReadAllText(configFile).Trim(); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private void SaveDisplay()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(configFile)!);
            File.WriteAllText(configFile, selectedDisplay);
        }
        catch (IOException) { TrackDetail.Text = "Ekran seçimi bu oturum için geçerli"; }
        catch (UnauthorizedAccessException) { TrackDetail.Text = "Ekran seçimi bu oturum için geçerli"; }
    }
}
