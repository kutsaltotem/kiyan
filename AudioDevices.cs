using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;

namespace Kiyan;

internal sealed record OutputDevice(string Id, string Name, bool IsDefault);
internal sealed record AppVolume(uint ProcessId, string Name, float Level, bool Muted);

/// <summary>Ses çıkışı seçimi (IPolicyConfig) ve uygulama başına ses (Core Audio oturumları).</summary>
internal static class AudioDevices
{
    internal static IReadOnlyList<OutputDevice> Outputs()
    {
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            string? current = null;
            try { using var d = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia); current = d.ID; }
            catch (COMException) { }
            return enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active)
                .Select(device => { using (device) return new OutputDevice(device.ID, device.FriendlyName, device.ID == current); })
                .ToList();
        }
        catch (Exception error) when (error is COMException or InvalidOperationException) { return []; }
    }

    /// <summary>Varsayılan çıkışı üç rol için de değiştirir. Belgelenmemiş ama Windows 7'den beri kararlı IPolicyConfig.</summary>
    internal static bool SetDefault(string id)
    {
        try
        {
            var config = (IPolicyConfig)new PolicyConfigClient();
            try
            {
                for (int role = 0; role < 3; role++) Marshal.ThrowExceptionForHR(config.SetDefaultEndpoint(id, role));
                return true;
            }
            finally { Marshal.ReleaseComObject(config); }
        }
        catch (Exception error) when (error is COMException or InvalidCastException or ArgumentException)
        {
            AppLog.Error("Ses çıkışı değiştirilemedi", error);
            return false;
        }
    }

    internal static IReadOnlyList<AppVolume> Sessions()
    {
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            var sessions = device.AudioSessionManager.Sessions;
            var list = new List<AppVolume>();
            for (int i = 0; i < sessions.Count; i++)
            {
                var session = sessions[i];
                if (session.IsSystemSoundsSession || session.State == NAudio.CoreAudioApi.Interfaces.AudioSessionState.AudioSessionStateExpired) continue;
                uint pid = session.GetProcessID;
                string name = session.DisplayName is { Length: > 0 } shown && !shown.StartsWith('@') ? shown : ProcessName(pid);
                if (list.Any(item => item.ProcessId == pid)) continue;
                list.Add(new(pid, name, session.SimpleAudioVolume.Volume, session.SimpleAudioVolume.Mute));
            }
            return list.OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        catch (Exception error) when (error is COMException or InvalidOperationException) { return []; }
    }

    internal static void SetSessionVolume(uint processId, float level) =>
        UpdateSessions(processId, volume => volume.Volume = Math.Clamp(level, 0f, 1f));

    internal static bool SetSessionMute(uint processId, bool muted) =>
        UpdateSessions(processId, volume => volume.Mute = muted);

    private static bool UpdateSessions(uint processId, Action<SimpleAudioVolume> update)
    {
        if (processId == 0) return false;
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            var sessions = device.AudioSessionManager.Sessions;
            bool found = false;
            for (int i = 0; i < sessions.Count; i++)
            {
                var session = sessions[i];
                if (session.IsSystemSoundsSession || session.GetProcessID != processId ||
                    session.State == NAudio.CoreAudioApi.Interfaces.AudioSessionState.AudioSessionStateExpired) continue;
                update(session.SimpleAudioVolume);
                found = true;
            }
            return found;
        }
        catch (Exception error) when (error is COMException or InvalidOperationException) { return false; }
    }

    private static string ProcessName(uint pid)
    {
        try
        {
            using var process = Process.GetProcessById((int)pid);
            try
            {
                if (process.MainModule?.FileVersionInfo.FileDescription is { Length: > 0 } description) return description;
            }
            catch (System.ComponentModel.Win32Exception) { } // korumalı / yükseltilmiş süreç: yalnız adı okunur
            return process.ProcessName;
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException)
        {
            return $"PID {pid}";
        }
    }

    [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")]
    private class PolicyConfigClient { }

    [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPolicyConfig
    {
        [PreserveSig] int GetMixFormat(string id, IntPtr format);
        [PreserveSig] int GetDeviceFormat(string id, int defaultFormat, IntPtr format);
        [PreserveSig] int ResetDeviceFormat(string id);
        [PreserveSig] int SetDeviceFormat(string id, IntPtr endpointFormat, IntPtr mixFormat);
        [PreserveSig] int GetProcessingPeriod(string id, int defaultPeriod, IntPtr defaultPeriodOut, IntPtr minimumPeriod);
        [PreserveSig] int SetProcessingPeriod(string id, IntPtr period);
        [PreserveSig] int GetShareMode(string id, IntPtr mode);
        [PreserveSig] int SetShareMode(string id, IntPtr mode);
        [PreserveSig] int GetPropertyValue(string id, IntPtr key, IntPtr value);
        [PreserveSig] int SetPropertyValue(string id, IntPtr key, IntPtr value);
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
        [PreserveSig] int SetEndpointVisibility(string id, int visible);
    }
}
