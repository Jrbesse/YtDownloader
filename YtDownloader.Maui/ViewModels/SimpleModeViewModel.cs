using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.ApplicationModel.DataTransfer;
using YtDownloader.Models;
using YtDownloader.Services;

namespace YtDownloader.Maui.ViewModels;

/// <summary>
/// Simple Mode for the MAUI shell (issue #20): paste URL → download →
/// progress → completion, with history recording and post-download actions —
/// the same flow as the WinUI app's Simple Mode, on the shared
/// YtDownloader.Core logic (including the issue #25 completion rule and the
/// issue #17 reported-file handoff).
///
/// Platform-specific pieces the WinUI app has are deliberately absent here —
/// browser cookie detection (Windows registry), toast notifications, and the
/// yt-dlp auto-update banner are #21 scope.
/// </summary>
public partial class SimpleModeViewModel : ObservableObject
{
    private const int PreviewDebounceMs = 800;

    private readonly YtDlpService _ytDlp = new();
    private readonly HistoryService _history = HistoryService.Instance;

    private CancellationTokenSource? _previewCts;
    private CancellationTokenSource? _downloadCts;

    // ── URL & playlist detection (mirrors the WinUI DownloadViewModel) ───────

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPlaylist))]
    [NotifyPropertyChangedFor(nameof(PlaylistMessage))]
    private string _url = string.Empty;

    partial void OnUrlChanged(string value) => _ = FetchPreviewDebounced(value);

    public bool IsPlaylist => Url.Contains("playlist") || Url.Contains("list=");

    public string PlaylistMessage => IsPlaylist
        ? "All videos in this playlist will be downloaded to a subfolder."
        : string.Empty;

    // ── Video preview (YouTube URLs only, debounced — as in the WinUI app) ───

    [ObservableProperty] private bool   _isPreviewVisible;
    [ObservableProperty] private bool   _isPreviewLoading;
    [ObservableProperty] private string _videoTitle     = string.Empty;
    [ObservableProperty] private string _channelName    = string.Empty;
    [ObservableProperty] private string _videoDuration  = string.Empty;
    [ObservableProperty] private string _previewLabel   = "Video preview";

    private async Task FetchPreviewDebounced(string url)
    {
        _previewCts?.Cancel();
        _previewCts = new CancellationTokenSource();
        var ct = _previewCts.Token;

        IsPreviewVisible = false;
        IsPreviewLoading = false;

        if (string.IsNullOrWhiteSpace(url)) return;
        if (!url.Contains("youtube.com/") && !url.Contains("youtu.be/")) return;

        try
        {
            await Task.Delay(PreviewDebounceMs, ct);
            IsPreviewLoading = true;

            var info = await YtDlpService.FetchVideoInfoAsync(url, ct, playlistFirstOnly: IsPlaylist);
            if (ct.IsCancellationRequested) return;

            IsPreviewLoading = false;
            if (info is null) return;

            VideoTitle    = info.Title;
            ChannelName   = info.Channel;
            VideoDuration = info.DurationFormatted;
            PreviewLabel  = IsPlaylist ? "First video in playlist" : "Video preview";
            IsPreviewVisible = true;
        }
        catch (TaskCanceledException) { IsPreviewLoading = false; }
        catch                        { IsPreviewLoading = false; }
    }

    // ── Format & quality ──────────────────────────────────────────────────────

    /// <summary>Picker labels — stored/reported formats are the lowercase form.</summary>
    public IReadOnlyList<string> Formats { get; } = new[] { "MP4", "MP3", "AVI", "WAV" };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowQuality))]
    private string _selectedFormat = "MP4";

    /// <summary>Quality is meaningless for audio-only formats — hide the picker.</summary>
    public bool ShowQuality => SelectedFormat is not ("MP3" or "WAV");

    public IReadOnlyList<string> Qualities { get; } = new()
    {
        "Best available", "2160p (4K)", "1440p", "1080p", "720p", "480p", "360p"
    };

    [ObservableProperty] private string _selectedQuality = "Best available";

    // ── Output folder ─────────────────────────────────────────────────────────

    [ObservableProperty]
    private string _outputFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");

    partial void OnOutputFolderChanged(string value)
    {
        if (AppSettings.Instance.RememberOutputFolder)
            AppSettings.Instance.LastOutputFolder = value;
    }

    // ── Progress & download state ─────────────────────────────────────────────

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    private bool _isBusy;

    /// <summary>MAUI's ProgressBar takes 0..1; WinUI's took 0..100.</summary>
    [ObservableProperty] private double _progressFraction;
    [ObservableProperty] private bool   _isIndeterminate;
    [ObservableProperty] private string _progressStatus = string.Empty;
    [ObservableProperty] private string _progressDetail = string.Empty;
    [ObservableProperty] private string _doneMessage   = string.Empty;
    [ObservableProperty] private bool   _isDoneVisible;
    [ObservableProperty] private bool   _hasError;
    [ObservableProperty] private string _errorDetail   = string.Empty;

    public bool IsNotBusy => !IsBusy;

    // ── Commands ──────────────────────────────────────────────────────────────

    [RelayCommand]
    private async Task PasteAsync()
    {
        var text = await Clipboard.GetTextAsync();
        if (!string.IsNullOrWhiteSpace(text))
            Url = text;
    }

    [RelayCommand]
    private async Task DownloadAsync()
    {
        if (IsBusy || string.IsNullOrWhiteSpace(Url)) return;

        _downloadCts = new CancellationTokenSource();

        IsBusy         = true;
        IsDoneVisible  = false;
        HasError       = false;
        DoneMessage    = string.Empty;
        ErrorDetail    = string.Empty;
        IsIndeterminate = true;
        ProgressFraction = 0;
        ProgressStatus = "Fetching video info…";
        ProgressDetail = "Connecting to YouTube…";

        try
        {
            var options = new DownloadOptions
            {
                Url          = Url,
                Format       = SelectedFormat.ToLowerInvariant(),
                Quality      = SelectedQuality,
                OutputFolder = OutputFolder,
                IsPlaylist   = IsPlaylist,
                EmbedMetadata = SelectedFormat is "MP3" or "WAV",
                // CookiesFromBrowser stays null here: browser detection is
                // Windows-registry based in the WinUI app, and the platform
                // equivalent for this shell is #21 scope.
            };

            // The return value is the final file path yt-dlp reported for
            // this download (issue #17); "Play file" needs it.
            var outputFilePath = await _ytDlp.DownloadAsync(options, OnProgress, _downloadCts.Token);

            // Issue #25: the completion display reads the options snapshot the
            // download actually ran with — never the live form.
            var (doneMessage, outputFolder) = CompletionDisplay.Build(options);
            DoneMessage   = doneMessage;
            IsDoneVisible = true;

            // Post-download action (issue #17) — targets the folder this
            // download ran with and the file yt-dlp reported. "None" is a no-op.
            PostDownloadActions.Run(
                AppSettings.Instance.PostDownloadAction, options.OutputFolder, outputFilePath);

            _history.Add(new DownloadHistoryItem
            {
                Title       = string.IsNullOrEmpty(VideoTitle) ? "Download" : VideoTitle,
                Url         = Url,
                OutputPath  = outputFolder,
                Format      = SelectedFormat,
                Quality     = SelectedQuality,
                CompletedAt = DateTime.Now,
                // Snapshot the exact options this download ran with so the
                // entry can be re-queued verbatim (issue #16).
                Mode        = DownloadHistoryItem.ModeSimple,
                Options     = options,
            });
        }
        catch (OperationCanceledException)
        {
            ProgressStatus   = string.Empty;
            ProgressDetail   = string.Empty;
            ProgressFraction = 0;
        }
        catch (Exception ex)
        {
            HasError    = true;
            ErrorDetail = "Couldn't complete the download. Check your connection and " +
                          "try the link again. " + ex.Message;
        }
        finally
        {
            IsBusy = false;
            _downloadCts?.Dispose();
            _downloadCts = null;
        }
    }

    [RelayCommand]
    private void CancelDownload() => _downloadCts?.Cancel();

    // ── Progress callback (yt-dlp stdout → main thread) ───────────────────────

    private void OnProgress(DownloadProgress progress)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            IsIndeterminate  = progress.IsIndeterminate;
            ProgressStatus   = progress.Status;
            ProgressDetail   = progress.Detail;
            ProgressFraction = progress.IsIndeterminate ? 0 : progress.Percent / 100.0;
        });
    }

    public SimpleModeViewModel()
    {
        // Restore the last used folder if the setting is enabled (as in the
        // WinUI app).
        if (AppSettings.Instance.RememberOutputFolder
            && !string.IsNullOrEmpty(AppSettings.Instance.LastOutputFolder))
        {
            _outputFolder = AppSettings.Instance.LastOutputFolder;
        }
    }
}