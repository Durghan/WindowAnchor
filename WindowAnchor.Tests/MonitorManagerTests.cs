using System;
using System.Collections.Generic;
using WindowAnchor;
using Xunit;

namespace WindowAnchor.Tests;

public class MonitorManagerTests
{
    private static MonitorInfo Display(string name) => new()
    {
        DeviceName = name,
        IsActive = true
    };

    [Fact]
    public void NewManager_StartsWithEmptySnapshot()
    {
        using var manager = new MonitorManager(new FakeMonitorProvider());
        Assert.Empty(manager.ActiveMonitors);
    }

    [Fact]
    public void Refresh_DetectsTwoMonitors()
    {
        var provider = new FakeMonitorProvider
        {
            Monitors = new[] { Display("DISPLAY1"), Display("DISPLAY2") }
        };
        using var manager = new MonitorManager(provider);
        manager.Refresh();
        Assert.Equal(2, manager.ActiveMonitors.Count);
    }

    [Fact]
    public void Refresh_UnchangedConfiguration_DoesNotNotifyTwice()
    {
        var provider = new FakeMonitorProvider { Monitors = new[] { Display("DISPLAY1") } };
        using var manager = new MonitorManager(provider);
        int notifications = 0;
        manager.MonitorsChanged += (_, _) => notifications++;
        manager.Refresh();
        manager.Refresh();
        Assert.Equal(1, notifications);
    }

    [Fact]
    public void Refresh_Disconnection_RemovesMonitorAndRaisesEvent()
    {
        var provider = new FakeMonitorProvider
        {
            Monitors = new[] { Display("DISPLAY1"), Display("DISPLAY2") }
        };
        using var manager = new MonitorManager(provider);
        manager.Refresh();
        MonitorsChangedEventArgs? change = null;
        manager.MonitorsChanged += (_, e) => change = e;

        provider.Monitors = new[] { Display("DISPLAY1") };
        manager.Refresh();

        Assert.Single(manager.ActiveMonitors);
        Assert.NotNull(change);
        Assert.Equal(2, change.PreviousMonitors.Count);
        Assert.Single(change.CurrentMonitors);
        Assert.Equal("DISPLAY1", change.CurrentMonitors[0].DeviceName);
    }

    [Fact]
    public void Refresh_Reconnection_RestoresMonitorAndRaisesEvent()
    {
        var provider = new FakeMonitorProvider { Monitors = new[] { Display("DISPLAY1") } };
        using var manager = new MonitorManager(provider);
        manager.Refresh();
        int notifications = 0;
        manager.MonitorsChanged += (_, _) => notifications++;

        provider.Monitors = new[] { Display("DISPLAY1"), Display("DISPLAY2") };
        manager.Refresh();

        Assert.Equal(2, manager.ActiveMonitors.Count);
        Assert.Equal(1, notifications);
        Assert.Contains(manager.ActiveMonitors, m => m.DeviceName == "DISPLAY2");
    }

    [Fact]
    public void Refresh_EnumerationFailure_PreservesLastGoodSnapshot()
    {
        var provider = new FakeMonitorProvider { Monitors = new[] { Display("DISPLAY1") } };
        using var manager = new MonitorManager(provider);
        manager.Refresh();
        int notifications = 0;
        manager.MonitorsChanged += (_, _) => notifications++;

        provider.ThrowOnRead = true;
        manager.Refresh();

        Assert.Single(manager.ActiveMonitors);
        Assert.Equal("DISPLAY1", manager.ActiveMonitors[0].DeviceName);
        Assert.Equal(0, notifications);
    }

    [Fact]
    public void Refresh_ThrowingSubscriber_DoesNotStopOtherSubscribers()
    {
        var provider = new FakeMonitorProvider { Monitors = new[] { Display("DISPLAY1") } };
        using var manager = new MonitorManager(provider);
        int secondSubscriberCalls = 0;
        manager.MonitorsChanged += (_, _) => throw new InvalidOperationException("Test subscriber failure");
        manager.MonitorsChanged += (_, _) => secondSubscriberCalls++;

        var exception = Record.Exception(() => manager.Refresh());

        Assert.Null(exception);
        Assert.Equal(1, secondSubscriberCalls);
        Assert.Single(manager.ActiveMonitors);
    }

    [Fact]
    public void Dispose_RejectsFurtherRefresh()
    {
        var manager = new MonitorManager(new FakeMonitorProvider());
        manager.Dispose();
        manager.Dispose(); // Repeated disposal should be harmless.
        Assert.Throws<ObjectDisposedException>(() => manager.Refresh());
    }
}

internal sealed class FakeMonitorProvider : IMonitorProvider
{
    public IReadOnlyList<MonitorInfo> Monitors { get; set; } = Array.Empty<MonitorInfo>();
    public bool ThrowOnRead { get; set; }

    public IReadOnlyList<MonitorInfo> GetActiveMonitors()
    {
        if (ThrowOnRead)
            throw new MonitorEnumerationException("Simulated monitor query failure");
        return Monitors;
    }
}
