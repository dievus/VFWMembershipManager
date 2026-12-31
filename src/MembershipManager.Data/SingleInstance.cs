using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MembershipManager.Data;

public static class SingleInstance
{
    public const string MutexName = @"Local\VfwPostManager.SingleInstance";
    public const string AlreadyRunningMessage = "VFW Post Manager is already running.";

    private static Mutex? _mutex;

    public static bool TryAcquire(string? mutexName = null)
    {
        try
        {
            _mutex = new Mutex(initiallyOwned: true, mutexName ?? MutexName, out var createdNew);
            if (createdNew)
            {
                return true;
            }
        }
        catch (AbandonedMutexException ex)
        {
            _mutex = ex.Mutex;
            return _mutex is not null;
        }

        _mutex.Dispose();
        _mutex = null;
        return false;
    }

    public static void Release()
    {
        if (_mutex is null)
        {
            return;
        }

        try
        {
            _mutex.ReleaseMutex();
        }
        catch (ApplicationException)
        {
        }

        _mutex.Dispose();
        _mutex = null;
    }

    public static void ActivateExisting()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        foreach (var process in Process.GetProcessesByName("PostManager"))
        {
            try
            {
                if (process.Id == Environment.ProcessId)
                {
                    continue;
                }

                var handle = process.MainWindowHandle;
                if (handle == IntPtr.Zero)
                {
                    continue;
                }

                ShowWindow(handle, 9);
                SetForegroundWindow(handle);
                return;
            }
            catch (InvalidOperationException)
            {
            }
            finally
            {
                process.Dispose();
            }
        }
    }

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
}
