using System.Collections.ObjectModel;

namespace WindowAnchor;

/// <summary>
/// Immutable before/after monitor snapshots published by MonitorManager.
/// </summary>
public sealed class MonitorsChangedEventArgs : EventArgs
{
    public IReadOnlyList<MonitorInfo> PreviousMonitors { get; }
    public IReadOnlyList<MonitorInfo> CurrentMonitors { get; }
    public DateTimeOffset TimestampUtc { get; }

    public MonitorsChangedEventArgs(
        IEnumerable<MonitorInfo> previousMonitors,
        IEnumerable<MonitorInfo> currentMonitors,
        DateTimeOffset timestampUtc)
    {
        ArgumentNullException.ThrowIfNull(previousMonitors);
        ArgumentNullException.ThrowIfNull(currentMonitors);
        if (timestampUtc.Offset != TimeSpan.Zero)
            throw new ArgumentException("Timestamp must be in UTC.", nameof(timestampUtc));

        // Copy both collections so later modifications to the inputs cannot alter
        // a published event. MonitorInfo is an immutable record.
        PreviousMonitors = Array.AsReadOnly(previousMonitors.ToArray());
        CurrentMonitors = Array.AsReadOnly(currentMonitors.ToArray());
        TimestampUtc = timestampUtc;
    }
}
