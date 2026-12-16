namespace YtDownloader.Models;

/// <summary>
/// Pure data model — no WinUI types here so JSON deserialization never fails.
/// Visibility conversions belong in the View or ViewModel layer.
/// </summary>
public class DownloadHistoryItem
{
    /// <summary>The entry was produced by the Simple Mode form.</summary>
    public const string ModeSimple   = "simple";

    /// <summary>The entry was produced by the Advanced Mode queue.</summary>
    public const string ModeAdvanced = "advanced";

    public string Title      { get; set; } = string.Empty;
    public string Url        { get; set; } = string.Empty;
    public string OutputPath { get; set; } = string.Empty;
    public string Format     { get; set; } = string.Empty;
    public string Quality    { get; set; } = string.Empty;
    public DateTime CompletedAt { get; set; }

    /// <summary>
    /// Snapshot of the exact <see cref="DownloadOptions"/> the download ran
    /// with, recorded at completion so the entry can be re-queued verbatim
    /// (issue #16). Null on entries persisted before this field existed —
    /// those fall back to <see cref="BuildRequeueOptions"/>'s best-effort path.
    /// </summary>
    public DownloadOptions? Options { get; set; }

    /// <summary>
    /// Which form produced this entry: <see cref="ModeSimple"/> or
    /// <see cref="ModeAdvanced"/>. Empty on legacy entries; re-queue routing
    /// then infers the target from <see cref="Format"/>.
    /// </summary>
    public string Mode { get; set; } = string.Empty;

    // Computed display helpers (strings only — safe for JSON round-trip)
    public string SubText  => $"{Format} · {Quality}";
    public string DateText => CompletedAt.Date == DateTime.Today
        ? $"Today, {CompletedAt:h:mm tt}"
        : CompletedAt.ToString("MMM d, yyyy");

    /// <summary>
    /// Formats the Simple Mode form can represent. Entries outside this set
    /// can only be re-queued through the Advanced form.
    /// </summary>
    private static readonly HashSet<string> SimpleModeFormats =
        new(StringComparer.OrdinalIgnoreCase) { "mp4", "mp3", "avi", "wav" };

    /// <summary>
    /// True when the re-queue request belongs on the Advanced form. Entries
    /// with a recorded mode route by it; legacy entries (no mode, no snapshot)
    /// infer from <see cref="Format"/> — anything the Simple form cannot
    /// represent goes to Advanced, where every knob exists.
    /// </summary>
    public bool IsAdvancedRequeue => Mode switch
    {
        ModeAdvanced => true,
        ModeSimple   => false,
        _            => !SimpleModeFormats.Contains(Format ?? string.Empty),
    };

    /// <summary>
    /// Builds the <see cref="DownloadOptions"/> for re-running this entry.
    /// Entries with a snapshot return a defensive copy of it; legacy entries
    /// (persisted before the snapshot existed) get best-effort values from
    /// the stored fields — the stored format is display-uppercased, so it is
    /// lowered back, and the playlist/metadata defaults mirror Simple Mode's
    /// own rules.
    /// </summary>
    public DownloadOptions BuildRequeueOptions()
    {
        if (Options is not null)
            return Options.Clone();

        var format = string.IsNullOrWhiteSpace(Format)
            ? "mp4"
            : Format.Trim().ToLowerInvariant();

        var url = Url ?? string.Empty;

        return new DownloadOptions
        {
            Url          = url,
            Format       = format,
            Quality      = string.IsNullOrWhiteSpace(Quality) ? "Best available" : Quality,
            OutputFolder = OutputPath ?? string.Empty,
            // Mirrors DownloadViewModel.IsPlaylist — the only heuristic the
            // app itself uses to spot playlist URLs (case-insensitively here,
            // so an oddly-cased URL still re-queues as a playlist).
            IsPlaylist   = url.Contains("playlist", StringComparison.OrdinalIgnoreCase)
                           || url.Contains("list=",  StringComparison.OrdinalIgnoreCase),
            // Mirrors Simple Mode: audio downloads embed metadata.
            EmbedMetadata = format is "mp3" or "wav",
        };
    }
}