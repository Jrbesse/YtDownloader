using CommunityToolkit.Mvvm.ComponentModel;
using System.Text.Json;

namespace YtDownloader.Services;

/// <summary>
/// Persisted app-wide settings. Saved to the path from <see cref="IAppStoragePaths"/>
/// — by default %LocalAppData%\YtDownloader\settings.json — on every change.
///
/// Add new settings as [ObservableProperty] fields and call Save()
/// in the corresponding partial On___Changed method.
/// </summary>
public partial class AppSettings : ObservableObject
{
    private static readonly Lazy<AppSettings> _lazyInstance = new(() => new AppSettings());
    public static AppSettings Instance => _lazyInstance.Value;

    private readonly IAppStoragePaths _storage;
    private readonly string? _overridePath;

    private string SettingsPath
    {
        get
        {
            if (_overridePath is not null) return _overridePath;
            return _storage.SettingsPath;
        }
    }

    // ── Settings properties ───────────────────────────────────────────────────

    /// <summary>Minimum allowed value for <see cref="MaxParallelDownloads"/>.</summary>
    public const int ParallelDownloadsMin = 1;

    /// <summary>Maximum allowed value for <see cref="MaxParallelDownloads"/>.</summary>
    public const int ParallelDownloadsMax = 8;

    [ObservableProperty] private bool   _showDiagnostics     = false;
    [ObservableProperty] private string _theme               = "System"; // "Light" | "Dark" | "System"
    [ObservableProperty] private bool   _isAdvancedMode      = false;
    [ObservableProperty] private bool   _showNotifications   = true;
    [ObservableProperty] private bool   _autoCheckUpdates    = true;
    [ObservableProperty] private bool   _rememberOutputFolder = true;
    [ObservableProperty] private string _lastOutputFolder    = string.Empty;
    [ObservableProperty] private bool   _verboseLogging      = false;

    /// <summary>
    /// How many Advanced Mode queue items may download at once (issue #15).
    /// Values outside <see cref="ParallelDownloadsMin"/>..<see cref="ParallelDownloadsMax"/>
    /// are clamped when the settings file is loaded.
    /// </summary>
    [ObservableProperty] private int    _maxParallelDownloads = 2;

    /// <summary>
    /// What happens when a download completes (issue #17): one of
    /// <see cref="PostDownloadActions.Options"/> — "None" (default, the
    /// pre-#17 behavior), "Open folder", or "Play file". Unrecognized values
    /// in the settings file are normalized to "None" when loaded.
    /// </summary>
    [ObservableProperty] private string _postDownloadAction = PostDownloadActions.NoneValue;

    // Auto-save whenever any setting changes
    partial void OnShowDiagnosticsChanged(bool value)      => Save();
    partial void OnThemeChanged(string value)              => Save();
    partial void OnIsAdvancedModeChanged(bool value)       => Save();
    partial void OnShowNotificationsChanged(bool value)    => Save();
    partial void OnAutoCheckUpdatesChanged(bool value)     => Save();
    partial void OnRememberOutputFolderChanged(bool value) => Save();
    partial void OnLastOutputFolderChanged(string value)   => Save();
    partial void OnVerboseLoggingChanged(bool value)       => Save();
    partial void OnMaxParallelDownloadsChanged(int value)  => Save();
    partial void OnPostDownloadActionChanged(string value) => Save();

    // ── Serialization model ───────────────────────────────────────────────────

    // Non-positional class so adding/removing fields never breaks existing JSON files.
    // System.Text.Json matches by property name, so old files missing new keys will
    // simply use the defaults defined below.
    private class SettingsData
    {
        public bool   ShowDiagnostics      { get; init; } = false;
        public string Theme                { get; init; } = "System";
        public bool   IsAdvancedMode       { get; init; } = false;
        public bool   ShowNotifications    { get; init; } = true;
        public bool   AutoCheckUpdates     { get; init; } = true;
        public bool   RememberOutputFolder { get; init; } = true;
        public string LastOutputFolder     { get; init; } = string.Empty;
        public bool   VerboseLogging       { get; init; } = false;
        public int    MaxParallelDownloads { get; init; } = 2;
        public string PostDownloadAction   { get; init; } = PostDownloadActions.NoneValue;
    }

    // ── Load / Save ───────────────────────────────────────────────────────────

    private AppSettings()
        : this(LocalAppDataStoragePaths.Instance)
    {
    }

    /// <summary>
    /// Constructor for unit tests and platform front-ends with their own
    /// storage convention (issue #20) — persists through the supplied paths
    /// instead of the AppData default.
    /// </summary>
    internal AppSettings(IAppStoragePaths storagePaths)
    {
        if (storagePaths is null)
            throw new ArgumentException("Storage paths must not be null.", nameof(storagePaths));
        _storage = storagePaths;
        Load();
    }

    /// <summary>Internal constructor for unit tests — uses the supplied path instead of AppData.</summary>
    internal AppSettings(string settingsPath)
    {
        if (string.IsNullOrWhiteSpace(settingsPath))
            throw new ArgumentException("Settings path must not be null or whitespace.", nameof(settingsPath));
        _storage = LocalAppDataStoragePaths.Instance; // unused — _overridePath wins
        _overridePath = Path.GetFullPath(settingsPath);
        Load();
    }

    private void Load()
    {
        try
        {
            var path = SettingsPath;
            if (!File.Exists(path)) return;

            var json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json)) return;

            var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var data = JsonSerializer.Deserialize<SettingsData>(json, opts);
            if (data is null) return;

            // Set backing fields directly to avoid triggering Save() during load
            _showDiagnostics      = data.ShowDiagnostics;
            _theme                = data.Theme ?? "System";
            _isAdvancedMode       = data.IsAdvancedMode;
            _showNotifications    = data.ShowNotifications;
            _autoCheckUpdates     = data.AutoCheckUpdates;
            _rememberOutputFolder = data.RememberOutputFolder;
            _lastOutputFolder     = data.LastOutputFolder ?? string.Empty;
            _verboseLogging       = data.VerboseLogging;
            // Hand-edited or corrupt values are clamped, never trusted.
            _maxParallelDownloads = Math.Clamp(data.MaxParallelDownloads,
                                               ParallelDownloadsMin, ParallelDownloadsMax);
            // Same rule for the action: unrecognized values normalize to
            // "None" rather than being trusted verbatim.
            _postDownloadAction   = PostDownloadActions.Normalize(data.PostDownloadAction);
        }
        catch
        {
            // Corrupt settings — silently fall back to defaults
        }
    }

    private void Save()
    {
        try
        {
            var path = SettingsPath;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);

            var data = new SettingsData
            {
                ShowDiagnostics      = ShowDiagnostics,
                Theme                = Theme,
                IsAdvancedMode       = IsAdvancedMode,
                ShowNotifications    = ShowNotifications,
                AutoCheckUpdates     = AutoCheckUpdates,
                RememberOutputFolder = RememberOutputFolder,
                LastOutputFolder     = LastOutputFolder,
                VerboseLogging       = VerboseLogging,
                MaxParallelDownloads = MaxParallelDownloads,
                PostDownloadAction   = PostDownloadAction,
            };

            var json = JsonSerializer.Serialize(data,
                new JsonSerializerOptions { WriteIndented = true });

            var tmp = path + ".tmp";
            File.WriteAllText(tmp, json);
            File.Move(tmp, path, overwrite: true);
        }
        catch
        {
            // Never crash the app over a settings save failure
        }
    }
}
