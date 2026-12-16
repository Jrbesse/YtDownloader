using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using System.Collections.ObjectModel;
using System.Diagnostics;
using Windows.Storage.Pickers;
using YtDownloader.Models;
using YtDownloader.Services;

namespace YtDownloader.ViewModels;

public partial class AdvancedViewModel : ObservableObject
{
    private readonly YtDlpService _ytDlp      = new();
    private readonly HistoryService _history  = HistoryService.Instance;
    private readonly DispatcherQueue _dispatcher = DispatcherQueue.GetForCurrentThread();

    private CancellationTokenSource? _queueCts;

    // ── Static option lists ───────────────────────────────────────────────────

    public List<string> AvailableFormats { get; } = new()
    {
        "mp4", "mkv", "webm", "avi", "mp3", "wav", "flac", "ogg", "opus", "m4a"
    };

    public ObservableCollection<string> AvailableQualities { get; } = new()
    {
        "Best available", "2160p (4K)", "1440p", "1080p", "720p", "480p", "360p"
    };

    public List<string> VideoCodecs { get; } = new()
    {
        "(Auto)", "H.264", "H.265/HEVC", "AV1", "VP9"
    };

    public List<string> AudioBitrates { get; } = new()
    {
        "128k", "192k", "320k"
    };

    public List<string> Browsers { get; } = new()
    {
        "(None)", "chrome", "firefox", "edge", "brave"
    };

    // ── Format & quality ──────────────────────────────────────────────────────

