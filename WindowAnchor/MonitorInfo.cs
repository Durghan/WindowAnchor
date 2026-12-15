using System.Drawing;

namespace WindowAnchor;

/// <summary>
/// An immutable snapshot of one display. Hardware identity fields may be unavailable
/// until the native display APIs are integrated in later WA-301 tasks.
/// </summary>
public sealed record MonitorInfo
{
    public string DeviceName { get; init; } = string.Empty;
    public string FriendlyName { get; init; } = string.Empty;
    public string? Manufacturer { get; init; }
    public string? Model { get; init; }
    public string? SerialNumber { get; init; }
    public string? DevicePath { get; init; }
    public bool IsActive { get; init; }
    public bool IsPrimary { get; init; }
    // Null means Windows has not supplied enough evidence to classify the display.
    public bool? IsInternal { get; init; }
    public Rectangle Bounds { get; init; }
    public Rectangle WorkingArea { get; init; }
    public int? ScalingPercent { get; init; }
    public double? RefreshRate { get; init; }
}
