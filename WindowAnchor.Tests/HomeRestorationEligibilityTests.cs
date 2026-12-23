using WindowAnchor;
using Xunit;

namespace WindowAnchor.Tests;

public sealed class HomeRestorationEligibilityTests
{
    [Fact]
    public void NoSavedHomeLayout_ReturnsIneligible()
    {
        var eligibility = new HomeRestorationEligibility();

        var result = eligibility.Check(null);

        Assert.Equal(
            RestorationStatus.Ineligible,
            result.Status);

        Assert.Equal(
            "No saved Home Layout exists.",
            result.Reason);
    }
    [Fact]
    public void HomeLayoutWithNoMonitors_ReturnsIneligible()
    {
        var eligibility = new HomeRestorationEligibility();

        var layout = new HomeLayout();

        var result = eligibility.Check(layout);

        Assert.Equal(
            RestorationStatus.Ineligible,
            result.Status);

        Assert.Equal(
            "Saved Home Layout contains no monitors.",
            result.Reason);
    }
    [Fact]
    public void MissingMonitorDevicePath_ReturnsUnknown()
    {
        var eligibility = new HomeRestorationEligibility();

        var layout = new HomeLayout();

        layout.Monitors.Add(new HomeMonitor
        {
            DeviceName = @"\\.\DISPLAY1",
            DevicePath = null
        });

        var result = eligibility.Check(layout);

        Assert.Equal(
            RestorationStatus.Unknown,
            result.Status);

        Assert.Equal(
            "Saved Home Layout has incomplete physical monitor identities.",
            result.Reason);
    }
    [Fact]
    public void DuplicateMonitorDevicePaths_ReturnsUnknown()
    {
        var eligibility = new HomeRestorationEligibility();

        var layout = new HomeLayout();

        layout.Monitors.Add(new HomeMonitor
        {
            DeviceName = @"\\.\DISPLAY1",
            DevicePath = "MONITOR_A"
        });

        layout.Monitors.Add(new HomeMonitor
        {
            DeviceName = @"\\.\DISPLAY2",
            DevicePath = "MONITOR_A"
        });

        var result = eligibility.Check(layout);

        Assert.Equal(
            RestorationStatus.Unknown,
            result.Status);

        Assert.Equal(
            "Saved Home Layout contains duplicate monitor identities.",
            result.Reason);
    }
    [Theory]
    [InlineData(0, 1080)]
    [InlineData(1920, 0)]
    [InlineData(-1920, 1080)]
    [InlineData(1920, -1080)]
    public void InvalidMonitorDimensions_ReturnsIneligible(
    int width,
    int height)
    {
        var eligibility = new HomeRestorationEligibility();

        var layout = new HomeLayout();

        layout.Monitors.Add(new HomeMonitor
        {
            DeviceName = @"\\.\DISPLAY1",
            DevicePath = "MONITOR_A",
            Width = width,
            Height = height
        });

        var result = eligibility.Check(layout);

        Assert.Equal(
            RestorationStatus.Ineligible,
            result.Status);

        Assert.Equal(
            "Saved Home Layout contains invalid monitor dimensions.",
            result.Reason);
    }
    [Fact]
    public void HomeLayoutWithNoWindows_ReturnsIneligible()
    {
        var eligibility = new HomeRestorationEligibility();

        var layout = new HomeLayout();

        layout.Monitors.Add(new HomeMonitor
        {
            DeviceName = @"\\.\DISPLAY1",
            DevicePath = "MONITOR_A",
            Width = 1920,
            Height = 1080
        });

        var result = eligibility.Check(layout);

        Assert.Equal(
            RestorationStatus.Ineligible,
            result.Status);

        Assert.Equal(
            "Saved Home Layout contains no windows.",
            result.Reason);
    }
    [Theory]
    [InlineData(0, 600)]
    [InlineData(800, 0)]
    [InlineData(-800, 600)]
    [InlineData(800, -600)]
    public void InvalidWindowDimensions_ReturnsIneligible(
    int width,
    int height)
    {
        var eligibility = new HomeRestorationEligibility();

        var layout = new HomeLayout();

        layout.Monitors.Add(new HomeMonitor
        {
            DeviceName = @"\\.\DISPLAY1",
            DevicePath = "MONITOR_A",
            Width = 1920,
            Height = 1080
        });

        layout.Windows.Add(new HomeWindow
        {
            ApplicationPath = @"C:\Windows\notepad.exe",
            WindowTitle = "Notepad",
            MonitorDeviceName = @"\\.\DISPLAY1",
            X = 100,
            Y = 100,
            Width = width,
            Height = height
        });

        var result = eligibility.Check(layout);

        Assert.Equal(
            RestorationStatus.Ineligible,
            result.Status);

        Assert.Equal(
            "Saved Home Layout contains invalid window dimensions.",
            result.Reason);
    }
    [Fact]
    public void MissingApplicationPath_ReturnsIneligible()
    {
        var eligibility = new HomeRestorationEligibility();

        var layout = new HomeLayout();

        layout.Monitors.Add(new HomeMonitor
        {
            DeviceName = @"\\.\DISPLAY1",
            DevicePath = "MONITOR_A",
            Width = 1920,
            Height = 1080
        });

        layout.Windows.Add(new HomeWindow
        {
            ApplicationPath = "",
            WindowTitle = "Unknown Window",
            MonitorDeviceName = @"\\.\DISPLAY1",
            X = 100,
            Y = 100,
            Width = 800,
            Height = 600
        });

        var result = eligibility.Check(layout);

        Assert.Equal(
            RestorationStatus.Ineligible,
            result.Status);

        Assert.Equal(
            "Saved Home Layout contains windows without application identities.",
            result.Reason);
    }
    [Fact]
    public void MissingWindowMonitorAssignment_ReturnsIneligible()
    {
        var eligibility = new HomeRestorationEligibility();

        var layout = new HomeLayout();

        layout.Monitors.Add(new HomeMonitor
        {
            DeviceName = @"\\.\DISPLAY1",
            DevicePath = "MONITOR_A",
            Width = 1920,
            Height = 1080
        });

        layout.Windows.Add(new HomeWindow
        {
            ApplicationPath = @"C:\Windows\notepad.exe",
            WindowTitle = "Notepad",
            MonitorDeviceName = "",
            X = 100,
            Y = 100,
            Width = 800,
            Height = 600
        });

        var result = eligibility.Check(layout);

        Assert.Equal(
            RestorationStatus.Ineligible,
            result.Status);

        Assert.Equal(
            "Saved Home Layout contains windows without monitor assignments.",
            result.Reason);
    }
}