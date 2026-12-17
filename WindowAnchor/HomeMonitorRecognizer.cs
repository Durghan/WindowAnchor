using System;
using System.Collections.Generic;
using System.Linq;

namespace WindowAnchor;

public enum HomeRecognitionStatus
{
    Home,
    Away,
    Unknown
}

public sealed record HomeRecognitionResult(
    HomeRecognitionStatus Status,
    string Reason);

/// <summary>
/// Compares saved Home Layout monitor identities with active displays.
/// Read-only: never changes windows, monitors, or saved layouts.
/// </summary>
public sealed class HomeMonitorRecognizer
{
    public HomeRecognitionResult Recognize(
        HomeLayout? home,
        IReadOnlyList<NativeDisplayIdentity>? current)
    {
        if (home is null || home.Monitors.Count == 0)
        {
            return new(
                HomeRecognitionStatus.Unknown,
                "No saved Home Layout monitors.");
        }

        if (current is null || current.Count == 0)
        {
            return new(
                HomeRecognitionStatus.Unknown,
                "No current monitor information.");
        }

        if (home.Monitors.Any(m =>
            string.IsNullOrWhiteSpace(m.DevicePath)))
        {
            return new(
                HomeRecognitionStatus.Unknown,
                "Saved monitor identity is incomplete.");
        }

        if (current.Any(m =>
            string.IsNullOrWhiteSpace(m.DevicePath)))
        {
            return new(
                HomeRecognitionStatus.Unknown,
                "Current monitor identity is incomplete.");
        }

        var expected = home.Monitors
            .Select(m => m.DevicePath!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var actual = current
            .Select(m => m.DevicePath!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (expected.Count != home.Monitors.Count ||
            actual.Count != current.Count)
        {
            return new(
                HomeRecognitionStatus.Unknown,
                "Duplicate monitor identities detected.");
        }

        if (expected.SetEquals(actual))
        {
            return new(
                HomeRecognitionStatus.Home,
                "All saved physical monitors are present.");
        }

        return new(
            HomeRecognitionStatus.Away,
            "Current physical monitors differ from Home Layout.");
    }
}