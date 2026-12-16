using System.Globalization;
using FluentAssertions;
using YtDownloader.Models;

namespace YtDownloader.Tests;

public class DownloadHistoryItemTests
{
    // ── Default values ─────────────────────────────────────────────────────────

    [Fact]
    public void DefaultTitle_IsEmptyString()
    {
        new DownloadHistoryItem().Title.Should().BeEmpty();
    }

    [Fact]
    public void DefaultUrl_IsEmptyString()
    {
        new DownloadHistoryItem().Url.Should().BeEmpty();
    }

    [Fact]
    public void DefaultOutputPath_IsEmptyString()
    {
        new DownloadHistoryItem().OutputPath.Should().BeEmpty();
    }

    [Fact]
    public void DefaultFormat_IsEmptyString()
    {
        new DownloadHistoryItem().Format.Should().BeEmpty();
    }

    [Fact]
    public void DefaultQuality_IsEmptyString()
    {
        new DownloadHistoryItem().Quality.Should().BeEmpty();
    }

    [Fact]
    public void DefaultCompletedAt_IsDateTimeDefault()
    {
        new DownloadHistoryItem().CompletedAt.Should().Be(default(DateTime));
    }

    // ── SubText ────────────────────────────────────────────────────────────────

    [Fact]
    public void SubText_ReturnsFormatDotQuality()
    {
        var item = new DownloadHistoryItem { Format = "MP4", Quality = "1080p" };
        item.SubText.Should().Be("MP4 · 1080p");
    }

    [Fact]
    public void SubText_EmptyFormatAndQuality_ReturnsJustSeparator()
    {
        var item = new DownloadHistoryItem { Format = "", Quality = "" };
        item.SubText.Should().Be(" · ");
    }

    // ── DateText ───────────────────────────────────────────────────────────────
    // DateText uses culture-sensitive formatting (MMM d, yyyy; h:mm tt).
    // Pin the culture to en-US in each test so assertions are deterministic
    // regardless of the machine locale.

