using System.Diagnostics;
using Microsoft.Win32;

namespace WindowAnchor;

/// <summary>
/// Maintains a last-known-good snapshot of active displays. Does not change
/// window positions, lock states, or Windows display configuration.
/// Display change notifications are subscribed through StartWatching().
/// </summary>
public sealed class MonitorManager : IMonitorManager
{
    private readonly IMonitorProvider provider;
    private readonly object sync = new();
    private IReadOnlyList<MonitorInfo> activeMonitors = Array.Empty<MonitorInfo>();
    private bool disposed;
    private readonly SynchronizationContext? ownerContext;
    private readonly int ownerThreadId;
    private bool subscribed;
    private int pendingDisplayRefresh;

    public event EventHandler<MonitorsChangedEventArgs>? MonitorsChanged;

    public MonitorManager(IMonitorProvider provider)
    {
        this.provider = provider ?? throw new ArgumentNullException(nameof(provider));
        ownerContext = SynchronizationContext.Current;
        ownerThreadId = Environment.CurrentManagedThreadId;
    }

    /// <summary>
    /// Begin listening for Windows display changes. Call on the UI thread after
    /// its message loop is running. No window or display state is changed.
    /// </summary>
    public void StartWatching()
    {
        lock (sync)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (subscribed) return;
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            subscribed = true;
        }
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        lock (sync) { if (disposed || !subscribed) return; }
        // Collapse bursts of duplicate Windows notifications into one pending refresh.
        if (Interlocked.Exchange(ref pendingDisplayRefresh, 1) != 0) return;
        void RefreshOnOwnerThread(object? state)
        {
            Interlocked.Exchange(ref pendingDisplayRefresh, 0);
            lock (sync) { if (disposed) return; }
            try { Refresh(); }
            catch (ObjectDisposedException) { /* shutdown race */ }
            catch (Exception ex) { Debug.WriteLine($"WindowAnchor display event refresh failed: {ex}"); }
        }
        try
        {
            if (ownerContext is not null)
                ownerContext.Post(RefreshOnOwnerThread, null);
            else if (Environment.CurrentManagedThreadId == ownerThreadId)
                RefreshOnOwnerThread(null);
            else
            {
                // Without a captured UI context, refresh on a worker thread.
                // Production integration should construct the manager on the UI thread.
                ThreadPool.QueueUserWorkItem(RefreshOnOwnerThread);
            }
        }
        catch (Exception ex)
        {
            Interlocked.Exchange(ref pendingDisplayRefresh, 0);
            Debug.WriteLine($"WindowAnchor failed to dispatch display event: {ex}");
        }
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
            if (subscribed)
            {
                SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
                subscribed = false;
            }
            MonitorsChanged = null;
        }
        // Provider ownership remains with the caller. No event subscriptions remain.
    }
}
