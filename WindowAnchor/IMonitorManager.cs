namespace WindowAnchor;

/// <summary>Read-only access to the most recent successfully queried active monitors.</summary>
public interface IMonitorManager : IDisposable
{
    IReadOnlyList<MonitorInfo> ActiveMonitors { get; }
    void Refresh();
    event EventHandler<MonitorsChangedEventArgs>? MonitorsChanged;
}
