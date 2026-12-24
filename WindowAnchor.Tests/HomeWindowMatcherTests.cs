using WindowAnchor;
using Xunit;

namespace WindowAnchor.Tests;

public sealed class HomeWindowMatcherTests
{
    private readonly HomeWindowMatcher matcher = new();

    [Fact]
    public void ExactMatch_ReturnsMatched()
    {
        var saved = new HomeWindow
        {
            ApplicationPath = @"C:\Windows\notepad.exe",
            WindowTitle = "Notes"
        };

        var live = new List<(
            IntPtr Handle,
            string ApplicationPath,
            string WindowTitle)>
        {
            (new IntPtr(123), @"C:\Windows\notepad.exe", "Notes")
        };

        var result = matcher.Match(saved, live);

        Assert.Equal(HomeWindowMatchStatus.Matched, result.Status);
        Assert.Equal(new IntPtr(123), result.WindowHandle);
    }

    [Fact]
    public void NoMatch_ReturnsNotFound()
    {
        var saved = new HomeWindow
        {
            ApplicationPath = @"C:\Windows\notepad.exe",
            WindowTitle = "Notes"
        };

        var live = new List<(
            IntPtr Handle,
            string ApplicationPath,
            string WindowTitle)>();

        var result = matcher.Match(saved, live);

        Assert.Equal(HomeWindowMatchStatus.NotFound, result.Status);
        Assert.Equal(IntPtr.Zero, result.WindowHandle);
    }

    [Fact]
    public void DuplicateMatches_ReturnsAmbiguous()
    {
        var saved = new HomeWindow
        {
            ApplicationPath = @"C:\Windows\notepad.exe",
            WindowTitle = "Notes"
        };

        var live = new List<(
            IntPtr Handle,
            string ApplicationPath,
            string WindowTitle)>
        {
            (new IntPtr(123), @"C:\Windows\notepad.exe", "Notes"),
            (new IntPtr(456), @"C:\Windows\notepad.exe", "Notes")
        };

        var result = matcher.Match(saved, live);

        Assert.Equal(HomeWindowMatchStatus.Ambiguous, result.Status);
        Assert.Equal(IntPtr.Zero, result.WindowHandle);
    }
}