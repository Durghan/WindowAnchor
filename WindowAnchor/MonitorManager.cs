using System.Diagnostics;

namespace WindowAnchor;

/// <summary>
/// Maintains a last-known-good snapshot of active displays. Does not change
/// window positions, lock states, or Windows display configuration.
/// Display change subscriptions are added separately in WA-301-05.
/// </summary>
public sealed class MonitorManager : IMonitorManager
{
    private readonly IMonitorProvider provider;
    private readonly object sync = new();
    private IReadOnlyList<MonitorInfo> activeMonitors = Array.Empty<MonitorInfo>();
    private bool disposed;

    public event EventHandler<MonitorsChangedEventArgs>? MonitorsChanged;

    public MonitorManager(IMonitorProvider provider)
    {
        this.provider = provider ?? throw new ArgumentNullException(nameof(provider));
    }

    public IReadOnlyList<MonitorInfo> ActiveMonitors
    {
        get { lock (sync) return activeMonitors; }
    }

    /// <summary>
    /// Queries the provider and publishes a change only when monitor contents
    /// differ. A failed query preserves the previous valid snapshot.
    /// </summary>
    public void Refresh()
    {
        MonitorsChangedEventArgs? change = null;
        EventHandler<MonitorsChangedEventArgs>? handlers = null;
        lock (sync)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            IReadOnlyList<MonitorInfo> result;
            try
            {
                result = provider.GetActiveMonitors()
                    ?? throw new MonitorEnumerationException("Monitor provider returned null.");
                if (result.Any(m => m is null))
                    throw new MonitorEnumerationException("Monitor provider returned a null entry.");
            }
            catch (Exception ex)
            {
                // Never treat a failed query as a monitor disconnection.
                Debug.WriteLine($"WindowAnchor monitor refresh failed: {ex}");
                return;
            }

            // Copy the provider result and sort by device name so enumeration
            // order alone does not trigger a configuration-change event.
            var next = Array.AsReadOnly(result
                .OrderBy(m => m.DeviceName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(m => m.Bounds.X)
                .ThenBy(m => m.Bounds.Y)
                .ToArray());

            if (activeMonitors.SequenceEqual(next)) return;
            var previous = activeMonitors;
            activeMonitors = next;
            change = new MonitorsChangedEventArgs(previous, next, DateTimeOffset.UtcNow);
            handlers = MonitorsChanged;
        }

        // User handlers run outside the lock, so they may query or refresh
        // the manager without deadlocking. Isolate failures per subscriber.
        if (change is not null && handlers is not null)
        {
            foreach (EventHandler<MonitorsChangedEventArgs> handler in handlers.GetInvocationList())
            {
                try { handler(this, change); }
                catch (Exception ex) { Debug.WriteLine($"WindowAnchor monitor subscriber failed: {ex}"); }
            }
        }
    }

    public void Dispose()
    {
        lock (sync)
        {
            if (disposed) return;
            disposed = true;
            MonitorsChanged = null;
        }
        // The provider is caller-owned. WA-301-05 will add subscriptions
        // and their cleanup without changing this ownership contract.
    }
}
