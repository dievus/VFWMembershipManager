using System.Windows;
using System.Windows.Threading;
using MembershipManager.Data;
using MembershipManager.Services;

namespace MembershipManager;

public partial class App : Application
{
    private AppServices? _services;

    protected override void OnStartup(StartupEventArgs e)
    {
        if (UpdateApply.TryRun(e.Args))
        {
            Shutdown();
            return;
        }

        if (!SingleInstance.TryAcquire())
        {
            SingleInstance.ActivateExisting();
            MessageBox.Show(SingleInstance.AlreadyRunningMessage, "VFW Post Manager", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        base.OnStartup(e);
        DispatcherUnhandledException += (_, args) =>
        {
            MessageBox.Show(args.Exception.Message, "VFW Post Manager", MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };

        DatabasePaths.MigrateLegacyDataIfNeeded();
        DatabaseInitializer.Initialize(DatabasePaths.DatabaseFile);
        _services = new AppServices(DatabasePaths.DatabaseFile);
        _services.Web.ApplySoon();
        if (!ShowLogin(_services))
        {
            Shutdown();
            return;
        }

        var main = new MainWindow(_services);
        MainWindow = main;
        main.Closed += (_, _) => Shutdown();
        main.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.Web.Stop();
        SingleInstance.Release();
        base.OnExit(e);
    }

    public static bool ShowLogin(AppServices services)
    {
        var login = new LoginWindow(services);
        var frame = new DispatcherFrame();
        login.Closed += (_, _) => frame.Continue = false;
        login.Show();
        Dispatcher.PushFrame(frame);
        return login.SignedIn;
    }
}
