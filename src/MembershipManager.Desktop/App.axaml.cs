using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using MembershipManager.Data;
using MembershipManager.Services;

namespace MembershipManager;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        Dispatcher.UIThread.UnhandledException += async (_, args) =>
        {
            args.Handled = true;
            await AppDialogs.AlertAsync(args.Exception.Message, "VFW Post Manager");
        };

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            if (!Program.IsPrimaryInstance)
            {
                _ = RejectSecondInstanceAsync(desktop);
                base.OnFrameworkInitializationCompleted();
                return;
            }

            _ = StartAsync(desktop);
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static async Task RejectSecondInstanceAsync(IClassicDesktopStyleApplicationLifetime desktop)
    {
        await AppDialogs.AlertAsync(SingleInstance.AlreadyRunningMessage, "VFW Post Manager");
        desktop.Shutdown();
    }

    private static async Task StartAsync(IClassicDesktopStyleApplicationLifetime desktop)
    {
        try
        {
            DatabasePaths.MigrateLegacyDataIfNeeded();
            DatabaseInitializer.Initialize(DatabasePaths.DatabaseFile);
            var services = new AppServices(DatabasePaths.DatabaseFile);
            desktop.Exit += (_, _) => services.Web.Stop();
            services.Web.ApplySoon();
            if (!await ShowLoginAsync(desktop, services))
            {
                desktop.Shutdown();
                return;
            }

            var main = new MainWindow(services);
            AppDialogs.Owner = main;
            desktop.MainWindow = main;
            main.Closed += (_, _) => desktop.Shutdown();
            main.Show();
        }
        catch (Exception ex)
        {
            await AppDialogs.AlertAsync(ex.Message, "VFW Post Manager");
            desktop.Shutdown();
        }
    }

    public static async Task<bool> ShowLoginAsync(IClassicDesktopStyleApplicationLifetime? desktop, AppServices services)
    {
        var login = new LoginWindow(services);
        if (desktop is not null && desktop.MainWindow is null)
        {
            desktop.MainWindow = login;
        }

        AppDialogs.Owner = login;
        login.Show();
        var signedIn = await login.WaitForCloseAsync();
        if (!signedIn)
        {
            login.Close();
        }

        return signedIn;
    }
}
