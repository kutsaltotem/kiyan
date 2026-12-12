using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using NAudio.CoreAudioApi;

namespace Kiyan;

internal sealed record DeviceUse(bool Microphone, bool Camera, string? MicrophoneApp, string? CameraApp);

/// <summary>
/// Windows'un kendi gizlilik kaydından (CapabilityAccessManager) mikrofonu ve kamerayı şu an kullanan uygulamaları okur.
/// LastUsedTimeStop = 0 ve LastUsedTimeStart > 0 ise kullanım sürüyor demektir. Yönetici izni gerekmez, yalnız okunur.
/// </summary>
internal static class PrivacySignals
{
    private const string Root = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\";

    internal static DeviceUse Read(bool ownCamera = false)
    {
        // Yeni Windows sürümleri (ör. 26320) bu kayıt alanını artık güncellemiyor; mikrofon için asıl kaynak ses sistemidir.
        string? mic = CaptureApp() ?? ActiveApp("microphone");
        string? cam = ActiveApp("webcam") ?? (ownCamera ? "Kiyan" : null);
        return new(mic is not null, cam is not null, mic, cam);
    }

    /// <summary>
    /// Mikrofondan şu an ses alan uygulama: etkin kayıt aygıtlarındaki etkin ses oturumları (WASAPI). Kayıt defterine
    /// bağlı değildir, her Windows sürümünde çalışır.
    /// </summary>
    internal static string? CaptureApp()
    {
        try
        {
            using var devices = new MMDeviceEnumerator();
            foreach (var device in devices.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
            {
                using (device)
                {
                    var manager = device.AudioSessionManager;
                    manager.RefreshSessions();
                    var sessions = manager.Sessions;
                    for (int i = 0; i < sessions.Count; i++)
                    {
                        using var session = sessions[i];
                        if (session.State != NAudio.CoreAudioApi.Interfaces.AudioSessionState.AudioSessionStateActive || session.IsSystemSoundsSession) continue;
                        return ProcessName((int)session.GetProcessID) ?? device.FriendlyName;
                    }
                }
            }
        }
        catch (Exception error) when (error is System.Runtime.InteropServices.COMException or InvalidOperationException or InvalidCastException) { }
        return null;
    }

    private static string? ProcessName(int id)
    {
        if (id <= 0) return null;
        try { using var process = System.Diagnostics.Process.GetProcessById(id); return process.ProcessName; }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException) { return null; }
    }

    private static string? ActiveApp(string capability)
    {
        try
        {
            using var store = Registry.CurrentUser.OpenSubKey(Root + capability);
            if (store is null) return null;
            foreach (var (name, key) in Entries(store))
            {
                using (key)
                {
                    if (key.GetValue("LastUsedTimeStop") is long stop && stop == 0
                        && key.GetValue("LastUsedTimeStart") is long start && start > 0)
                        return name;
                }
            }
        }
        catch (Exception error) when (error is UnauthorizedAccessException or System.Security.SecurityException or IOException) { }
        return null;
    }

    private static IEnumerable<(string Name, RegistryKey Key)> Entries(RegistryKey store)
    {
        foreach (var packaged in store.GetSubKeyNames().Where(name => name != "NonPackaged"))
            if (store.OpenSubKey(packaged) is { } key) yield return (FriendlyPackage(packaged), key);
        using var classic = store.OpenSubKey("NonPackaged");
        if (classic is null) yield break;
        foreach (var path in classic.GetSubKeyNames())
            if (classic.OpenSubKey(path) is { } key) yield return (Path.GetFileNameWithoutExtension(path.Replace('#', '\\')), key);
    }

    private static string FriendlyPackage(string family)
    {
        string name = family.Split('_')[0];
        int dot = name.LastIndexOf('.');
        return dot >= 0 && dot < name.Length - 1 ? name[(dot + 1)..] : name;
    }
}

/// <summary>Varsayılan iletişim mikrofonunun sessiz durumu (Core Audio).</summary>
internal static class Microphone
{
    internal static bool? Muted
    {
        get
        {
            try
            {
                using var devices = new MMDeviceEnumerator();
                using var device = devices.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications);
                return device.AudioEndpointVolume.Mute;
            }
            catch (Exception error) when (error is System.Runtime.InteropServices.COMException or InvalidOperationException or UnauthorizedAccessException) { return null; }
        }
    }

    internal static bool? SetMuted(bool muted)
    {
        try
        {
            using var devices = new MMDeviceEnumerator();
            using var device = devices.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications);
            device.AudioEndpointVolume.Mute = muted;
            return device.AudioEndpointVolume.Mute;
        }
        catch (Exception error) when (error is System.Runtime.InteropServices.COMException or InvalidOperationException or UnauthorizedAccessException) { return null; }
    }
}
