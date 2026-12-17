using System.Collections.Generic;
using WindowAnchor;
using Xunit;

namespace WindowAnchor.Tests;

public sealed class HomeMonitorRecognizerTests
{
    private readonly HomeMonitorRecognizer recognizer = new();

    private static HomeLayout Home(params string[] paths)
    {
        var layout = new HomeLayout();

        foreach (string path in paths)
        {
            layout.Monitors.Add(new HomeMonitor
            {
                DevicePath = path
            });
        }

        return layout;
    }

    private static IReadOnlyList<NativeDisplayIdentity> Current(
        params string[] paths)
    {
        var displays = new List<NativeDisplayIdentity>();

        foreach (string path in paths)
        {
            displays.Add(new NativeDisplayIdentity
            {
                DevicePath = path
            });
        }

        return displays;
    }

    [Fact]
    public void MatchingMonitors_ReturnsHome()
    {
        var result = recognizer.Recognize(
            Home("MONITOR_A", "MONITOR_B"),
            Current("MONITOR_B", "MONITOR_A"));

        Assert.Equal(HomeRecognitionStatus.Home, result.Status);
    }

    [Fact]
    public void MissingMonitor_ReturnsAway()
    {
        var result = recognizer.Recognize(
            Home("MONITOR_A", "MONITOR_B"),
            Current("MONITOR_A"));

        Assert.Equal(HomeRecognitionStatus.Away, result.Status);
    }

    [Fact]
    public void UnfamiliarMonitor_ReturnsAway()
    {
        var result = recognizer.Recognize(
            Home("MONITOR_A", "MONITOR_B"),
            Current("MONITOR_A", "MONITOR_C"));

        Assert.Equal(HomeRecognitionStatus.Away, result.Status);
    }

    [Fact]
    public void MissingDevicePath_ReturnsUnknown()
    {
        var result = recognizer.Recognize(
            Home("MONITOR_A", "MONITOR_B"),
            Current("MONITOR_A", ""));

        Assert.Equal(HomeRecognitionStatus.Unknown, result.Status);
    }

    [Fact]
    public void DuplicateIdentity_ReturnsUnknown()
    {
        var result = recognizer.Recognize(
            Home("MONITOR_A", "MONITOR_B"),
            Current("MONITOR_A", "MONITOR_A"));

        Assert.Equal(HomeRecognitionStatus.Unknown, result.Status);
    }

    [Fact]
    public void NoSavedHomeLayout_ReturnsUnknown()
    {
        var result = recognizer.Recognize(
            null,
            Current("MONITOR_A", "MONITOR_B"));

        Assert.Equal(HomeRecognitionStatus.Unknown, result.Status);
    }
}