using System.Windows.Forms;

namespace WindowAnchor;

/// <summary>
/// Enumerates active Windows desktop screens using Windows Forms.
/// This is not a physical-monitor identity provider: hardware-specific fields
/// remain unknown until the display-configuration API tasks are implemented.
/// </summary>
public sealed class ScreenMonitorProvider : IMonitorProvider
{
    public IReadOnlyList<MonitorInfo> GetActiveMonitors()
    {
        try
        {
            var screens = Screen.AllScreens;
            if (screens is null)
                throw new MonitorEnumerationException("Windows returned no screen array.");

            var monitors = new MonitorInfo[screens.Length];
            for (int i = 0; i < screens.Length; i++)
            {
                Screen screen = screens[i];
                monitors[i] = new MonitorInfo
                {
                    DeviceName = screen.DeviceName ?? string.Empty,
                    FriendlyName = screen.DeviceName ?? string.Empty,
                    IsActive = true,
                    IsPrimary = screen.Primary,
                    Bounds = screen.Bounds,
                    WorkingArea = screen.WorkingArea,
                    // Unknown, not inferred from Windows display numbering.
                    IsInternal = null,
                    Manufacturer = null,
                    Model = null,
                    SerialNumber = null,
                    DevicePath = null,
                    ScalingPercent = null,
                    RefreshRate = null
                };
            }

            // Do not expose the mutable array returned by our implementation.
            return Array.AsReadOnly(monitors);
        }
        catch (MonitorEnumerationException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new MonitorEnumerationException(
                "Unable to enumerate active Windows displays.", ex);
        }
    }
}
