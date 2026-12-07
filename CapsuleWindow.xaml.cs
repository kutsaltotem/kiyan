using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Screen = System.Windows.Forms.Screen;

namespace Kiyan;

public partial class CapsuleWindow : Window
{
    private readonly IMedia media;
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

    internal CapsuleWindow(IMedia media, bool test = false)
    {
        this.media = media;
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
        Closed += (_, _) => { placementTimer.Stop(); mediaTimer.Stop(); };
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
        }
        catch (Exception error) when (error is InvalidOperationException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
        {
            HeaderText.Text = "Kiyan · Medya";
            TrackTitle.Text = "Oturum bekleniyor";
            TrackDetail.Text = "Windows medya oturumu tekrar denenecek";
            Cover.Visibility = Visibility.Collapsed;
            Previous.IsEnabled = Play.IsEnabled = Next.IsEnabled = false;
        }
        finally { reading = false; }
    }

    private async Task SendAsync(MediaAction action)
    {
        if (sending) return;
        sending = true;
        try
        {
            bool sent = await media.SendAsync(action);
            await RefreshAsync();
            if (!sent) TrackDetail.Text = "Oynatıcı bu komutu kabul etmedi";
        }
        catch (Exception error) when (error is InvalidOperationException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
        {
            TrackDetail.Text = "Oynatıcı şu anda yanıt vermiyor";
        }
        finally { sending = false; }
    }

    private async void PreviousTrack(object sender, RoutedEventArgs e) => await SendAsync(MediaAction.Previous);
    private async void TogglePlayback(object sender, RoutedEventArgs e) => await SendAsync(MediaAction.Toggle);
    private async void NextTrack(object sender, RoutedEventArgs e) => await SendAsync(MediaAction.Next);
    private void TogglePanel(object sender, RoutedEventArgs e) => Expand(!expanded);

    private void Expand(bool open)
    {
        expanded = open;
        if (open) Panel.Visibility = Visibility.Visible;
        Animate(WidthProperty, open ? 360 : 236, 230);
        Animate(HeightProperty, open ? 180 : 46, 230, () =>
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
