namespace WindowAnchor;

public enum RestorationStatus
{
    Eligible,
    Ineligible,
    Unknown
}

public sealed record RestorationEligibilityResult(
    RestorationStatus Status,
    string Reason);

/// <summary>
/// Determines whether restoring a saved Home Layout is safe.
/// This component never moves windows.
/// </summary>
public sealed class HomeRestorationEligibility
{
    public RestorationEligibilityResult Check(
    HomeLayout? layout,
    IReadOnlyList<NativeDisplayIdentity>? currentDisplays = null,
    IReadOnlyList<MonitorInfo>? currentMonitors = null)
    {
        if (layout is null)
        {
            return new RestorationEligibilityResult(
                RestorationStatus.Ineligible,
                "No saved Home Layout exists.");
        }
        if (layout.Monitors is null || layout.Monitors.Count == 0)
        {
            return new RestorationEligibilityResult(
                RestorationStatus.Ineligible,
                "Saved Home Layout contains no monitors.");
        }
        if (layout.Monitors.Any(m =>
            string.IsNullOrWhiteSpace(m.DevicePath)))
        {
            return new RestorationEligibilityResult(
                RestorationStatus.Unknown,
                "Saved Home Layout has incomplete physical monitor identities.");
        }
        var uniquePaths = layout.Monitors
            .Select(m => m.DevicePath!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (uniquePaths.Count != layout.Monitors.Count)
        {
            return new RestorationEligibilityResult(
                RestorationStatus.Unknown,
                "Saved Home Layout contains duplicate monitor identities.");
        }
        if (layout.Monitors.Any(m =>
    m.Width <= 0 || m.Height <= 0))
        {
            return new RestorationEligibilityResult(
                RestorationStatus.Ineligible,
                "Saved Home Layout contains invalid monitor dimensions.");
        }
        if (layout.Windows is null || layout.Windows.Count == 0)
        {
            return new RestorationEligibilityResult(
                RestorationStatus.Ineligible,
                "Saved Home Layout contains no windows.");
        }
        if (layout.Windows.Any(w =>
    w.Width <= 0 || w.Height <= 0))
        {
            return new RestorationEligibilityResult(
                RestorationStatus.Ineligible,
                "Saved Home Layout contains invalid window dimensions.");
        }
        if (layout.Windows.Any(w =>
    string.IsNullOrWhiteSpace(w.ApplicationPath)))
        {
            return new RestorationEligibilityResult(
                RestorationStatus.Ineligible,
                "Saved Home Layout contains windows without application identities.");
        }
        if (layout.Windows.Any(w =>
    string.IsNullOrWhiteSpace(w.MonitorDeviceName)))
        {
            return new RestorationEligibilityResult(
                RestorationStatus.Ineligible,
                "Saved Home Layout contains windows without monitor assignments.");
        }
        // Every saved window must reference a saved monitor.
        var savedMonitorNames = layout.Monitors
            .Select(m => m.DeviceName)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (layout.Windows.Any(w =>
            !savedMonitorNames.Contains(w.MonitorDeviceName)))
        {
            return new RestorationEligibilityResult(
                RestorationStatus.Ineligible,
                "A saved window references an unknown monitor.");
        }

        // Current monitor information is required.
        if (currentDisplays is null || currentMonitors is null)
        {
            return new RestorationEligibilityResult(
                RestorationStatus.Unknown,
                "Current monitor configuration has not been verified.");
        }

        // Match physical monitor identities.
        var currentByPath = currentDisplays
            .Where(d => !string.IsNullOrWhiteSpace(d.DevicePath))
            .GroupBy(d => d.DevicePath!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => g.First(),
                StringComparer.OrdinalIgnoreCase);

        if (currentByPath.Count != currentDisplays.Count)
        {
            return new RestorationEligibilityResult(
                RestorationStatus.Unknown,
                "Current physical monitor identities are incomplete or duplicated.");
        }

        var savedPaths = layout.Monitors
            .Select(m => m.DevicePath!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (!savedPaths.SetEquals(currentByPath.Keys))
        {
            return new RestorationEligibilityResult(
                RestorationStatus.Ineligible,
                "Current physical monitors do not match Home Layout.");
        }
        // Verify each physical monitor is associated with the correct
        // Windows display name before allowing restoration.
        foreach (var saved in layout.Monitors)
        {
            var currentDisplay = currentDisplays.FirstOrDefault(d =>
                string.Equals(
                    d.DevicePath,
                    saved.DevicePath,
                    StringComparison.OrdinalIgnoreCase));

            if (currentDisplay is null ||
                string.IsNullOrWhiteSpace(currentDisplay.SourceDeviceName))
            {
                return new RestorationEligibilityResult(
                    RestorationStatus.Unknown,
                    "Physical monitor-to-display mapping is incomplete.");
            }

            if (!string.Equals(
                currentDisplay.SourceDeviceName,
                saved.DeviceName,
                StringComparison.OrdinalIgnoreCase))
            {
                return new RestorationEligibilityResult(
                    RestorationStatus.Ineligible,
                    "Physical monitor-to-display mapping differs from Home Layout.");
            }
        }
        // Verify monitor geometry and primary display assignments.
        var currentByName = currentMonitors
            .GroupBy(m => m.DeviceName, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => g.First(),
                StringComparer.OrdinalIgnoreCase);

        if (currentByName.Count != layout.Monitors.Count ||
            currentByName.Count != currentMonitors.Count)
        {
            return new RestorationEligibilityResult(
                RestorationStatus.Unknown,
                "Current monitor arrangement cannot be verified.");
        }

        foreach (var saved in layout.Monitors)
        {
            if (!currentByName.TryGetValue(saved.DeviceName, out var current))
            {
                return new RestorationEligibilityResult(
                    RestorationStatus.Ineligible,
                    "Current monitor arrangement differs from Home Layout.");
            }

            if (saved.X != current.Bounds.X ||
                saved.Y != current.Bounds.Y ||
                saved.Width != current.Bounds.Width ||
                saved.Height != current.Bounds.Height ||
                saved.IsPrimary != current.IsPrimary)
            {
                return new RestorationEligibilityResult(
                    RestorationStatus.Ineligible,
                    "Current monitor geometry differs from Home Layout.");
            }
        }

        return new RestorationEligibilityResult(
            RestorationStatus.Eligible,
            "Home Layout monitor configuration verified.");
    }
}