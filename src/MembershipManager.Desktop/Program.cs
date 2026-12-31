using Avalonia;
using System;
using System.Numerics;
using MembershipManager.Data;
using MembershipManager.Services;

namespace MembershipManager;

internal static class Program
{
    // Reports and Excel import/export use System.Data, which loads this assembly at runtime.
    private static readonly Type NumericsRoot = typeof(BigInteger);

    public static bool IsPrimaryInstance { get; private set; } = true;

    [STAThread]
    public static void Main(string[] args)
    {
        _ = NumericsRoot;
        if (UpdateApply.TryRun(args))
        {
            return;
        }

        IsPrimaryInstance = SingleInstance.TryAcquire();
        if (!IsPrimaryInstance)
        {
            SingleInstance.ActivateExisting();
        }

        try
        {
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
        finally
        {
            if (IsPrimaryInstance)
            {
                SingleInstance.Release();
            }
        }
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
