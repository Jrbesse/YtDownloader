namespace YtDownloader.Services;

/// <summary>
/// Extracts the final output file path that yt-dlp reports via
/// <c>--print after_move:filepath</c> from its stdout stream (issue #17).
///
/// With that flag yt-dlp prints one bare, rooted path per finished file —
/// after all post-processing — while everything else it writes is either
/// blank or tagged with a bracketed prefix (<c>[download]</c>, <c>[info]</c>,
/// <c>[ffmpeg]</c>, …). A candidate line is therefore: non-blank, not
/// bracket-tagged, and a rooted path.
/// </summary>
internal static class YtDlpOutputParser
{
    /// <summary>True when the line is a candidate output-path line.</summary>
    internal static bool IsOutputFilePathLine(string? line)
    {
        if (string.IsNullOrWhiteSpace(line)) return false;

        var trimmed = line.Trim();
        if (trimmed.StartsWith('[')) return false;

        return Path.IsPathRooted(trimmed);
    }

    /// <summary>
    /// The last candidate line, trimmed — a playlist prints one path per
    /// file, so the last is the most recently finished one. Null when no
    /// candidate was seen (the caller treats that as "unknown").
    /// </summary>
    internal static string? LastOutputFilePath(IEnumerable<string> lines) =>
        lines.Where(IsOutputFilePathLine).LastOrDefault()?.Trim();
}
