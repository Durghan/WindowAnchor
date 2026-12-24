namespace WindowAnchor;

/// <summary>
/// Describes a saved window that could be restored.
/// This class never moves windows.
/// </summary>
public sealed class HomeRestorationPreview
{
    public string ApplicationPath { get; init; } = "";

    public string WindowTitle { get; init; } = "";

    public string MonitorDeviceName { get; init; } = "";

    public int X { get; init; }
    public int Y { get; init; }
    public int Width { get; init; }
    public int Height { get; init; }

    public bool WasLocked { get; init; }
}