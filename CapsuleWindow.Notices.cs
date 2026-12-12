using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Threading;
using Windows.Devices.Enumeration;
using Windows.Media.Devices;

namespace Kiyan;

public partial class CapsuleWindow
{
    private const string EnumeratorKey = "{a45c254e-df1c-4efd-8020-67d146a850e0} 24";
    private readonly DispatcherTimer noticeTimer = new();
    private readonly DispatcherTimer volumeWatch = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(250) };
    private string? noticeText;
    private AudioState? lastAudio;
    private long ignoreVolumeUntil;
    private bool watchingDevices;
    private BrightnessWatcher? brightness;
    private VolumeKeys? volumeKeys;

    private void InitializeNotices()
    {
        noticeTimer.Tick += (_, _) => ClearNotice();
        volumeWatch.Tick += (_, _) => WatchVolume();
        Loaded += (_, _) =>
        {
            if (test || media is DemoMedia) return;
            volumeWatch.Start();
            brightness = new BrightnessWatcher();
            brightness.Changed += level => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (preferences.BrightnessOsd) ShowNotice(Glyphs.Sun, Loc.T("Parlaklık") + $"  %{level}", level);
            }));
            if (!brightness.Start()) { brightness.Dispose(); brightness = null; }
            ApplyOsdHiding();
            try
            {
                MediaDevice.DefaultAudioRenderDeviceChanged += OutputChanged;
                watchingDevices = true;
            }
            catch (Exception error) when (error is COMException or UnauthorizedAccessException or InvalidOperationException) { }
        };
        Closed += (_, _) =>
        {
            volumeWatch.Stop();
            noticeTimer.Stop();
            brightness?.Dispose();
            WindowsOsd.Restore();
            volumeKeys?.Dispose();
            if (watchingDevices) MediaDevice.DefaultAudioRenderDeviceChanged -= OutputChanged;
        };
    }

    internal bool NoticeVisible => noticeText is not null;

    internal void ShowNotice(string icon, string text, double? level = null, int milliseconds = 1800, int? battery = null, Action? onClick = null)
    {
        if (!IsVisible || expanded || hiddenByGesture || closing) return;
        noticeAction = onClick;
        NoticeBattery.Visibility = battery is null ? Visibility.Collapsed : Visibility.Visible;
        NoticeBattery.Value = battery ?? 0;
        bool wasShowing = noticeText is not null;
        noticeText = text;
        NoticeIcon.Data = Glyphs.Parse(icon);
        NoticeIcon.Visibility = Visibility.Visible;
        NoticeMeter.Visibility = level is null ? Visibility.Collapsed : Visibility.Visible;
        NoticeMeter.Value = level ?? 0;
        AutomationProperties.SetHelpText(Header, text);
        noticeTimer.Stop();
        noticeTimer.Interval = TimeSpan.FromMilliseconds(milliseconds);
        noticeTimer.Start();
        if (!wasShowing) ApplyNoticeLayout();
        else UpdateHeaderText();
    }

    internal void ClearNotice()
    {
        if (ResetNotice()) ApplyNoticeLayout();
    }

    private bool ResetNotice()
    {
        noticeTimer.Stop();
        noticeAction = null;
        if (noticeText is null) return false;
        noticeText = null;
        NoticeIcon.Visibility = Visibility.Collapsed;
        NoticeMeter.Visibility = Visibility.Collapsed;
        NoticeBattery.Visibility = Visibility.Collapsed;
        return true;
    }

    private void ApplyNoticeLayout()
    {
        var layout = ApplyLayout();
        if (expanded) return;
        Animate(WidthProperty, layout.Width, 170);
        Animate(HeightProperty, layout.Height, 170);
        PlaceAndCheck();
    }

    private void WatchVolume()
    {
        if (!preferences.VolumeOsd || !IsVisible) { lastAudio = null; return; }
        AudioState state;
        try { state = audio.Read(); }
        catch (Exception error) when (error is COMException or InvalidOperationException or UnauthorizedAccessException or InvalidCastException)
        {
            lastAudio = null;
            return;
        }
        var previous = lastAudio;
        lastAudio = state;
        if (previous is null || previous == state || Environment.TickCount64 < ignoreVolumeUntil) return;
        if (preferences.HideWindowsOsd) WindowsOsd.Hide();
        ShowNotice(state.Muted ? Glyphs.Muted : Glyphs.Speaker, state.Muted ? Loc.T("Sessiz") : Loc.T("Ses") + $"  %{state.Percent}",
            state.Muted ? 0 : state.Percent);
    }

    private void OutputChanged(object sender, DefaultAudioRenderDeviceChangedEventArgs args)
    {
        if (args.Role != AudioDeviceRole.Default) return;
        string id = args.Id;
        Dispatcher.BeginInvoke(new Action(async () => await AnnounceOutputAsync(id)));
    }

    private async Task AnnounceOutputAsync(string id)
    {
        lastAudio = null;
        if (!preferences.DeviceNotice || string.IsNullOrEmpty(id)) return;
        try
        {
            var device = await DeviceInformation.CreateFromIdAsync(id, new[] { EnumeratorKey });
            bool bluetooth = device.Properties.TryGetValue(EnumeratorKey, out var value)
                && value is string enumerator && enumerator.StartsWith("BTH", StringComparison.OrdinalIgnoreCase);
            string name = device.Name.Length > 30 ? device.Name[..30] + "…" : device.Name;
            int? battery = bluetooth ? await BluetoothBattery.ForAsync(device.Name) : null;
            ShowNotice(bluetooth ? Glyphs.Headphones : Glyphs.Speaker,
                (bluetooth ? Loc.T("Bağlandı · ") : Loc.T("Ses çıkışı · ")) + name + (battery is { } b ? $" · %{b}" : ""),
                milliseconds: 3600, battery: battery);
        }
        catch (Exception error) when (error is COMException or UnauthorizedAccessException or ArgumentException or InvalidOperationException) { }
    }

    internal void ApplyOsdHiding()
    {
        if (test || media is DemoMedia) return;
        if (preferences.HideWindowsOsd)
        {
            if (WindowsOsd.Supported) WindowsOsd.Hide();
            volumeKeys ??= new VolumeKeys(key => Dispatcher.BeginInvoke(new Action(() => HandleVolumeKey(key))));
            volumeKeys.Start();
        }
        else
        {
            WindowsOsd.Restore();
            volumeKeys?.Dispose();
        }
    }

    internal bool VolumeKeysActive => volumeKeys?.Active == true;

    /// <summary>Yakalanan ses tuşunu uygular ve Kiyan göstergesini açar (Windows penceresi açılmaz).</summary>
    internal void HandleVolumeKey(int key)
    {
        SuppressVolumeNotice();
        try
        {
            var state = audio.Read();
            if (key == VolumeKeys.VolumeMute) audio.SetMute(!state.Muted);
            else
            {
                if (state.Muted) audio.SetMute(false);
                audio.SetLevel(state.Percent + (key == VolumeKeys.VolumeUp ? 2 : -2));
            }
            var now = audio.Read();
            lastAudio = now;
            if (AudioPane.Visibility == Visibility.Visible) RefreshAudio();
            if (expanded) return;
            ShowNotice(now.Muted ? Glyphs.Muted : Glyphs.Speaker, now.Muted ? Loc.T("Sessiz") : Loc.T("Ses") + $"  %{now.Percent}",
                now.Muted ? 0 : now.Percent);
        }
        catch (Exception error) when (error is COMException or InvalidOperationException or UnauthorizedAccessException or InvalidCastException) { }
    }

    /// <summary>Kendi ses denetimimiz değiştirdiğinde göstergeyi tetikleme.</summary>
    private void SuppressVolumeNotice() => ignoreVolumeUntil = Environment.TickCount64 + 700;
}
