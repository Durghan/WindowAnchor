using System;
using System.Collections.Generic;

namespace WindowAnchor;

public sealed class HomeLayout
{
    public int SchemaVersion { get; set; } = 1;

    public DateTime SavedAtUtc { get; set; }

    public List<HomeMonitor> Monitors { get; set; } = new();

    public List<HomeWindow> Windows { get; set; } = new();
}

public sealed class HomeMonitor
{
    public string DeviceName { get; set; } = "";

    public string? DevicePath { get; set; }

    public string? FriendlyName { get; set; }

    public ushort? EdidManufacturerId { get; set; }

    public ushort? EdidProductCodeId { get; set; }

    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }

    public bool IsPrimary { get; set; }
}

public sealed class HomeWindow
{
    public string ApplicationPath { get; set; } = "";

    public string WindowTitle { get; set; } = "";

    public string MonitorDeviceName { get; set; } = "";

    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }

    public bool WasLocked { get; set; }
}