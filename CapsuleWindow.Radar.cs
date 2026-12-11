using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Kiyan;

/// <summary>Medya panelindeki Müzik Radarı düğmesi.</summary>
public partial class CapsuleWindow
{
    private readonly DispatcherTimer radarTimer = new() { Interval = TimeSpan.FromSeconds(9) };
    private bool listening;
    internal string? RadarMessage { get; private set; }

    private void InitializeRadar()
    {
        radarTimer.Tick += (_, _) => ShowRadarMessage(null);
        Closed += (_, _) => radarTimer.Stop();
    }

    internal void ShowRadarMessage(string? message)
    {
        radarTimer.Stop();
        RadarMessage = message;
        if (message is null)
        {
            LyricText.Text = currentLyric ?? "";
            LyricText.Visibility = preferences.Lyrics ? Visibility.Visible : Visibility.Collapsed;
            return;
        }
        LyricText.Text = message;
        LyricText.Visibility = Visibility.Visible;
        radarTimer.Start();
    }

    private async void RadarClick(object sender, RoutedEventArgs e)
    {
        if (listening) return;
        if (test || IsDemo) { ShowRadarMessage(Loc.T("Demo · Kıyı Işıkları")); return; }
        string? token = MusicRadar.LoadToken();
        listening = true;
        RadarButton.SetResourceReference(BackgroundProperty, "Accent");
        RadarButton.SetResourceReference(ForegroundProperty, "AccentInk");
        var pulse = new DoubleAnimation(1, .45, TimeSpan.FromMilliseconds(520)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever };
        if (animationsEnabled()) RadarButton.BeginAnimation(OpacityProperty, pulse);
        try
        {
            radarTimer.Stop();
            RadarMessage = Loc.T("Dinleniyor…");
            LyricText.Text = RadarMessage;
            LyricText.Visibility = Visibility.Visible;
            byte[] sample = await MusicRadar.CaptureAsync();
            if (!MusicRadar.HasAudio(sample)) { ShowRadarMessage(Loc.T("Çalan ses algılanmadı")); return; }
            RadarMessage = Loc.T("Tanınıyor…");
            LyricText.Text = RadarMessage;
            var result = await MusicRadar.RecognizeAsync(sample, token);
            ShowRadarMessage((result.Found ? "♪ " : "") + result.Message);
            if (result.Found) RadarHistory.Add(result.Artist ?? "", result.Title ?? "");
            if (result.Found && !expanded) ShowNotice(Glyphs.Music, result.Message, milliseconds: 5000);
        }
        catch (Exception error) when (error is COMException or InvalidOperationException or TimeoutException or UnauthorizedAccessException)
        {
            ShowRadarMessage(Loc.T("Sistem sesi kaydedilemedi"));
        }
        finally
        {
            listening = false;
            RadarButton.BeginAnimation(OpacityProperty, null);
            RadarButton.SetResourceReference(BackgroundProperty, "ControlFill");
            RadarButton.SetResourceReference(ForegroundProperty, "Ink");
        }
    }
}
