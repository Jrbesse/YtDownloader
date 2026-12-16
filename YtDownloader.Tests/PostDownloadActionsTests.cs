using FluentAssertions;
using YtDownloader.Services;

namespace YtDownloader.Tests;

/// <summary>
/// Tests for the post-download action (issue #17): the persisted-value
/// surface (<see cref="PostDownloadActions.Options"/>, Normalize, Parse) and
/// the Run dispatch. The launcher is faked, so no process is ever spawned —
/// the suite's no-process rule holds.
/// </summary>
public class PostDownloadActionsTests : IDisposable
{
    private readonly List<string> _tempFiles = new();

    public void Dispose()
    {
        foreach (var path in _tempFiles)
        {
            try { if (File.Exists(path)) File.Delete(path); }
            catch { /* best-effort cleanup */ }
        }
    }

    private string CreateTempFile()
    {
        var path = Path.Combine(Path.GetTempPath(), $"yt-play-test-{Guid.NewGuid():N}.mp4");
        File.WriteAllText(path, "placeholder");
        _tempFiles.Add(path);
        return path;
    }

    private sealed class FakeLauncher : IProcessLauncher
    {
        public List<(string FileName, string? Arguments, bool UseShellExecute)> Calls { get; } = new();
        public bool ThrowOnLaunch { get; set; }

        public void Launch(string fileName, string? arguments, bool useShellExecute)
        {
            if (ThrowOnLaunch) throw new InvalidOperationException("launch failed");
            Calls.Add((fileName, arguments, useShellExecute));
        }
    }

    // ── Options surface ────────────────────────────────────────────────────────

    [Fact]
    public void Options_AreExactlyTheThreeActions()
    {
        PostDownloadActions.Options.Should().Equal("None", "Open folder", "Play file");
    }

    // ── Normalize ──────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("None", "None")]
    [InlineData("Open folder", "Open folder")]
    [InlineData("Play file", "Play file")]
    [InlineData("open folder", "Open folder")]        // case-insensitive
    [InlineData("OPEN FOLDER", "Open folder")]
    [InlineData("openfolder", "Open folder")]         // spaces ignored
    [InlineData("  Play File  ", "Play file")]        // trimmed
    [InlineData("", "None")]
    [InlineData("   ", "None")]
    [InlineData(null, "None")]
    [InlineData("Bogus", "None")]                     // unknown → None
    [InlineData("PlayFolder", "None")]
    public void Normalize_MapsToCanonicalValue(string? input, string expected)
    {
        PostDownloadActions.Normalize(input).Should().Be(expected);
    }

    // ── Parse ──────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("None", PostDownloadActionKind.None)]
    [InlineData(null, PostDownloadActionKind.None)]
    [InlineData("", PostDownloadActionKind.None)]
    [InlineData("whatever", PostDownloadActionKind.None)]
    [InlineData("Open folder", PostDownloadActionKind.OpenFolder)]
    [InlineData("openfolder", PostDownloadActionKind.OpenFolder)]
    [InlineData("Play file", PostDownloadActionKind.PlayFile)]
    [InlineData("PLAYFILE", PostDownloadActionKind.PlayFile)]
    public void Parse_MapsToKind(string? input, PostDownloadActionKind expected)
    {
        PostDownloadActions.Parse(input).Should().Be(expected);
    }

    // ── Run: None ──────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("None")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Bogus")]
    public void Run_NoneAction_LaunchesNothing(string? setting)
    {
        var launcher = new FakeLauncher();
        PostDownloadActions.Run(setting, @"C:\Downloads", @"C:\Downloads\video.mp4", launcher);
        launcher.Calls.Should().BeEmpty();
    }

    // ── Run: Open folder ───────────────────────────────────────────────────────

    [Fact]
    public void Run_OpenFolder_LaunchesExplorerWithQuotedFolder()
    {
        var launcher = new FakeLauncher();
        PostDownloadActions.Run("Open folder", @"C:\My Downloads", null, launcher);

        launcher.Calls.Should().ContainSingle();
        launcher.Calls[0].FileName.Should().Be("explorer.exe");
        launcher.Calls[0].Arguments.Should().Be(@"""C:\My Downloads""");
        launcher.Calls[0].UseShellExecute.Should().BeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Run_OpenFolder_EmptyFolder_LaunchesNothing(string? folder)
    {
        var launcher = new FakeLauncher();
        PostDownloadActions.Run("Open folder", folder!, null, launcher);
        launcher.Calls.Should().BeEmpty();
    }

    // ── Run: Play file ─────────────────────────────────────────────────────────

    [Fact]
    public void Run_PlayFile_ExistingFile_LaunchesFileWithShellExecute()
    {
        var file = CreateTempFile();
        var launcher = new FakeLauncher();

        PostDownloadActions.Run("Play file", @"C:\Downloads", file, launcher);

        launcher.Calls.Should().ContainSingle();
        launcher.Calls[0].FileName.Should().Be(file);
        launcher.Calls[0].Arguments.Should().BeNull();
        // UseShellExecute=true is what makes the OS resolve the default app.
        launcher.Calls[0].UseShellExecute.Should().BeTrue();
    }

    [Fact]
    public void Run_PlayFile_MissingFile_FallsBackToOpeningFolder()
    {
        var launcher = new FakeLauncher();
        var missing = Path.Combine(Path.GetTempPath(), $"yt-play-gone-{Guid.NewGuid():N}.mp4");

        PostDownloadActions.Run("Play file", @"C:\Downloads", missing, launcher);

        launcher.Calls.Should().ContainSingle();
        launcher.Calls[0].FileName.Should().Be("explorer.exe");
        launcher.Calls[0].Arguments.Should().Be(@"""C:\Downloads""");
        launcher.Calls[0].UseShellExecute.Should().BeFalse();
    }

    [Fact]
    public void Run_PlayFile_NullPath_FallsBackToOpeningFolder()
    {
        var launcher = new FakeLauncher();
        PostDownloadActions.Run("Play file", @"C:\Downloads", null, launcher);

        launcher.Calls.Should().ContainSingle();
        launcher.Calls[0].FileName.Should().Be("explorer.exe");
    }

    [Fact]
    public void Run_PlayFile_MissingFileAndEmptyFolder_LaunchesNothing()
    {
        var launcher = new FakeLauncher();
        var missing = Path.Combine(Path.GetTempPath(), $"yt-play-gone-{Guid.NewGuid():N}.mp4");

        PostDownloadActions.Run("Play file", "", missing, launcher);
        launcher.Calls.Should().BeEmpty();
    }

    // ── Run: failure safety ────────────────────────────────────────────────────

    [Fact]
    public void Run_LauncherThrows_DoesNotPropagate()
    {
        var launcher = new FakeLauncher { ThrowOnLaunch = true };
        var act = () => PostDownloadActions.Run("Open folder", @"C:\Downloads", null, launcher);
        act.Should().NotThrow();
    }
}
