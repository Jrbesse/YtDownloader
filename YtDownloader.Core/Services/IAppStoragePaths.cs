namespace YtDownloader.Services;

/// <summary>
/// Filesystem locations for the app's persisted data (issue #20). The WinUI
/// app and the MAUI shell both use the <see cref="LocalAppDataStoragePaths"/>
/// default today; a platform front-end with a different storage convention
/// (packaged apps, non-Windows targets — #21) injects its own implementation
/// instead of hardcoding paths.
/// </summary>
public interface IAppStoragePaths
{
    /// <summary>Absolute path of the settings JSON file.</summary>
    string SettingsPath { get; }

    /// <summary>Absolute path of the history JSON file.</summary>
    string HistoryPath { get; }
}

/// <summary>
/// Default storage locations: <c>%LocalAppData%\YtDownloader\</c> on Windows.
/// The resolution is the pre-#20 logic extracted verbatim from
/// <see cref="AppSettings"/> and <see cref="HistoryService"/>, fallbacks
/// included, so existing installs find their data exactly where it was.
/// </summary>
public sealed class LocalAppDataStoragePaths : IAppStoragePaths
{
    /// <summary>Shared instance — the class is stateless; paths are computed per access.</summary>
    public static LocalAppDataStoragePaths Instance { get; } = new();

    /// <inheritdoc />
    public string SettingsPath => Path.Combine(RootFolder, "settings.json");

    /// <inheritdoc />
    public string HistoryPath => Path.Combine(RootFolder, "history.json");

    // Computed fresh per access, like the pre-#20 code: avoids static
    // initializer ordering issues and picks up late environment changes.
    private static string RootFolder
    {
        get
        {
            var localAppData =
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

            if (string.IsNullOrEmpty(localAppData))
                localAppData = Environment.GetEnvironmentVariable("LOCALAPPDATA")
                    ?? AppContext.BaseDirectory;

            return Path.Combine(localAppData, "YtDownloader");
        }
    }
}