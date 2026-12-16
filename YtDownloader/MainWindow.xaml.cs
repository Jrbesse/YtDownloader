using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using YtDownloader.Models;
using YtDownloader.Services;
using YtDownloader.ViewModels;
using YtDownloader.Views;

namespace YtDownloader;

public sealed partial class MainWindow : Window
{
    private readonly DispatcherQueue _dispatcher = DispatcherQueue.GetForCurrentThread();

    public MainWindow()
    {
        InitializeComponent();

        this.AppWindow.Resize(new Windows.Graphics.SizeInt32(800, 950));
        this.AppWindow.SetIcon("app.ico");

        // Set theme on RootGrid synchronously before first render
        RootGrid.RequestedTheme = AppSettings.Instance.Theme switch
        {
            "Light" => ElementTheme.Light,
            "Dark"  => ElementTheme.Dark,
            _       => ElementTheme.Default,
        };

        // Reflect the persisted Advanced Mode state immediately
        AdvancedNavItem.Visibility = AppSettings.Instance.IsAdvancedMode
            ? Visibility.Visible
            : Visibility.Collapsed;

        // React when the user toggles Advanced Mode in Settings
        SettingsViewModel.AdvancedModeChanged += OnAdvancedModeChanged;
        Closed += (_, _) => SettingsViewModel.AdvancedModeChanged -= OnAdvancedModeChanged;

        ContentFrame.Navigate(typeof(DownloadPage));
        NavView.SelectedItem = NavView.MenuItems[0];
    }

    public FrameworkElement RootElement => RootGrid;

    private void OnAdvancedModeChanged(bool isEnabled)
    {
        _dispatcher.TryEnqueue(() =>
        {
            AdvancedNavItem.Visibility = isEnabled ? Visibility.Visible : Visibility.Collapsed;

            // If the user turned off Advanced Mode while on the Advanced page, navigate away
            if (!isEnabled && ContentFrame.CurrentSourcePageType == typeof(AdvancedPage))
            {
                ContentFrame.Navigate(typeof(DownloadPage));
                NavView.SelectedItem = NavView.MenuItems[0];
            }
        });
    }

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.IsSettingsSelected)
        {
            ContentFrame.Navigate(typeof(SettingsPage));
            return;
        }

        if (args.SelectedItem is NavigationViewItem item)
        {
            switch (item.Tag?.ToString())
            {
                case "download":
                    ContentFrame.Navigate(typeof(DownloadPage));
                    break;
                case "history":
                    ContentFrame.Navigate(typeof(HistoryPage));
                    break;
                case "advanced":
                    ContentFrame.Navigate(typeof(AdvancedPage));
                    break;
            }
        }
    }

    /// <summary>
    /// Handles a re-queue request from the History page (issue #16): hands the
    /// entry's original options to the matching download form and navigates
    /// there. The form's view model takes <see cref="RequeueHandoff.Pending"/>
    /// in its constructor; the follow-up below covers the case where the
    /// frame reuses an already-constructed page — no new view model, so
    /// nothing would ever consume the request.
    /// </summary>
    public void RequeueFromHistory(DownloadHistoryItem item)
    {
        var options  = item.BuildRequeueOptions();
        var advanced = item.IsAdvancedRequeue;

        RequeueHandoff.Pending = new RequeueRequest(options, advanced);

        var navItem = NavView.MenuItems
            .OfType<NavigationViewItem>()
            .FirstOrDefault(nvi => nvi.Tag?.ToString() == (advanced ? "advanced" : "download"));

        if (navItem is { Visibility: Visibility.Visible })
        {
            // Selecting the nav item routes through the normal page navigation.
            NavView.SelectedItem = navItem;
        }
        else
        {
            // The Advanced nav item is hidden while Advanced Mode is off, and
            // a collapsed item may not raise a selection change — navigate
            // directly so the original options are still restored.
            ContentFrame.Navigate(advanced ? typeof(AdvancedPage) : typeof(DownloadPage));
        }

        // If the frame reused a cached page, its view model already exists and
        // never saw the handoff; apply it here. When navigation constructed a
        // fresh page, that page's view model already took the request and
        // Pending is null, so this is a no-op.
        if (RequeueHandoff.Pending is { } pending && pending.ToAdvancedForm == advanced)
        {
            switch (ContentFrame.Content)
            {
                case DownloadPage page when !advanced:
                    RequeueHandoff.Pending = null;
                    page.ViewModel.ApplyRequeue(pending.Options);
                    break;
                case AdvancedPage page when advanced:
                    RequeueHandoff.Pending = null;
                    page.ViewModel.ApplyRequeue(pending.Options);
                    break;
            }
        }
    }
}
