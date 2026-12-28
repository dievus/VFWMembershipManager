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
    }

    private void SignOut_Click(object sender, RoutedEventArgs e)
    {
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
