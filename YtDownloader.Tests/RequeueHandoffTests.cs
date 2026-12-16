using FluentAssertions;
using YtDownloader.Models;
using YtDownloader.Services;

namespace YtDownloader.Tests;

/// <summary>
/// The handoff slot is static process state. xUnit runs the methods of one
/// class sequentially and no other test class touches <see cref="RequeueHandoff"/>,
/// so these tests cannot observe each other's state; the constructor and
/// Dispose resets make that explicit.
/// </summary>
public class RequeueHandoffTests : IDisposable
{
    public RequeueHandoffTests() => RequeueHandoff.Pending = null;

    public void Dispose() => RequeueHandoff.Pending = null;

    private static RequeueRequest Request(bool advanced, string url = "https://example.com/1") =>
        new(new DownloadOptions { Url = url, Format = advanced ? "mkv" : "mp4" }, advanced);

    [Fact]
    public void Consume_NothingPending_ReturnsNull()
    {
        RequeueHandoff.Consume(advancedForm: false).Should().BeNull();
        RequeueHandoff.Consume(advancedForm: true).Should().BeNull();
    }

    [Fact]
    public void Consume_MatchingTarget_TakesRequestAndClearsSlot()
    {
        RequeueHandoff.Pending = Request(advanced: true);

        var taken = RequeueHandoff.Consume(advancedForm: true);

        taken.Should().NotBeNull();
        taken!.Options.Format.Should().Be("mkv");
        RequeueHandoff.Pending.Should().BeNull();
    }

    [Fact]
    public void Consume_MatchingTarget_SecondConsumeReturnsNull()
    {
        RequeueHandoff.Pending = Request(advanced: false);

        RequeueHandoff.Consume(advancedForm: false).Should().NotBeNull();
        // Taken exactly once — the other form must never see it again.
        RequeueHandoff.Consume(advancedForm: false).Should().BeNull();
    }

    [Fact]
    public void Consume_OtherTarget_LeavesSlotUntouched()
    {
        RequeueHandoff.Pending = Request(advanced: true);

        // The Simple form opening must not eat a request meant for Advanced.
        RequeueHandoff.Consume(advancedForm: false).Should().BeNull();
        RequeueHandoff.Pending.Should().NotBeNull();

        RequeueHandoff.Consume(advancedForm: true).Should().NotBeNull();
    }

    [Fact]
    public void SettingPendingAgain_LastRequestWins()
    {
        RequeueHandoff.Pending = Request(advanced: false, url: "https://example.com/first");
        RequeueHandoff.Pending = Request(advanced: true,  url: "https://example.com/second");

        var taken = RequeueHandoff.Consume(advancedForm: true);

        taken!.Options.Url.Should().Be("https://example.com/second");
    }
}