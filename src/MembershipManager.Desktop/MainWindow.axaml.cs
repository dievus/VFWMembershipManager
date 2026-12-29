using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Interactivity;
using MembershipManager.Services;
using MembershipManager.ViewModels;

namespace MembershipManager;

public partial class MainWindow : Window
{
    private readonly AppServices _services;

    public MainWindow()
    {
        InitializeComponent();
        _services = null!;
    }

    public MainWindow(AppServices services)
    {
        InitializeComponent();
        _services = services;
        DataContext = new MainViewModel(services);
    }

    private async void SignOut_Click(object? sender, RoutedEventArgs e)
    {
        if (_services.CurrentUser is not null)
        {
            _services.Activity.Write("Signed out", $"{_services.CurrentUser.DisplayName} signed out of the desktop app.");
        }

        _services.CurrentUser = null;
        Hide();
        var desktop = Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
        if (await App.ShowLoginAsync(desktop, _services))
        {
            DataContext = new MainViewModel(_services);
            AppDialogs.Owner = this;
            Show();
            return;
        }

        desktop?.Shutdown();
    }
}
