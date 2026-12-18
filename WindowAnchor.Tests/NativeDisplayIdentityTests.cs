using System;
using System.Windows.Forms;
using WindowAnchor;
using Xunit;

namespace WindowAnchor.Tests;

public sealed class NativeDisplayIdentityTests
{
    [Fact(Skip = "Manual hardware test")]
    public void NativeProvider_DetectsActiveDisplays()
    {
        var provider = new NativeDisplayIdentityProvider();

        var displays = provider.GetActiveDisplays();

        Assert.Equal(Screen.AllScreens.Length, displays.Count);

        Console.WriteLine(
            $"Detected {displays.Count} active displays.");

        foreach (var display in displays)
        {
            Console.WriteLine("----------------------------");
            Console.WriteLine(
                $"Windows Display: {display.SourceDeviceName ?? "(unknown)"}");

            Console.WriteLine(
                $"Friendly Name: {display.FriendlyName ?? "(unknown)"}");

            Console.WriteLine(
                $"Device Path: {display.DevicePath ?? "(unknown)"}");

            Console.WriteLine(
                $"EDID Manufacturer: {display.EdidManufacturerId}");

            Console.WriteLine(
                $"EDID Product Code: {display.EdidProductCodeId}");

            Console.WriteLine(
                $"Adapter: {display.AdapterHighPart}:{display.AdapterLowPart}");

            Console.WriteLine(
                $"Target ID: {display.TargetId}");

            Console.WriteLine(
                $"Output Technology: {display.OutputTechnology}");

            Console.WriteLine(
                $"Device Info Available: {display.HasDeviceNameInformation}");
        }
    }
}