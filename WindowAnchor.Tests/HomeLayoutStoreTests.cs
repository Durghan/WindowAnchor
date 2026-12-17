using System;
using System.IO;
using WindowAnchor;
using Xunit;

namespace WindowAnchor.Tests;

public sealed class HomeLayoutStoreTests
{
    [Fact]
    public void Load_WhenFileMissing_ReturnsNull()
    {
        var path = NewTestPath();
        var store = new HomeLayoutStore(path);

        Assert.Null(store.Load());
    }

    [Fact]
    public void SaveAndLoad_PreservesLayout()
    {
        var path = NewTestPath();

        try
        {
            var store = new HomeLayoutStore(path);

            var layout = new HomeLayout
            {
                Monitors =
                {
                    new HomeMonitor
                    {
                        DeviceName = "DISPLAY1",
                        X = 0,
                        Y = 0,
                        Width = 1920,
                        Height = 1080,
                        IsPrimary = true
                    }
                },
                Windows =
                {
                    new HomeWindow
                    {
                        ApplicationPath = @"C:\Windows\notepad.exe",
                        WindowTitle = "Notepad",
                        MonitorDeviceName = "DISPLAY1",
                        X = 100,
                        Y = 150,
                        Width = 800,
                        Height = 600,
                        WasLocked = true
                    }
                }
            };

            store.Save(layout);

            var loaded = store.Load();

            Assert.NotNull(loaded);
            Assert.Equal(1, loaded.Monitors.Count);
            Assert.Equal(1, loaded.Windows.Count);
            Assert.Equal("DISPLAY1", loaded.Monitors[0].DeviceName);
            Assert.Equal(1920, loaded.Monitors[0].Width);
            Assert.Equal(100, loaded.Windows[0].X);
            Assert.Equal(600, loaded.Windows[0].Height);
            Assert.True(loaded.Windows[0].WasLocked);
            Assert.True(loaded.SavedAtUtc > DateTime.MinValue);
        }
        finally
        {
            DeleteTestFile(path);
        }
    }

    [Fact]
    public void Save_OverwritesExistingLayout()
    {
        var path = NewTestPath();

        try
        {
            var store = new HomeLayoutStore(path);

            store.Save(new HomeLayout
            {
                Windows =
                {
                    new HomeWindow { WindowTitle = "Original" }
                }
            });

            store.Save(new HomeLayout
            {
                Windows =
                {
                    new HomeWindow { WindowTitle = "Updated" }
                }
            });

            var loaded = store.Load();

            Assert.NotNull(loaded);
            Assert.Equal("Updated", loaded.Windows[0].WindowTitle);
        }
        finally
        {
            DeleteTestFile(path);
        }
    }

    private static string NewTestPath()
    {
        return Path.Combine(
            Path.GetTempPath(),
            "WindowAnchorTests",
            Guid.NewGuid().ToString("N"),
            "home-layout.json");
    }

    private static void DeleteTestFile(string path)
    {
        var directory = Path.GetDirectoryName(path);

        if (directory != null && Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }
}