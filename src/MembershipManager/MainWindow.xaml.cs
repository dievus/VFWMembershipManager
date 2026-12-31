using System.Windows;
using MembershipManager.Services;
using MembershipManager.ViewModels;

namespace MembershipManager;

public partial class MainWindow : Window
{
    private readonly AppServices _services;

    public MainWindow(AppServices services)
    {
        InitializeComponent();
        _services = services;
        DataContext = new MainViewModel(services);
        Loaded += async (_, _) => await OfferUpdateAsync();
    }

    private async Task OfferUpdateAsync()
    {
        try
        {
            var update = await _services.Updates.CheckAsync();
            if (update?.IsNewer != true)
            {
                return;
            }

            var answer = MessageBox.Show(
                this,
                update.Prompt + $"{Environment.NewLine}{Environment.NewLine}Install this update now?",
                "Update available",
                MessageBoxButton.YesNo,
                MessageBoxImage.Information);
            if (answer != MessageBoxResult.Yes)
            {
                return;
            }

            await _services.Updates.DownloadAndApplyAsync(update);
            Application.Current.Shutdown();
        }
        catch
        {
        }
    }

    private void SignOut_Click(object sender, RoutedEventArgs e)
    {
        if (_services.CurrentUser is not null)
        {
            _services.Activity.Write("Signed out", $"{_services.CurrentUser.DisplayName} signed out of the desktop app.");
        }

        _services.CurrentUser = null;
        Hide();
        if (App.ShowLogin(_services))
        {
            DataContext = new MainViewModel(_services);
            Show();
            return;
        }

        Application.Current.Shutdown();
    }
}
