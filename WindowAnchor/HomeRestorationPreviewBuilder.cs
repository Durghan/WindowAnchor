namespace WindowAnchor;

/// <summary>
/// Builds a read-only preview from a saved Home Layout.
/// Never moves windows or changes saved data.
/// </summary>
public sealed class HomeRestorationPreviewBuilder
{
    public IReadOnlyList<HomeRestorationPreview> Build(HomeLayout? layout)
    {
        if (layout?.Windows is null)
            return Array.Empty<HomeRestorationPreview>();

        return layout.Windows
            .Select(w => new HomeRestorationPreview
            {
                ApplicationPath = w.ApplicationPath,
                WindowTitle = w.WindowTitle,
                MonitorDeviceName = w.MonitorDeviceName,

                X = w.X,
                Y = w.Y,
                Width = w.Width,
                Height = w.Height,

                WasLocked = w.WasLocked
            })
            .ToArray();
    }
}