using YtDownloader.Models;

namespace YtDownloader.Services;

/// <summary>
/// A re-queue request handed from the History page to the download form that
/// should run it again (issue #16).
/// </summary>
/// <param name="Options">The options to restore into the form.</param>
/// <param name="ToAdvancedForm">
/// True when the request belongs on the Advanced form, false for Simple.
/// </param>
public sealed record RequeueRequest(DownloadOptions Options, bool ToAdvancedForm);

/// <summary>
/// One-shot handoff slot between the History page and the target form's view
/// model. WinUI 3 pages are constructed by the navigation frame with no
/// arguments, so the request is parked here just before navigation and taken
/// exactly once by the view model that owns the target form.
/// </summary>
public static class RequeueHandoff
{
    public static RequeueRequest? Pending { get; set; }

    /// <summary>
    /// Returns the pending request when it targets <paramref name="advancedForm"/>,
    /// clearing the slot so it is applied exactly once. Returns null when
    /// nothing is pending or the pending request targets the other form — in
    /// that case the slot is left untouched for the matching view model.
    /// </summary>
    public static RequeueRequest? Consume(bool advancedForm)
    {
        if (Pending is { } request && request.ToAdvancedForm == advancedForm)
        {
            Pending = null;
            return request;
        }
        return null;
    }
}