    private static readonly HashSet<string> VideoFormats = new() { "mp4", "mkv", "webm", "avi" };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VideoCodecVisibility))]
    [NotifyPropertyChangedFor(nameof(QualityVisibility))]
    private string _selectedFormat = "mp4";

    [ObservableProperty] private string _selectedQuality = "Best available";

    public Visibility VideoCodecVisibility => VideoFormats.Contains(SelectedFormat)
        ? Visibility.Visible : Visibility.Collapsed;

    public Visibility QualityVisibility => VideoFormats.Contains(SelectedFormat)
        ? Visibility.Visible : Visibility.Collapsed;

    // ── Codec & bitrate ───────────────────────────────────────────────────────

    [ObservableProperty] private string _selectedVideoCodec   = "(Auto)";
    [ObservableProperty] private string _selectedAudioBitrate = "192k";

    // ── URLs ──────────────────────────────────────────────────────────────────

    [ObservableProperty] private string _urlsText = string.Empty;

    // ── Options ───────────────────────────────────────────────────────────────

    [ObservableProperty] private bool   _enableSponsorBlock   = false;
    [ObservableProperty] private string _selectedBrowser      = "(None)";
    [ObservableProperty] private string _playlistStartText    = string.Empty;
    [ObservableProperty] private string _playlistEndText      = string.Empty;
    [ObservableProperty] private bool   _embedThumbnail       = false;
    [ObservableProperty] private bool   _writeThumbnail       = false;
    [ObservableProperty] private bool   _writeSubtitles       = false;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SubtitleOptionsVisibility))]
    private bool _subtitlesEnabled = false;

    [ObservableProperty] private bool   _embedSubtitles       = false;
    [ObservableProperty] private bool   _writeAutoSubtitles   = false;
    [ObservableProperty] private string _subtitleLanguage     = "en";
    [ObservableProperty] private bool   _embedMetadata        = true;

    public Visibility SubtitleOptionsVisibility => SubtitlesEnabled
        ? Visibility.Visible : Visibility.Collapsed;

    // ── Output ────────────────────────────────────────────────────────────────

    [ObservableProperty] private string _outputTemplate = "%(title)s.%(ext)s";

    [ObservableProperty]
    private string _outputFolder = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");

    // ── Queue ─────────────────────────────────────────────────────────────────

    public ObservableCollection<AdvancedDownloadQueueItem> Queue { get; } = new();

    [ObservableProperty] private bool _isQueueRunning = false;
    [ObservableProperty] private Visibility _stopVisibility = Visibility.Collapsed;

    // ── Verbose log ───────────────────────────────────────────────────────────

    [ObservableProperty] private string     _logText       = string.Empty;
    [ObservableProperty] private Visibility _logVisibility = Visibility.Collapsed;

    public AdvancedViewModel()
    {
        if (AppSettings.Instance.RememberOutputFolder
            && !string.IsNullOrEmpty(AppSettings.Instance.LastOutputFolder))
        {
            _outputFolder = AppSettings.Instance.LastOutputFolder;
        }

        // A re-queue from the History page may have been handed off just
        // before this page was constructed (issue #16).
        var requeue = RequeueHandoff.Consume(advancedForm: true);
        if (requeue is not null)
            ApplyRequeue(requeue.Options);
    }

    /// <summary>
    /// Restores a re-queued download's original options into the Advanced form
    /// (issue #16). Called from the constructor when a re-queue request was
    /// handed off just before this page was constructed, and from MainWindow
    /// when the navigation frame reuses an already-built page.
    /// </summary>
    public void ApplyRequeue(DownloadOptions options)
    {
        UrlsText = options.Url;

        var format = string.IsNullOrWhiteSpace(options.Format)
            ? "mp4"
            : options.Format.Trim().ToLowerInvariant();
        SelectedFormat  = AvailableFormats.Contains(format) ? format : "mp4";
        SelectedQuality = string.IsNullOrWhiteSpace(options.Quality)
            ? "Best available"
            : options.Quality;

        SelectedVideoCodec   = string.IsNullOrWhiteSpace(options.VideoCodec)
            ? "(Auto)" : options.VideoCodec;
        SelectedAudioBitrate = string.IsNullOrWhiteSpace(options.AudioBitrate)
            ? "192k" : options.AudioBitrate;

        EnableSponsorBlock = options.RemoveSponsorBlock;
        SelectedBrowser    = string.IsNullOrWhiteSpace(options.CookiesFromBrowser)
            ? "(None)" : options.CookiesFromBrowser;

        PlaylistStartText = options.PlaylistStart?.ToString() ?? string.Empty;
        PlaylistEndText   = options.PlaylistEnd?.ToString()   ?? string.Empty;

        EmbedThumbnail = options.EmbedThumbnail;
        WriteThumbnail = options.WriteThumbnail;

        // The form gates the three subtitle flags behind SubtitlesEnabled,
        // while the snapshot stores the effective flags — re-enable the gate
        // when any of them was on.
        SubtitlesEnabled   = options.WriteSubtitles || options.EmbedSubtitles || options.WriteAutoSubtitles;
        WriteSubtitles     = options.WriteSubtitles;
        EmbedSubtitles     = options.EmbedSubtitles;
        WriteAutoSubtitles = options.WriteAutoSubtitles;
        SubtitleLanguage   = string.IsNullOrWhiteSpace(options.SubtitleLanguage)
            ? "en" : options.SubtitleLanguage;

        EmbedMetadata = options.EmbedMetadata;

        // The form treats the default template as "null"; the snapshot stores
        // null for it, so map back explicitly.
        OutputTemplate = string.IsNullOrWhiteSpace(options.CustomOutputTemplate)
            ? "%(title)s.%(ext)s"
            : options.CustomOutputTemplate;

        if (!string.IsNullOrWhiteSpace(options.OutputFolder))
            OutputFolder = options.OutputFolder;
    }

    // ── Commands ──────────────────────────────────────────────────────────────

    [RelayCommand]
    private async Task BrowseFolder()
    {
        var picker = new FolderPicker();
        picker.SuggestedStartLocation = PickerLocationId.Downloads;
        picker.FileTypeFilter.Add("*");

        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow);
        WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);

        var folder = await picker.PickSingleFolderAsync();
        if (folder is not null)
        {
            OutputFolder = folder.Path;
            if (AppSettings.Instance.RememberOutputFolder)
                AppSettings.Instance.LastOutputFolder = OutputFolder;
        }
    }

    [RelayCommand]
    private void OpenFolder() =>
        Process.Start("explorer.exe", $"\"{OutputFolder}\"");

    [RelayCommand(CanExecute = nameof(CanStartQueue))]
    private async Task StartQueue()
    {
        var urls = UrlsText
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(u => !string.IsNullOrWhiteSpace(u))
            .ToList();

        if (urls.Count == 0) return;

        Queue.Clear();
        foreach (var url in urls)
            Queue.Add(new AdvancedDownloadQueueItem { Url = url });

        _queueCts      = new CancellationTokenSource();
        IsQueueRunning = true;
        StopVisibility = Visibility.Visible;
        LogText        = string.Empty;
        LogVisibility  = AppSettings.Instance.VerboseLogging ? Visibility.Visible : Visibility.Collapsed;
        StartQueueCommand.NotifyCanExecuteChanged();

        // Bounded concurrency (issue #15): several yt-dlp processes run at
        // once, capped by the user setting. One shared token so Stop cancels
        // everything in flight; items that never acquired a slot are reported
        // SkippedCancelled and marked cancelled below.
        var snapshot = Queue.ToList();
        var processor = new ParallelQueueProcessor<AdvancedDownloadQueueItem>(
            Math.Clamp(AppSettings.Instance.MaxParallelDownloads,
                       AppSettings.ParallelDownloadsMin,
                       AppSettings.ParallelDownloadsMax));

        var dispositions = await processor.RunAsync(
            snapshot, ProcessQueueItem, _queueCts.Token);

        for (int i = 0; i < dispositions.Count; i++)
        {
            if (dispositions[i] == QueueItemDisposition.SkippedCancelled)
                snapshot[i].Status = QueueItemStatus.Cancelled;
        }

        IsQueueRunning = false;
        StopVisibility = Visibility.Collapsed;
        StartQueueCommand.NotifyCanExecuteChanged();
        _queueCts?.Dispose();
        _queueCts = null;
    }

    private bool CanStartQueue() => !IsQueueRunning;

    [RelayCommand]
    private void StopQueue() => _queueCts?.Cancel();

    // ── Queue processing ──────────────────────────────────────────────────────

    /// <summary>
    /// Worker invoked by <see cref="ParallelQueueProcessor{TItem}"/>. Runs on a
    /// thread-pool thread and items may complete out of order, so every
    /// UI-bound mutation (queue item status, history collection, toast) is
    /// marshalled to the dispatcher — the same rule the progress callback
    /// follows.
    /// </summary>
    private async Task ProcessQueueItem(AdvancedDownloadQueueItem item, CancellationToken ct)
    {
        EnqueueOnUi(() =>
        {
            item.Status          = QueueItemStatus.Downloading;
            item.IsIndeterminate = true;
            item.Detail          = string.Empty;
        });

        try
        {
            // Parse playlist range
            int? playlistStart = int.TryParse(PlaylistStartText, out var ps) ? ps : null;
            int? playlistEnd   = int.TryParse(PlaylistEndText,   out var pe) ? pe : null;

            var options = new DownloadOptions
            {
                Url                  = item.Url,
                Format               = SelectedFormat,
                Quality              = SelectedQuality,
                OutputFolder         = OutputFolder,
                EmbedMetadata        = EmbedMetadata,
                VideoCodec           = SelectedVideoCodec == "(Auto)" ? null : SelectedVideoCodec,
                AudioBitrate         = VideoFormats.Contains(SelectedFormat) ? SelectedAudioBitrate : null,
                RemoveSponsorBlock   = EnableSponsorBlock,
                CookiesFromBrowser   = SelectedBrowser == "(None)" ? null : SelectedBrowser,
                PlaylistStart        = playlistStart,
                PlaylistEnd          = playlistEnd,
                EmbedThumbnail       = EmbedThumbnail,
                WriteThumbnail       = WriteThumbnail,
                WriteSubtitles       = SubtitlesEnabled && !EmbedSubtitles,
                EmbedSubtitles       = SubtitlesEnabled && EmbedSubtitles,
                WriteAutoSubtitles   = SubtitlesEnabled && WriteAutoSubtitles,
                SubtitleLanguage     = SubtitleLanguage,
                CustomOutputTemplate = string.IsNullOrWhiteSpace(OutputTemplate)
                                       || OutputTemplate == "%(title)s.%(ext)s"
                                           ? null
                                           : OutputTemplate,
            };

            // Snapshot what the completion path displays, so the history entry
            // and notification reflect this item's settings rather than
            // whatever the form says when the dispatcher gets to the update.
            var outputFolder = options.OutputFolder;
            var format       = options.Format.ToUpper();
            var quality      = options.Quality;

            // The return value is the final file path yt-dlp reported for
            // THIS item (issue #17); it is a per-item local, so it stays
            // correct when queue items finish out of order.
            var outputFilePath = await _ytDlp.DownloadAsync(options, progress => UpdateItemProgress(item, progress), ct);

            EnqueueOnUi(() =>
            {
                item.Status          = QueueItemStatus.Done;
                item.Percent         = 100;
                item.IsIndeterminate = false;
                item.Detail          = outputFolder;
            });

            EnqueueOnUi(() =>
            {
                NotificationService.SendDownloadComplete(item.Url, outputFolder);

                // Post-download action (issue #17) — fired on the UI thread
                // like the toast, with the folder and file this item's
                // download actually produced. "None" (the default) is a no-op.
                PostDownloadActions.Run(
                    AppSettings.Instance.PostDownloadAction, outputFolder, outputFilePath);

                // ObservableCollection — must only be touched from the UI thread.
                _history.Add(new DownloadHistoryItem
                {
                    Title       = item.Url,
                    Url         = item.Url,
                    OutputPath  = outputFolder,
                    Format      = format,
                    Quality     = quality,
                    CompletedAt = DateTime.Now,
                    // Per-item options snapshot (issue #16): `options` is
                    // local to this queue item, so the entry records exactly
                    // the settings this download ran with even when the form
                    // changes while the item is in flight.
                    Mode        = DownloadHistoryItem.ModeAdvanced,
                    Options     = options,
                });
            });
        }
        catch (OperationCanceledException)
        {
            EnqueueOnUi(() => item.Status = QueueItemStatus.Cancelled);
        }
        catch (Exception ex)
        {
            EnqueueOnUi(() =>
            {
                item.Status = QueueItemStatus.Failed;
                item.Detail = ex.Message;
            });
        }
    }

    /// <summary>Marshals a UI-bound mutation onto the dispatcher thread.</summary>
    private void EnqueueOnUi(DispatcherQueueHandler action) => _dispatcher.TryEnqueue(action);

    private void UpdateItemProgress(AdvancedDownloadQueueItem item, DownloadProgress progress)
    {
        _dispatcher.TryEnqueue(() =>
        {
            item.IsIndeterminate = progress.IsIndeterminate;
            item.Percent         = progress.Percent;
            item.Detail          = progress.Detail;

            if (AppSettings.Instance.VerboseLogging && !string.IsNullOrEmpty(progress.Detail))
                LogText += progress.Detail + "\n";
        });
    }
}
