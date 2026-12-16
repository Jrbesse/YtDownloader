using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using YtDownloader.Services;

namespace YtDownloader.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    [ObservableProperty] private string _ytDlpVersion  = "Checking…";
    [ObservableProperty] private string _ffmpegVersion = "Checking…";
    [ObservableProperty] private string _ffprobeVersion = "Checking…";
    [ObservableProperty] private string _atomicParsleyVersion = "Checking…";
    [ObservableProperty] private string _updateStatus  = string.Empty;
    [ObservableProperty] private bool   _isUpdating    = false;

    // ── Pass-throughs to AppSettings singleton ────────────────────────────────

    public bool ShowDiagnostics
    {
        get => AppSettings.Instance.ShowDiagnostics;
        set => AppSettings.Instance.ShowDiagnostics = value;
    }

    public bool ShowNotifications
    {
        get => AppSettings.Instance.ShowNotifications;
        set { AppSettings.Instance.ShowNotifications = value; OnPropertyChanged(); }
    }

    public bool AutoCheckUpdates
    {
        get => AppSettings.Instance.AutoCheckUpdates;
        set { AppSettings.Instance.AutoCheckUpdates = value; OnPropertyChanged(); }
    }

    public bool RememberOutputFolder
    {
        get => AppSettings.Instance.RememberOutputFolder;
        set { AppSettings.Instance.RememberOutputFolder = value; OnPropertyChanged(); }
    }

    public bool VerboseLogging
    {
        get => AppSettings.Instance.VerboseLogging;
        set { AppSettings.Instance.VerboseLogging = value; OnPropertyChanged(); }
    }

    public bool IsAdvancedMode
    {
        get => AppSettings.Instance.IsAdvancedMode;
        set
        {
            if (AppSettings.Instance.IsAdvancedMode == value) return;
            AppSettings.Instance.IsAdvancedMode = value;
            OnPropertyChanged();
            AdvancedModeChanged?.Invoke(value);
        }
    }

    /// <summary>Fired when the user toggles Advanced Mode so MainWindow can react.</summary>
    public static event Action<bool>? AdvancedModeChanged;

    // Theme: bound to a ComboBox with items "System", "Light", "Dark"
    public string SelectedTheme
    {
        get => AppSettings.Instance.Theme;
        set
        {
            if (AppSettings.Instance.Theme == value) return;
            AppSettings.Instance.Theme = value;
            OnPropertyChanged();
        }
    }

    public List<string> AvailableThemes { get; } = new() { "System", "Light", "Dark" };

    // Post-download action (issue #17): bound to a ComboBox whose items are
    // the three action names; the persisted setting is the same string, and
    // unknown persisted values are normalized by AppSettings on load.
    public List<string> PostDownloadActionOptions { get; } = new(PostDownloadActions.Options);

    public string SelectedPostDownloadAction
    {
        get => AppSettings.Instance.PostDownloadAction;
        set
        {
            if (AppSettings.Instance.PostDownloadAction == value) return;
            AppSettings.Instance.PostDownloadAction = value;
            OnPropertyChanged();
        }
    }

    // Parallel downloads (issue #15): bound to a ComboBox whose items are
    // "1".."8" — strings, mirroring the theme selector above. The persisted
    // setting is an int; the clamp keeps the selection in sync with the range
    // the queue processor will actually honor.
    public List<string> ParallelDownloadsOptions { get; } = new(
        Enumerable.Range(AppSettings.ParallelDownloadsMin,
                         AppSettings.ParallelDownloadsMax - AppSettings.ParallelDownloadsMin + 1)
                  .Select(n => n.ToString()));

    public string SelectedParallelDownloads
    {
        get => Math.Clamp(AppSettings.Instance.MaxParallelDownloads,
                          AppSettings.ParallelDownloadsMin,
                          AppSettings.ParallelDownloadsMax).ToString();
        set
        {
            if (!int.TryParse(value, out var parsed)) return;
            var clamped = Math.Clamp(parsed,
                                     AppSettings.ParallelDownloadsMin,
                                     AppSettings.ParallelDownloadsMax);
            if (AppSettings.Instance.MaxParallelDownloads == clamped) return;
            AppSettings.Instance.MaxParallelDownloads = clamped;
            OnPropertyChanged();
        }
    }

    // ── Dependency versions ───────────────────────────────────────────────────

    public async Task LoadVersionsAsync()
    {
        YtDlpVersion         = await YtDlpService.GetVersionAsync("yt-dlp")        ?? "Not found";
        FfmpegVersion        = await YtDlpService.GetVersionAsync("ffmpeg")        ?? "Not found";
        FfprobeVersion       = await YtDlpService.GetVersionAsync("ffprobe")       ?? "Not found";
        AtomicParsleyVersion = await YtDlpService.GetVersionAsync("AtomicParsley") ?? "Not found";
    }

    [RelayCommand]
    private async Task CheckUpdates()
    {
        IsUpdating   = true;
        UpdateStatus = "Checking…";

        YtDlpUpdaterService.StatusChanged += OnUpdateStatus;
        await YtDlpUpdaterService.CheckAndUpdateAsync();
        YtDlpUpdaterService.StatusChanged -= OnUpdateStatus;

        YtDlpVersion = await YtDlpService.GetVersionAsync("yt-dlp") ?? "Not found";
        IsUpdating   = false;
    }

    private void OnUpdateStatus(string message) => UpdateStatus = message;
}
