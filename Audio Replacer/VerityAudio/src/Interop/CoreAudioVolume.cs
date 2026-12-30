using System;
using System.Runtime.InteropServices;

// IAudioSessionControl / IAudioSessionControl2 / ISimpleAudioVolume.
namespace VerityAudio.Interop
{
    [ComImport, Guid("F4B1A599-7266-4319-A8CA-E70ACB11E8CD"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioSessionControl
    {
        [PreserveSig] int GetState(out int state);

        [PreserveSig]
        int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string displayName);

        [PreserveSig]
        int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string displayName, ref Guid eventContext);

        [PreserveSig]
        int GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string iconPath);

        [PreserveSig]
        int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string iconPath, ref Guid eventContext);

        [PreserveSig] int GetGroupingParam(out Guid groupingId);

        [PreserveSig] int SetGroupingParam(ref Guid groupingId, ref Guid eventContext);

        [PreserveSig] int RegisterAudioSessionNotification(IntPtr client);

        [PreserveSig] int UnregisterAudioSessionNotification(IntPtr client);
    }

    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioSessionControl2 : IAudioSessionControl
    {
        [PreserveSig] new int GetState(out int state);

        [PreserveSig]
        new int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string displayName);

        [PreserveSig]
        new int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string displayName, ref Guid eventContext);

        [PreserveSig]
        new int GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string iconPath);

        [PreserveSig]
        new int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string iconPath, ref Guid eventContext);

        [PreserveSig] new int GetGroupingParam(out Guid groupingId);

        [PreserveSig] new int SetGroupingParam(ref Guid groupingId, ref Guid eventContext);

        [PreserveSig] new int RegisterAudioSessionNotification(IntPtr client);

        [PreserveSig] new int UnregisterAudioSessionNotification(IntPtr client);

        [PreserveSig]
        int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string retVal);

        [PreserveSig]
        int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string retVal);

        [PreserveSig] int GetProcessId(out uint retVal);

        [PreserveSig] int IsSystemSoundsSession();

        [PreserveSig] int SetDuckingPreference(bool optOut);
    }

    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ISimpleAudioVolume
    {
        [PreserveSig] int SetMasterVolume(float levelNorm, ref Guid eventContext);

        [PreserveSig] int GetMasterVolume(out float levelNorm);

        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool isMuted, ref Guid eventContext);

        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool isMuted);
    }

    // Nivel de audio de cada sessao - usado para saber se um programa esta
    // mesmo a produzir som (e nao apenas com o stream aberto).
    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioMeterInformation
    {
        [PreserveSig] int GetPeakValue(out float peak);

        [PreserveSig] int GetMeteringChannelCount(out int channelCount);

        [PreserveSig] int GetChannelsPeakValues(int channelCount, [Out] float[] peakValues);

        [PreserveSig] int QueryHardwareSupport(out int hardwareSupportMask);
    }
}
