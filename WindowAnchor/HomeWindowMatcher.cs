namespace WindowAnchor;

/// <summary>
/// Describes the result of matching a saved window
/// to a currently open application window.
/// </summary>
public enum HomeWindowMatchStatus
{
    Matched,
    NotFound,
    Ambiguous
}

public sealed record HomeWindowMatchResult(
    HomeWindowMatchStatus Status,
    IntPtr WindowHandle,
    string Reason);

/// <summary>
/// Matches saved Home Layout windows to live windows.
/// Never moves or resizes windows.
/// </summary>
public sealed class HomeWindowMatcher
{
    public HomeWindowMatchResult Match(
        HomeWindow saved,
        IReadOnlyList<(IntPtr Handle, string ApplicationPath, string WindowTitle)> liveWindows)
    {
        if (saved is null || string.IsNullOrWhiteSpace(saved.ApplicationPath))
        {
            return new(
                HomeWindowMatchStatus.NotFound,
                IntPtr.Zero,
                "Saved window has no application identity.");
        }

        if (liveWindows is null)
        {
            return new(
                HomeWindowMatchStatus.NotFound,
                IntPtr.Zero,
                "No live window information is available.");
        }

        var matches = liveWindows
            .Where(w =>
                string.Equals(
                    w.ApplicationPath,
                    saved.ApplicationPath,
                    StringComparison.OrdinalIgnoreCase) &&
                string.Equals(
                    w.WindowTitle,
                    saved.WindowTitle,
                    StringComparison.Ordinal))
            .ToList();

        if (matches.Count == 0)
        {
            return new(
                HomeWindowMatchStatus.NotFound,
                IntPtr.Zero,
                "No matching application window is open.");
        }

        if (matches.Count > 1)
        {
            return new(
                HomeWindowMatchStatus.Ambiguous,
                IntPtr.Zero,
                "Multiple application windows match the saved identity.");
        }

        return new(
            HomeWindowMatchStatus.Matched,
            matches[0].Handle,
            "Exactly one application window matched.");
    }
}