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

    internal static DeviceUse Read()
    {
        string? mic = ActiveApp("microphone");
        string? cam = ActiveApp("webcam");
        return new(mic is not null, cam is not null, mic, cam);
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
            catch (Exception error) when (error is System.Runtime.InteropServices.COMException or InvalidOperationException) { return null; }
        }
    }

    internal static bool? Toggle()
    {
        try
        {
            using var devices = new MMDeviceEnumerator();
            using var device = devices.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications);
            device.AudioEndpointVolume.Mute = !device.AudioEndpointVolume.Mute;
            return device.AudioEndpointVolume.Mute;
        }
        catch (Exception error) when (error is System.Runtime.InteropServices.COMException or InvalidOperationException) { return null; }
    }
}
