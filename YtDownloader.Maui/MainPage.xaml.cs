using YtDownloader.Maui.ViewModels;

namespace YtDownloader.Maui;

public partial class MainPage : ContentPage
{
    public MainPage()
    {
        InitializeComponent();
        BindingContext = new SimpleModeViewModel();
    }
}