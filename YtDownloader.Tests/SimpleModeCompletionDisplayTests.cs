using FluentAssertions;
using YtDownloader.Models;
using YtDownloader.ViewModels;

namespace YtDownloader.Tests;

/// <summary>
/// Issue #25: the Simple Mode completion path must display the output folder
/// the download actually ran with (the options snapshot), not the live form
/// value — the UI stays interactive while a download is in flight, so the
/// form can be edited mid-download.
///
/// Scope note: the full Download() path is NOT unit-testable in this suite —
/// it calls YtDlpService.DownloadAsync, which spawns the bundled yt-dlp
/// process, and this suite makes no process or network calls (see README).
/// What IS testable, and what these tests pin, is the contract the fix
/// introduces: the completion display values are a pure function of the
/// options snapshot, so no live form value can leak into them.
/// </summary>
public class SimpleModeCompletionDisplayTests
{
    [Fact]
    public void CompletionDisplay_UsesTheOptionsSnapshotFolder()
    {
        var ranWith = new DownloadOptions
        {
            Url          = "https://example.com/watch?v=123",
            OutputFolder = @"C:\Downloads\FolderA",
        };

        var (doneMessage, outputPath) = DownloadViewModel.BuildCompletionDisplay(ranWith);

        outputPath.Should().Be(ranWith.OutputFolder);
        doneMessage.Should().Be(@"Saved to C:\Downloads\FolderA");
    }

    [Fact]
    public void CompletionDisplay_IgnoresALiveFormValueThatChangedMidDownload()
    {
        // The snapshot the download started with…
        var ranWith = new DownloadOptions
        {
            Url          = "https://example.com/watch?v=123",
            OutputFolder = @"C:\Downloads\FolderA",
        };

        // …while the form's live folder was changed to something else before
        // the completion block ran. The display must come from the snapshot.
        var liveFormFolder = @"C:\Downloads\FolderB";

        var (doneMessage, outputPath) = DownloadViewModel.BuildCompletionDisplay(ranWith);

        outputPath.Should().Be(ranWith.OutputFolder)
            .And.NotBe(liveFormFolder);
        doneMessage.Should().Be($"Saved to {ranWith.OutputFolder}")
            .And.NotContain(liveFormFolder);
    }

    [Fact]
    public void CompletionDisplay_EmptySnapshotFolder_StillProducesConsistentPair()
    {
        var ranWith = new DownloadOptions { Url = "https://example.com/watch?v=123" };

        var (doneMessage, outputPath) = DownloadViewModel.BuildCompletionDisplay(ranWith);

        outputPath.Should().Be(string.Empty);
        doneMessage.Should().Be("Saved to ");
        doneMessage.Should().Be($"Saved to {outputPath}");
    }
}