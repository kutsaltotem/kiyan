using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;

namespace Kiyan;

internal sealed record OutputDevice(string Id, string Name, bool IsDefault);
internal sealed record AppVolume(uint ProcessId, string Name, float Level, bool Muted, string Endpoint = "")
{
    internal HashSet<string> Instances { get; } = new(StringComparer.Ordinal);

    internal bool Matches(string endpoint, uint pid, string instance) =>
        ProcessId != 0 && ProcessId == pid && Endpoint.Length > 0 && Endpoint == endpoint
        && !string.IsNullOrEmpty(instance) && Instances.Contains(instance);
}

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
        catch (Exception error) when (error is COMException or InvalidOperationException or UnauthorizedAccessException) { return []; }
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
            var list = new Dictionary<uint, AppVolume>();
            string endpoint = device.ID;
            for (int i = 0; i < sessions.Count; i++)
            {
                using var session = sessions[i];
                if (session.IsSystemSoundsSession || session.State == NAudio.CoreAudioApi.Interfaces.AudioSessionState.AudioSessionStateExpired) continue;
                uint pid = session.GetProcessID;
                string instance = session.GetSessionInstanceIdentifier;
                if (pid == 0 || string.IsNullOrEmpty(instance)) continue;
                if (!list.TryGetValue(pid, out var row))
                {
                    string name = session.DisplayName is { Length: > 0 } shown && !shown.StartsWith('@') ? shown : ProcessName(pid);
                    list[pid] = row = new(pid, name, session.SimpleAudioVolume.Volume, session.SimpleAudioVolume.Mute, endpoint);
                }
                row.Instances.Add(instance);
            }
            return list.Values.OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        catch (Exception error) when (error is COMException or InvalidOperationException or UnauthorizedAccessException) { return []; }
    }

    internal static bool SetSessionVolume(AppVolume selected, float level) =>
        UpdateSessions(selected, volume => volume.Volume = Math.Clamp(level, 0f, 1f));

    internal static bool SetSessionMute(AppVolume selected, bool muted) =>
        UpdateSessions(selected, volume => volume.Mute = muted);

    private static bool UpdateSessions(AppVolume selected, Action<SimpleAudioVolume> update)
    {
        if (selected.ProcessId == 0) return false;
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            string endpoint = device.ID;
            if (selected.Endpoint != endpoint) return false;
            var sessions = device.AudioSessionManager.Sessions;
            bool found = false;
            for (int i = 0; i < sessions.Count; i++)
            {
                using var session = sessions[i];
                if (session.IsSystemSoundsSession || session.GetProcessID != selected.ProcessId ||
                    session.State == NAudio.CoreAudioApi.Interfaces.AudioSessionState.AudioSessionStateExpired) continue;
                if (!selected.Matches(endpoint, session.GetProcessID, session.GetSessionInstanceIdentifier)) continue;
                update(session.SimpleAudioVolume);
                found = true;
            }
            return found;
        }
        catch (Exception error) when (error is COMException or InvalidOperationException or UnauthorizedAccessException) { return false; }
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
