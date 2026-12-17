using System;
using System.IO;
using System.Text.Json;

namespace WindowAnchor;

public sealed class HomeLayoutStore
{
    private readonly string filePath;

    public HomeLayoutStore(string? path = null)
    {
        filePath = path ?? Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData),
            "WindowAnchor",
            "home-layout.json");
    }

    public HomeLayout? Load()
    {
        if (!File.Exists(filePath))
            return null;

        var json = File.ReadAllText(filePath);

        return JsonSerializer.Deserialize<HomeLayout>(json);
    }

    public void Save(HomeLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);

        Directory.CreateDirectory(
            Path.GetDirectoryName(filePath)!);

        layout.SavedAtUtc = DateTime.UtcNow;

        var json = JsonSerializer.Serialize(
            layout,
            new JsonSerializerOptions
            {
                WriteIndented = true
            });

        var temporaryPath = filePath + ".tmp";

        File.WriteAllText(temporaryPath, json);

        File.Move(
            temporaryPath,
            filePath,
            overwrite: true);
    }
}