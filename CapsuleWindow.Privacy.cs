using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Threading;

namespace Kiyan;

/// <summary>Mikrofon / kamera kullanım noktaları (iOS'taki turuncu ve yeşil nokta) ve mikrofonu sessize alma.</summary>
public partial class CapsuleWindow
{
    private readonly DispatcherTimer privacyTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) };
    private DeviceUse lastUse = new(false, false, null, null);

    internal DeviceUse DeviceUse => lastUse;

    private void InitializePrivacy()
    {
        privacyTimer.Tick += (_, _) => CheckPrivacy();
        Loaded += (_, _) => UpdatePrivacyTimer();
        Closed += (_, _) => privacyTimer.Stop();
    }

    private void UpdatePrivacyTimer()
    {
        privacyTimer.IsEnabled = preferences.PrivacyDots && !IsDemo;
        if (!privacyTimer.IsEnabled) ApplyDeviceUse(new(false, false, null, null), announce: false);
        else CheckPrivacy();
    }

    private void CheckPrivacy() => ApplyDeviceUse(PrivacySignals.Read(CameraMirrorWindow.IsOpen), announce: true);

    /// <summary>Öz test de bunu doğrudan çağırır.</summary>
    internal void ApplyDeviceUse(DeviceUse use, bool announce)
    {
        var previous = lastUse;
        lastUse = use;
        MicDot.Visibility = use.Microphone ? Visibility.Visible : Visibility.Collapsed;
        CamDot.Visibility = use.Camera ? Visibility.Visible : Visibility.Collapsed;
        MicDot.ToolTip = use.MicrophoneApp is { } mic ? Loc.T("Mikrofon kullanımda") + " · " + mic : null;
        CamDot.ToolTip = use.CameraApp is { } cam ? Loc.T("Kamera kullanımda") + " · " + cam : null;
        AutomationProperties.SetName(MicDot, MicDot.ToolTip as string ?? Loc.T("Mikrofon kullanımda"));
        AutomationProperties.SetName(CamDot, CamDot.ToolTip as string ?? Loc.T("Kamera kullanımda"));
        if (!announce) return;
        if (use.Camera && !previous.Camera)
            ShowNotice(Glyphs.Camera, Loc.T("Kamera kullanımda") + Suffix(use.CameraApp), milliseconds: 3000);
        else if (use.Microphone && !previous.Microphone)
            ShowNotice(Glyphs.Mic, Loc.T("Mikrofon kullanımda") + Suffix(use.MicrophoneApp) + Loc.T(" · tıkla: sessize al"), milliseconds: 3000,
                onClick: () => { Expand(false); SetMicrophoneMuted(true); });

        static string Suffix(string? app) => app is null ? "" : " · " + (app.Length > 18 ? app[..18] + "…" : app);
    }

    private bool demoMicMuted;
    private bool? displayedMicMuted;

    private void ToggleMicrophone(object sender, RoutedEventArgs e)
    {
        if ((displayedMicMuted ?? MicrophoneMuted) is { } muted) SetMicrophoneMuted(!muted);
        else ShowMicError();
    }

    internal void SetMicrophoneMuted(bool desired)
    {
        bool? muted = IsDemo ? demoMicMuted = desired : Microphone.SetMuted(desired);
        if (muted is null) { ShowMicError(); return; }
        UpdateMicButton(muted.Value);
        if (!expanded) ShowNotice(muted.Value ? Glyphs.MicOff : Glyphs.Mic, muted.Value ? Loc.T("Mikrofon kapalı") : Loc.T("Mikrofon açık"));
    }

    private void ShowMicError()
    {
        displayedMicMuted = null;
        string message = Loc.T("Mikrofon bulunamadı");
        AutomationProperties.SetItemStatus(MicButton, message);
        MicButton.ToolTip = message;
        if (!expanded) ShowNotice(Glyphs.MicOff, message);
        else TrackDetail.Text = message;
    }

    private void UpdateMicButton(bool muted)
    {
        displayedMicMuted = muted;
        string action = Loc.T(muted ? "Mikrofonu aç" : "Mikrofonu sessize al");
        MicButton.ToolTip = action;
        AutomationProperties.SetName(MicButton, action);
        Ui.SetIcon(MicButton, Glyphs.Parse(muted ? Glyphs.MicOff : Glyphs.Mic));
        MicButton.SetResourceReference(ForegroundProperty, muted ? "Danger" : "Ink");
        AutomationProperties.SetItemStatus(MicButton, muted ? Loc.T("Kapalı") : Loc.T("Açık"));
    }

    internal bool? MicrophoneMuted => IsDemo ? demoMicMuted : Microphone.Muted;

    /// <summary>Ses paneli açılınca mikrofon düğmesinin durumunu tazeler.</summary>
    private void RefreshMicButton()
    {
        if (MicrophoneMuted is { } muted) UpdateMicButton(muted);
    }
}