    [Fact]
    public void DateText_Today_ReturnsTodayFormat()
    {
        var saved = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("en-US");
            var item = new DownloadHistoryItem { CompletedAt = DateTime.Now };
            item.DateText.Should().StartWith("Today,");
        }
        finally { CultureInfo.CurrentCulture = saved; }
    }

    [Fact]
    public void DateText_PastDate_ReturnsMonthDayYear()
    {
        var saved = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("en-US");
            var item = new DownloadHistoryItem { CompletedAt = new DateTime(2024, 1, 15) };
            item.DateText.Should().Be("Jan 15, 2024");
        }
        finally { CultureInfo.CurrentCulture = saved; }
    }

    [Fact]
    public void DateText_TodayAtMidnight_StillReturnsToday()
    {
        var saved = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("en-US");
            var item = new DownloadHistoryItem { CompletedAt = DateTime.Today };
            item.DateText.Should().StartWith("Today,");
        }
        finally { CultureInfo.CurrentCulture = saved; }
    }

    [Fact]
    public void DateText_Yesterday_DoesNotReturnToday()
    {
        var item = new DownloadHistoryItem { CompletedAt = DateTime.Today.AddDays(-1) };
        item.DateText.Should().NotStartWith("Today,");
    }

    // ── Re-queue argument building (issue #16) ────────────────────────────────

    private static DownloadOptions SampleOptions() => new()
    {
        Url                  = "https://www.youtube.com/watch?v=abc",
        Format               = "mkv",
        Quality              = "720p",
        OutputFolder         = @"D:\Videos",
        IsPlaylist           = true,
        EmbedMetadata        = true,
        VideoCodec           = "H.265/HEVC",
        AudioBitrate         = "320k",
        RemoveSponsorBlock   = true,
        CookiesFromBrowser   = "firefox",
        PlaylistStart        = 2,
        PlaylistEnd          = 10,
        EmbedThumbnail       = true,
        WriteThumbnail       = false,
        WriteSubtitles       = true,
        EmbedSubtitles       = false,
        WriteAutoSubtitles   = true,
        SubtitleLanguage     = "de",
        CustomOutputTemplate = "%(uploader)s/%(title)s.%(ext)s",
    };

    [Fact]
    public void BuildRequeueOptions_WithSnapshot_ReturnsEveryStoredField()
    {
        var options = SampleOptions();
        var item    = new DownloadHistoryItem { Options = options };

        var result = item.BuildRequeueOptions();

        result.Url.Should().Be(options.Url);
        result.Format.Should().Be("mkv");
        result.Quality.Should().Be("720p");
        result.OutputFolder.Should().Be(@"D:\Videos");
        result.IsPlaylist.Should().BeTrue();
        result.EmbedMetadata.Should().BeTrue();
        result.VideoCodec.Should().Be("H.265/HEVC");
        result.AudioBitrate.Should().Be("320k");
        result.RemoveSponsorBlock.Should().BeTrue();
        result.CookiesFromBrowser.Should().Be("firefox");
        result.PlaylistStart.Should().Be(2);
        result.PlaylistEnd.Should().Be(10);
        result.EmbedThumbnail.Should().BeTrue();
        result.WriteThumbnail.Should().BeFalse();
        result.WriteSubtitles.Should().BeTrue();
        result.EmbedSubtitles.Should().BeFalse();
        result.WriteAutoSubtitles.Should().BeTrue();
        result.SubtitleLanguage.Should().Be("de");
        result.CustomOutputTemplate.Should().Be("%(uploader)s/%(title)s.%(ext)s");
    }

    [Fact]
    public void BuildRequeueOptions_WithSnapshot_ReturnsDefensiveCopy()
    {
        var options = SampleOptions();
        var item    = new DownloadHistoryItem { Options = options };

        var result = item.BuildRequeueOptions();
        result.Format        = "changed";
        result.PlaylistStart = 99;
        result.Url           = "https://changed";

        // The stored snapshot must be untouched by mutation of the result.
        options.Format.Should().Be("mkv");
        options.PlaylistStart.Should().Be(2);
        options.Url.Should().Be("https://www.youtube.com/watch?v=abc");
        item.Options!.Format.Should().Be("mkv");
    }

    [Fact]
    public void BuildRequeueOptions_LegacyWithoutSnapshot_MapsStoredFields()
    {
        var item = new DownloadHistoryItem
        {
            Url        = "https://www.youtube.com/watch?v=legacy",
            OutputPath = @"C:\Downloads",
            Format     = "MP4",       // stored display-uppercased by the old writer
            Quality    = "1080p",
        };

        var result = item.BuildRequeueOptions();

        result.Url.Should().Be("https://www.youtube.com/watch?v=legacy");
        result.Format.Should().Be("mp4");           // lowered back to option form
        result.Quality.Should().Be("1080p");
        result.OutputFolder.Should().Be(@"C:\Downloads");
        result.EmbedMetadata.Should().BeFalse();    // video → Simple Mode rule
        result.IsPlaylist.Should().BeFalse();
    }

    [Fact]
    public void BuildRequeueOptions_LegacyAudioFormat_EnablesEmbedMetadata()
    {
        var item = new DownloadHistoryItem
        {
            Url        = "https://youtu.be/legacy",
            OutputPath = @"C:\D",
            Format     = "MP3",
            Quality    = "Best available",
        };

        // Simple Mode embeds metadata for audio downloads — the best-effort
        // path mirrors that rule.
        item.BuildRequeueOptions().EmbedMetadata.Should().BeTrue();
    }

    [Fact]
    public void BuildRequeueOptions_LegacyPlaylistUrl_DetectedAsPlaylist()
    {
        var item = new DownloadHistoryItem
        {
            Url    = "https://www.youtube.com/playlist?list=PL123",
            Format = "MP4",
        };

        item.BuildRequeueOptions().IsPlaylist.Should().BeTrue();
    }

    [Fact]
    public void BuildRequeueOptions_LegacyEmptyFields_FallBackToDefaults()
    {
        var item = new DownloadHistoryItem { Url = "https://youtu.be/x" };

        var result = item.BuildRequeueOptions();

        result.Format.Should().Be("mp4");
        result.Quality.Should().Be("Best available");
        result.OutputFolder.Should().BeEmpty();
    }

    // ── Re-queue routing (issue #16) ──────────────────────────────────────────

    [Fact]
    public void IsAdvancedRequeue_ModeAdvanced_IsTrue()
    {
        new DownloadHistoryItem { Mode = DownloadHistoryItem.ModeAdvanced }
            .IsAdvancedRequeue.Should().BeTrue();
    }

    [Fact]
    public void IsAdvancedRequeue_ModeSimple_IsFalse()
    {
        new DownloadHistoryItem { Mode = DownloadHistoryItem.ModeSimple }
            .IsAdvancedRequeue.Should().BeFalse();
    }

    [Theory]
    [InlineData("MP4",  false)]   // legacy formats are stored display-uppercased
    [InlineData("mp3",  false)]
    [InlineData("AVI",  false)]
    [InlineData("WAV",  false)]
    [InlineData("MKV",  true)]    // Simple form cannot represent these
    [InlineData("FLAC", true)]
    [InlineData("",     true)]    // unknown → Advanced, where every knob exists
    public void IsAdvancedRequeue_LegacyEntry_InfersFromFormat(string format, bool expected)
    {
        new DownloadHistoryItem { Format = format }
            .IsAdvancedRequeue.Should().Be(expected);
    }

    [Fact]
    public void Mode_DefaultsToEmpty_ForLegacyEntries()
    {
        new DownloadHistoryItem().Mode.Should().BeEmpty();
    }

    [Fact]
    public void Options_DefaultsToNull_ForLegacyEntries()
    {
        new DownloadHistoryItem().Options.Should().BeNull();
    }
}
