using YtDownloader.Models;

namespace YtDownloader.Services;

/// <summary>
/// The Simple Mode completion rule (issue #25): the "Saved to …" message and
/// the recorded output path both come from the options snapshot the download
/// actually ran with — never from the live form, which can be edited while a
/// download is in flight. Shared by the WinUI app and the MAUI shell so the
/// two front-ends cannot drift apart.
/// </summary>
public static class CompletionDisplay
{
    /// <summary>
    /// Builds the completion display values from the options snapshot the
    /// download ran with: the "Saved to …" message and the output path to
    /// record in history.
    /// </summary>
    public static (string DoneMessage, string OutputPath) Build(DownloadOptions ranWith)
    {
        var folder = ranWith.OutputFolder ?? string.Empty;
        return ($"Saved to {folder}", folder);
    }
}