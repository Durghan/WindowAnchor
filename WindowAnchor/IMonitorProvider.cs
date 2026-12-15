namespace WindowAnchor;

/// <summary>
/// Read-only source of active monitor snapshots. Implementations must not change
/// display settings, window placement, or WindowAnchor lock state.
/// </summary>
public interface IMonitorProvider
{
    /// <summary>
    /// Gets the monitors currently active in the Windows desktop configuration.
    /// An empty collection means a successful query found no active monitors.
    /// </summary>
    /// <returns>A non-null snapshot of active monitors.</returns>
    /// <exception cref="MonitorEnumerationException">
    /// Thrown if monitor enumeration fails. Callers must retain their last known
    /// good snapshot instead of interpreting this failure as disconnection.
    /// </exception>
    IReadOnlyList<MonitorInfo> GetActiveMonitors();
}
