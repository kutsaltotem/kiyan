using System;
using System.Runtime.InteropServices;

namespace Kiyan;

internal readonly record struct AudioState(int Percent, bool Muted);

internal interface IAudioOutput
{
    AudioState Read();
    void SetLevel(int percent);
    void SetMute(bool muted);
}

internal sealed class WindowsAudio : IAudioOutput
{
    private static readonly Guid EnumeratorId = new("BCDE0395-E52F-467C-8E3D-C4579291692E");

    public AudioState Read() => WithEndpoint(endpoint =>
    {
        endpoint.GetMasterVolumeLevelScalar(out float value);
        endpoint.GetMute(out bool muted);
        return new AudioState(Math.Clamp((int)Math.Round(value * 100), 0, 100), muted);
    });

    public void SetLevel(int percent) => WithEndpoint(endpoint =>
    {
        endpoint.SetMasterVolumeLevelScalar(Math.Clamp(percent, 0, 100) / 100f, IntPtr.Zero);
        return true;
    });

    public void SetMute(bool muted) => WithEndpoint(endpoint =>
    {
        endpoint.SetMute(muted, IntPtr.Zero);
        return true;
    });

    private static T WithEndpoint<T>(Func<IEndpointVolume, T> use)
    {
        var volume = OpenEndpoint<IEndpointVolume>();
        try { return use(volume); }
        finally { Marshal.ReleaseComObject(volume); }
    }

    internal static T OpenEndpoint<T>() where T : class
    {
        var type = Type.GetTypeFromCLSID(EnumeratorId, throwOnError: true)!;
        var enumerator = (IDeviceEnumerator)Activator.CreateInstance(type)!;
        IAudioDevice? device = null;
        try
        {
            const int render = 0;
            const int multimedia = 1;
            const uint allContexts = 23;
            enumerator.GetDefaultAudioEndpoint(render, multimedia, out device);
            Guid interfaceId = typeof(T).GUID;
            device.Activate(ref interfaceId, allContexts, IntPtr.Zero, out var endpoint);
            if (endpoint is T result) return result;
            Marshal.ReleaseComObject(endpoint);
            throw new InvalidCastException("Varsayılan ses çıkışı istenen arabirimi sağlamadı.");
        }
        finally
        {
            if (device is not null) Marshal.ReleaseComObject(device);
            Marshal.ReleaseComObject(enumerator);
        }
    }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDeviceEnumerator
    {
        void EnumAudioEndpoints(int flow, uint mask, out IntPtr devices);
        void GetDefaultAudioEndpoint(int flow, int role, out IAudioDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioDevice
    {
        void Activate(ref Guid id, uint context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object result);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IEndpointVolume
    {
        void RegisterControlChangeNotify(IntPtr notify);
        void UnregisterControlChangeNotify(IntPtr notify);
        void GetChannelCount(out uint count);
        void SetMasterVolumeLevel(float decibels, IntPtr context);
        void SetMasterVolumeLevelScalar(float level, IntPtr context);
        void GetMasterVolumeLevel(out float decibels);
        void GetMasterVolumeLevelScalar(out float level);
        void SetChannelVolumeLevel(uint channel, float decibels, IntPtr context);
        void SetChannelVolumeLevelScalar(uint channel, float level, IntPtr context);
        void GetChannelVolumeLevel(uint channel, out float decibels);
        void GetChannelVolumeLevelScalar(uint channel, out float level);
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool muted, IntPtr context);
        void GetMute([MarshalAs(UnmanagedType.Bool)] out bool muted);
    }
}

internal sealed class DemoAudio : IAudioOutput
{
    private AudioState state = new(54, false);
    public AudioState Read() => state;
    public void SetLevel(int percent) => state = state with { Percent = Math.Clamp(percent, 0, 100) };
    public void SetMute(bool muted) => state = state with { Muted = muted };
}
