using Avalonia;
using System;
using System.Numerics;
using MembershipManager.Services;

namespace MembershipManager;

internal static class Program
{
    // Reports and Excel import/export use System.Data, which loads this assembly at runtime.
    private static readonly Type NumericsRoot = typeof(BigInteger);

    [STAThread]
    public static void Main(string[] args)
    {
        _ = NumericsRoot;
        if (UpdateApply.TryRun(args))
        {
            return;
        }

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
