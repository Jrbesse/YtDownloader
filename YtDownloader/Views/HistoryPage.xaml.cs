using Microsoft.UI.Xaml.Controls;
using System.Diagnostics;
using YtDownloader.Models;
using YtDownloader.ViewModels;

namespace YtDownloader.Views;

public sealed partial class HistoryPage : Page
{
    public HistoryViewModel ViewModel { get; } = new HistoryViewModel();

    public HistoryPage()
    {
        InitializeComponent();
    }

    private void OpenHistoryItem_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string path)
        {
            Process.Start("explorer.exe", $"/select,\"{path}\"");
        }
    }

    /// <summary>
    /// Hands the entry to MainWindow, which restores the original options
    /// into the matching download form and navigates there (issue #16).
    /// Inside the list template the button's DataContext is the item itself.
    /// </summary>
    private void RequeueHistoryItem_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        if (sender is Button btn && btn.DataContext is DownloadHistoryItem item)
        {
            App.MainWindow?.RequeueFromHistory(item);
        }
    }

    private void ClearAll_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        ViewModel.ClearHistory();
    }
}
