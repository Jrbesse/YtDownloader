using System.Diagnostics;

namespace YtDownloader.Services;

/// <summary>
/// The action performed when a download completes (issue #17). Persisted as
/// one of the strings in <see cref="PostDownloadActions"/> on
/// <see cref="AppSettings.PostDownloadAction"/>.
/// </summary>
public enum PostDownloadActionKind
{
    /// <summary>Do nothing — the pre-#17 behavior (toast only).</summary>
    None,

    /// <summary>Open the output folder in Explorer.</summary>
    OpenFolder,

    /// <summary>Open the finished file with the OS default handler.</summary>
    PlayFile,
}

/// <summary>
/// Runs the user-configured post-download action (issue #17): open the
/// output folder, or play the finished file with its default associated
/// app. The choice lives in <see cref="AppSettings.PostDownloadAction"/>
/// and applies to both Simple and Advanced modes; the default is
/// <see cref="NoneValue"/> so nothing changes until the user opts in.
///
/// Every launch goes through <see cref="IProcessLauncher"/> so the dispatch
/// is unit-testable without spawning processes, and the whole run is
/// wrapped so a failure can never crash the app after a completed download.
/// </summary>
public static class PostDownloadActions
{
    /// <summary>Persisted value: do nothing (default).</summary>
    public const string NoneValue       = "None";

    /// <summary>Persisted value: open the output folder in Explorer.</summary>
    public const string OpenFolderValue = "Open folder";

    /// <summary>Persisted value: play the finished file with its default app.</summary>
    public const string PlayFileValue   = "Play file";

    /// <summary>The three selectable actions, in settings-UI order.</summary>
    public static IReadOnlyList<string> Options { get; } =
        new[] { NoneValue, OpenFolderValue, PlayFileValue };

    /// <summary>
    /// Maps a persisted value onto one of <see cref="Options"/>, ignoring
    /// case and spaces ("openfolder" and "OPEN FOLDER" both normalize to
    /// "Open folder"). Anything unrecognized — including null and empty —
    /// normalizes to <see cref="NoneValue"/>; hand-edited settings files
    /// are normalized, never trusted verbatim.
    /// </summary>
    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return NoneValue;

        var compact = value.Replace(" ", string.Empty);
        foreach (var option in Options)
        {
            if (string.Equals(option.Replace(" ", string.Empty), compact,
                              StringComparison.OrdinalIgnoreCase))
                return option;
        }
        return NoneValue;
    }

    /// <summary>Parses a persisted value onto the action kind; unknown → <see cref="PostDownloadActionKind.None"/>.</summary>
    public static PostDownloadActionKind Parse(string? value) => Normalize(value) switch
    {
        OpenFolderValue => PostDownloadActionKind.OpenFolder,
        PlayFileValue   => PostDownloadActionKind.PlayFile,
        _               => PostDownloadActionKind.None,
    };

    /// <summary>
    /// Runs the configured action for a completed download.
    /// </summary>
    /// <param name="setting">The persisted setting value (see <see cref="AppSettings.PostDownloadAction"/>).</param>
    /// <param name="outputFolder">The folder the download actually wrote to.</param>
    /// <param name="outputFilePath">
    /// The final file path yt-dlp reported for the download (null when it
    /// could not be determined); only <see cref="PlayFileValue"/> uses it.
    /// </param>
    public static void Run(string? setting, string outputFolder, string? outputFilePath) =>
        Run(setting, outputFolder, outputFilePath, new ShellProcessLauncher());

    /// <summary>Internal overload with an injected launcher — unit tests fake the process start.</summary>
    internal static void Run(string? setting, string outputFolder, string? outputFilePath,
                             IProcessLauncher launcher)
    {
        try
        {
            switch (Parse(setting))
            {
                case PostDownloadActionKind.None:
                    return;

                case PostDownloadActionKind.OpenFolder:
                    OpenFolder(outputFolder, launcher);
                    return;

                case PostDownloadActionKind.PlayFile:
                    // Play the file yt-dlp reported when it exists; otherwise
                    // fall back to showing the folder so the user still lands
                    // on the download.
                    if (!string.IsNullOrWhiteSpace(outputFilePath)
                        && File.Exists(outputFilePath))
                    {
                        // UseShellExecute lets the OS resolve the file's
                        // default associated app (the issue's "play file").
                        launcher.Launch(outputFilePath, null, useShellExecute: true);
                    }
                    else
                    {
                        OpenFolder(outputFolder, launcher);
                    }
                    return;
            }
        }
        catch
        {
            // Never crash the app over a post-download action failure.
        }
    }

    private static void OpenFolder(string outputFolder, IProcessLauncher launcher)
    {
        if (string.IsNullOrWhiteSpace(outputFolder)) return;

        // Same launch the manual "Open folder" buttons use.
        launcher.Launch("explorer.exe", $"\"{outputFolder}\"", useShellExecute: false);
    }
}

/// <summary>
/// Seam for starting processes, so <see cref="PostDownloadActions"/> can be
/// unit-tested without spawning anything (the suite's no-process rule).
/// </summary>
internal interface IProcessLauncher
{
    void Launch(string fileName, string? arguments, bool useShellExecute);
}

/// <summary>Production launcher: starts the process via .NET's Process API.</summary>
internal sealed class ShellProcessLauncher : IProcessLauncher
{
    public void Launch(string fileName, string? arguments, bool useShellExecute)
    {
        var psi = new ProcessStartInfo
        {
            FileName        = fileName,
            UseShellExecute = useShellExecute,
            CreateNoWindow  = true,
        };

        if (!string.IsNullOrEmpty(arguments))
            psi.Arguments = arguments;

        Process.Start(psi);
    }
}
