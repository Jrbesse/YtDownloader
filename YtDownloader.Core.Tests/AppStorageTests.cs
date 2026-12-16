using FluentAssertions;
using YtDownloader.Models;
using YtDownloader.Services;

namespace YtDownloader.Core.Tests;

/// <summary>
/// Tests for the issue #20 storage abstraction: the default
/// <see cref="LocalAppDataStoragePaths"/> resolution (must keep resolving to
/// the same %LocalAppData%\YtDownloader folder as before the extraction) and
/// settings/history persistence through an injected <see cref="IAppStoragePaths"/>.
/// The pre-#20 behavior of the string-path constructors is pinned by
/// YtDownloader.Tests (AppSettingsTests / HistoryServiceTests).
/// </summary>
public class AppStorageTests
{
    // ── Default path resolution ──────────────────────────────────────────────

    [Fact]
    public void LocalAppDataStoragePaths_FilesLandUnderYtDownloaderFolder()
    {
        var paths = LocalAppDataStoragePaths.Instance;

        paths.SettingsPath.Should().EndWith(Path.Combine("YtDownloader", "settings.json"));
        paths.HistoryPath.Should().EndWith(Path.Combine("YtDownloader", "history.json"));
    }

    [Fact]
    public void LocalAppDataStoragePaths_BothFilesShareTheSameRoot()
    {
        var paths = LocalAppDataStoragePaths.Instance;

        Path.GetDirectoryName(paths.SettingsPath).Should()
            .Be(Path.GetDirectoryName(paths.HistoryPath));
    }

    [Fact]
    public void HistoryService_StaticStoragePath_MatchesTheDefaultResolution()
    {
        // The WinUI app's diagnostics panel reads this property; it must keep
        // agreeing with where HistoryService actually persists.
        HistoryService.StoragePath.Should().Be(LocalAppDataStoragePaths.Instance.HistoryPath);
    }

    // ── Settings persistence through the abstraction ─────────────────────────

    [Fact]
    public void AppSettings_InjectedStoragePaths_RoundTripsThroughThem()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"yt-core-test-{Guid.NewGuid():N}");
        var storage = new FakeStoragePaths(Path.Combine(dir, "settings.json"),
                                           Path.Combine(dir, "history.json"));
        try
        {
            var settings = new AppSettings(storage);
            settings.Theme = "Dark";
            settings.MaxParallelDownloads = 5;

            File.Exists(storage.SettingsPath).Should().BeTrue("every change auto-saves");

            var reloaded = new AppSettings(storage);
            reloaded.Theme.Should().Be("Dark");
            reloaded.MaxParallelDownloads.Should().Be(5);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void AppSettings_NullStoragePaths_Throws()
    {
        var act = () => new AppSettings((IAppStoragePaths)null!);

        act.Should().Throw<ArgumentException>();
    }

    // ── History persistence through the abstraction ──────────────────────────

    [Fact]
    public void HistoryService_InjectedStoragePaths_RoundTripsThroughThem()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"yt-core-test-{Guid.NewGuid():N}");
        var storage = new FakeStoragePaths(Path.Combine(dir, "settings.json"),
                                           Path.Combine(dir, "history.json"));
        try
        {
            var history = new HistoryService(storage);
            history.Add(new DownloadHistoryItem { Title = "t", Url = "u" });

            File.Exists(storage.HistoryPath).Should().BeTrue();

            var reloaded = new HistoryService(storage);
            reloaded.Items.Should().HaveCount(1);
            reloaded.Items[0].Title.Should().Be("t");
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void HistoryService_NullStoragePaths_Throws()
    {
        var act = () => new HistoryService((IAppStoragePaths)null!);

        act.Should().Throw<ArgumentException>();
    }

    /// <summary>Stand-in for a platform front-end with its own storage convention (#21).</summary>
    private sealed class FakeStoragePaths : IAppStoragePaths
    {
        public FakeStoragePaths(string settingsPath, string historyPath)
        {
            SettingsPath = settingsPath;
            HistoryPath = historyPath;
        }

        public string SettingsPath { get; }
        public string HistoryPath { get; }
    }
}