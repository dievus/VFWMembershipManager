using System.Windows;
using MembershipManager.Data;
using MembershipManager.Services;

namespace MembershipManager;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, args) =>
        {
            MessageBox.Show(args.Exception.Message, "VFW Membership Manager", MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };

        DatabaseInitializer.Initialize(DatabasePaths.DatabaseFile);
        var services = new AppServices(DatabasePaths.DatabaseFile);
        if (!ShowLogin(services))
        {
            Shutdown();
            return;
        }

        var main = new MainWindow(services);
        MainWindow = main;
        main.Closed += (_, _) => Shutdown();
        main.Show();
    }

    public static bool ShowLogin(AppServices services)
    {
        var login = new LoginWindow(services);
        return login.ShowDialog() == true;
    }
}
