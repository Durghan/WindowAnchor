using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace WindowAnchor;

/// <summary>
/// Read-only Windows display identification.
/// WA-302-02A
/// </summary>
public sealed class NativeDisplayIdentityProvider
{
    private const uint QDC_ONLY_ACTIVE_PATHS = 0x00000002;
    private const int ERROR_INSUFFICIENT_BUFFER = 122;

    private const uint DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME = 2;
    private const uint DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME = 1;

    [DllImport("user32.dll")]
    private static extern int GetDisplayConfigBufferSizes(
        uint flags,
        out uint pathCount,
        out uint modeCount);

    [DllImport("user32.dll")]
    private static extern int QueryDisplayConfig(
        uint flags,
        ref uint pathCount,
        [Out] DisplayConfigPathInfo[] paths,
        ref uint modeCount,
        [Out] DisplayConfigModeInfo[] modes,
        IntPtr topologyId);

    [DllImport("user32.dll")]
    private static extern int DisplayConfigGetDeviceInfo(
        ref DisplayConfigTargetDeviceName deviceName);
    [DllImport("user32.dll")]
    private static extern int DisplayConfigGetDeviceInfo(
    ref DisplayConfigSourceDeviceName deviceName);

    [StructLayout(LayoutKind.Sequential)]
    private struct Luid
    {
        public uint LowPart;
        public int HighPart;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rational
    {
        public uint Numerator;
        public uint Denominator;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PathSourceInfo
    {
        public Luid AdapterId;
        public uint Id;
        public uint ModeInfoIdx;
        public uint StatusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PathTargetInfo
    {
        public Luid AdapterId;
        public uint Id;
        public uint ModeInfoIdx;
        public uint OutputTechnology;
        public uint Rotation;
        public uint Scaling;
        public Rational RefreshRate;
        public uint ScanLineOrdering;

        [MarshalAs(UnmanagedType.Bool)]
        public bool TargetAvailable;

        public uint StatusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DisplayConfigPathInfo
    {
        public PathSourceInfo SourceInfo;
        public PathTargetInfo TargetInfo;
        public uint Flags;
    }

    // Native DISPLAYCONFIG_MODE_INFO is 64 bytes.
    [StructLayout(LayoutKind.Explicit, Size = 64)]
    private struct DisplayConfigModeInfo
    {
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DisplayConfigDeviceInfoHeader
    {
        public uint Type;
        public uint Size;
        public Luid AdapterId;
        public uint Id;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayConfigTargetDeviceName
    {
        public DisplayConfigDeviceInfoHeader Header;

        public uint Flags;
        public uint OutputTechnology;

        public ushort EdidManufactureId;
        public ushort EdidProductCodeId;

        public uint ConnectorInstance;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string MonitorFriendlyDeviceName;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string MonitorDevicePath;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayConfigSourceDeviceName
    {
        public DisplayConfigDeviceInfoHeader Header;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string ViewGdiDeviceName;
    }
    public IReadOnlyList<NativeDisplayIdentity> GetActiveDisplays()
    {
        const int maxAttempts = 3;

        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            int result = GetDisplayConfigBufferSizes(
                QDC_ONLY_ACTIVE_PATHS,
                out uint pathCount,
                out uint modeCount);

            if (result != 0)
                throw new Win32Exception(result);

            var paths =
                new DisplayConfigPathInfo[checked((int)pathCount)];

            var modes =
                new DisplayConfigModeInfo[checked((int)modeCount)];

            result = QueryDisplayConfig(
                QDC_ONLY_ACTIVE_PATHS,
                ref pathCount,
                paths,
                ref modeCount,
                modes,
                IntPtr.Zero);

            if (result == ERROR_INSUFFICIENT_BUFFER)
                continue;

            if (result != 0)
                throw new Win32Exception(result);

            var displays = new List<NativeDisplayIdentity>();

            for (int i = 0; i < pathCount; i++)
            {
                var path = paths[i];

                var targetName = new DisplayConfigTargetDeviceName
                {
                    Header = new DisplayConfigDeviceInfoHeader
                    {
                        Type = DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME,

                        Size = (uint)Marshal.SizeOf<
                            DisplayConfigTargetDeviceName>(),

                        AdapterId = path.TargetInfo.AdapterId,
                        Id = path.TargetInfo.Id
                    },

                    MonitorFriendlyDeviceName = string.Empty,
                    MonitorDevicePath = string.Empty
                };

                int nameResult =
                    DisplayConfigGetDeviceInfo(ref targetName);

                bool hasNameInfo = nameResult == 0;

                // WA-302-03B: Resolve Windows display source name.
                var sourceName = new DisplayConfigSourceDeviceName
                {
                    Header = new DisplayConfigDeviceInfoHeader
                    {
                        Type = DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME,

                        Size = (uint)Marshal.SizeOf<
                            DisplayConfigSourceDeviceName>(),

                        AdapterId = path.SourceInfo.AdapterId,
                        Id = path.SourceInfo.Id
                    },

                    ViewGdiDeviceName = string.Empty
                };

                int sourceResult =
                    DisplayConfigGetDeviceInfo(ref sourceName);

                bool hasSourceName = sourceResult == 0;

                displays.Add(new NativeDisplayIdentity
                {
                    SourceDeviceName = hasSourceName
                        ? sourceName.ViewGdiDeviceName
                        : null,
                    AdapterLowPart =
                        path.TargetInfo.AdapterId.LowPart,

                    AdapterHighPart =
                        path.TargetInfo.AdapterId.HighPart,

                    TargetId = path.TargetInfo.Id,

                    SourceId = path.SourceInfo.Id,

                    OutputTechnology =
                        path.TargetInfo.OutputTechnology,

                    FriendlyName = hasNameInfo
                        ? targetName.MonitorFriendlyDeviceName
                        : null,

                    DevicePath = hasNameInfo
                        ? targetName.MonitorDevicePath
                        : null,

                    EdidManufacturerId = hasNameInfo
                        ? targetName.EdidManufactureId
                        : null,

                    EdidProductCodeId = hasNameInfo
                        ? targetName.EdidProductCodeId
                        : null,

                    HasDeviceNameInformation = hasNameInfo
                });
            }

            return displays.AsReadOnly();
        }

        throw new InvalidOperationException(
            "Display configuration changed repeatedly during enumeration.");
    }
}

public sealed class NativeDisplayIdentity
{
    public uint AdapterLowPart { get; init; }
    public string? SourceDeviceName { get; init; }

    public int AdapterHighPart { get; init; }

    public uint TargetId { get; init; }

    public uint SourceId { get; init; }

    public uint OutputTechnology { get; init; }

    public string? FriendlyName { get; init; }

    public string? DevicePath { get; init; }

    public ushort? EdidManufacturerId { get; init; }

    public ushort? EdidProductCodeId { get; init; }

    public bool HasDeviceNameInformation { get; init; }
}