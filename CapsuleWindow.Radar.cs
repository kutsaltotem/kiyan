using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Kiyan;

/// <summary>Medya panelindeki Müzik Radarı düğmesi.</summary>
public partial class CapsuleWindow
{
    private readonly DispatcherTimer radarTimer = new() { Interval = TimeSpan.FromSeconds(9) };
    private CancellationTokenSource? radarRequest;
    private string RadarAction => Loc.T(radarRequest is null ? "Müzik Radarı · çalan şarkıyı tanı" : "Müzik Radarını iptal et");
    internal string? RadarMessage { get; private set; }

    private void InitializeRadar()
    {
        radarTimer.Tick += (_, _) => ShowRadarMessage(null);
        Closed += (_, _) => { radarTimer.Stop(); radarRequest?.Cancel(); };
    }

    internal void ShowRadarMessage(string? message, bool temporary = true)
    {
        radarTimer.Stop();
        RadarMessage = message;
        RadarResult.Text = message ?? "";
        RadarBadge.Visibility = message is null ? Visibility.Collapsed : Visibility.Visible;
        UpdateWideExtras();
        if (temporary && message is not null) radarTimer.Start();
    }

    private async void RadarClick(object sender, RoutedEventArgs e)
    {
        if (radarRequest is not null) { radarRequest.Cancel(); return; }
        if (test || IsDemo) { ShowRadarMessage(Loc.T("Demo · Kıyı Işıkları")); return; }
        string? token = MusicRadar.LoadToken();
        await RunRadarAsync(cancel => MusicRadar.CaptureAsync(cancel: cancel),
            (sample, cancel) => MusicRadar.RecognizeAsync(sample, token, cancel));
    }

    internal async Task RunRadarAsync(Func<CancellationToken, Task<byte[]>> capture,
        Func<byte[], CancellationToken, Task<RadarResult>> recognize)
    {
        using var request = radarRequest = new CancellationTokenSource();
        var cancel = request.Token;
        RadarButton.ToolTip = RadarButton.Content = RadarAction;
        RadarButton.SetResourceReference(BackgroundProperty, "Accent");
        RadarButton.SetResourceReference(ForegroundProperty, "AccentInk");
        var pulse = new DoubleAnimation(1, .45, TimeSpan.FromMilliseconds(520)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever };
        if (animationsEnabled()) RadarButton.BeginAnimation(OpacityProperty, pulse);
        try
        {
            ShowRadarMessage(Loc.T("Dinleniyor…"), temporary: false);
            byte[] sample = await capture(cancel);
            cancel.ThrowIfCancellationRequested();
            if (!MusicRadar.HasAudio(sample)) { ShowRadarMessage(Loc.T("Çalan ses algılanmadı")); return; }
            ShowRadarMessage(Loc.T("Tanınıyor…"), temporary: false);
            var result = await recognize(sample, cancel);
            cancel.ThrowIfCancellationRequested();
            ShowRadarMessage((result.Found ? "♪ " : "") + result.Message);
            if (result.Found) RadarHistory.Add(result.Artist ?? "", result.Title ?? "");
            if (result.Found && !expanded) ShowNotice(Glyphs.Music, result.Message, milliseconds: 5000);
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested) { }
        catch (Exception error) when (error is COMException or InvalidOperationException or TimeoutException or UnauthorizedAccessException)
        {
            if (!cancel.IsCancellationRequested) ShowRadarMessage(Loc.T("Sistem sesi kaydedilemedi"));
        }
        finally
        {
            radarRequest = null;
            if (cancel.IsCancellationRequested && !closing) ShowRadarMessage(null);
            RadarButton.Content = Loc.T("Müzik Radarı");
            RadarButton.ToolTip = RadarAction;
            RadarButton.BeginAnimation(OpacityProperty, null);
            RadarButton.SetResourceReference(BackgroundProperty, "ControlFill");
            RadarButton.SetResourceReference(ForegroundProperty, "Ink");
        }
    }
}
