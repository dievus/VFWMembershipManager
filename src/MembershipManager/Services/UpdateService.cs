using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http;
using MembershipManager.Data;

namespace MembershipManager.Services;

public sealed class UpdateService
{
    private static readonly HttpClient Http = CreateClient();

    public Version CurrentVersion => UpdateCatalog.CurrentVersion;

    public async Task<AppUpdate?> CheckAsync(CancellationToken cancellationToken = default)
    {
        using var response = await Http.GetAsync(UpdateCatalog.LatestUrl, cancellationToken);
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        return UpdateCatalog.Parse(json, CurrentVersion, UpdateCatalog.PlatformKey());
    }

    public async Task DownloadAndApplyAsync(AppUpdate update, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(update.DownloadUrl))
        {
            throw new InvalidOperationException("That release does not include a file for this computer.");
        }

        var directory = Path.Combine(Path.GetTempPath(), "vfw-post-manager-update");
        Directory.CreateDirectory(directory);
        var source = Path.Combine(directory, update.AssetName);
        await using (var download = await Http.GetStreamAsync(update.DownloadUrl, cancellationToken))
        await using (var file = File.Create(source))
        {
            await download.CopyToAsync(file, cancellationToken);
        }

        var platform = UpdateCatalog.PlatformKey();
        var target = platform switch
        {
            "win-portable" => Environment.ProcessPath ?? throw new InvalidOperationException("The running program could not be found."),
            "linux-deb" => "/opt/vfw-post-manager/PostManager",
            "win-setup" => source,
            _ => FindMacApp() ?? throw new InvalidOperationException("The Mac app could not be found.")
        };
        UpdateApply.Begin(source, target, UpdateCatalog.ApplyMode(platform));
    }

    private static string? FindMacApp()
    {
        var path = Environment.ProcessPath;
        while (!string.IsNullOrWhiteSpace(path))
        {
            if (path.EndsWith(".app", StringComparison.OrdinalIgnoreCase))
            {
                return path;
            }

            var parent = Path.GetDirectoryName(path);
            if (parent == path)
            {
                break;
            }

            path = parent;
        }

        return null;
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("VFWPostManager");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }
}

public static class UpdateApply
{
    public static bool TryRun(string[] args)
    {
        if (args.Length == 0 || !args[0].Equals("--apply-update", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var pid = ReadInt(args, "--pid");
        var source = ReadValue(args, "--source");
        var target = ReadValue(args, "--target");
        var mode = ReadValue(args, "--mode");
        if (pid is null || source is null || target is null || mode is null)
        {
            return true;
        }

        try
        {
            using var process = Process.GetProcessById(pid.Value);
            process.WaitForExit();
        }
        catch (ArgumentException)
        {
        }

        Thread.Sleep(750);
        Apply(source, target, mode);
        return true;
    }

    public static void Begin(string source, string target, string mode)
    {
        var helperDirectory = Path.Combine(Path.GetTempPath(), "vfw-post-manager-update", "helper");
        Directory.CreateDirectory(helperDirectory);
        var current = Environment.ProcessPath ?? throw new InvalidOperationException("The running program could not be found.");
        ProcessStartInfo start;
        if (OperatingSystem.IsWindows())
        {
            var helper = Path.Combine(helperDirectory, "PostManager-update.exe");
            File.Copy(current, helper, overwrite: true);
            start = new ProcessStartInfo(helper) { UseShellExecute = false };
            start.ArgumentList.Add("--apply-update");
            start.ArgumentList.Add("--pid");
            start.ArgumentList.Add(Environment.ProcessId.ToString());
            start.ArgumentList.Add("--source");
            start.ArgumentList.Add(source);
            start.ArgumentList.Add("--target");
            start.ArgumentList.Add(target);
            start.ArgumentList.Add("--mode");
            start.ArgumentList.Add(mode);
        }
        else
        {
            var script = Path.Combine(helperDirectory, "apply-update.sh");
            File.WriteAllText(script,
                "#!/bin/sh\n" +
                $"while kill -0 {Environment.ProcessId} 2>/dev/null; do sleep 0.2; done\n" +
                $"exec \"{current}\" --apply-update --pid {Environment.ProcessId} --source \"{source}\" --target \"{target}\" --mode {mode}\n");
            File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            start = new ProcessStartInfo("/bin/sh", script) { UseShellExecute = false };
        }

        Process.Start(start);
    }

    private static void Apply(string source, string target, string mode)
    {
        switch (mode)
        {
            case "portable":
                File.Copy(source, target, overwrite: true);
                Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
                break;
            case "setup":
                Process.Start(new ProcessStartInfo(source) { UseShellExecute = true });
                break;
            case "deb":
                Run("pkexec", $"dpkg -i \"{source}\"");
                if (File.Exists(target))
                {
                    Process.Start(new ProcessStartInfo(target) { UseShellExecute = false });
                }
                break;
            case "app":
                ReplaceMacApp(source, target);
                break;
        }
    }

    private static void ReplaceMacApp(string source, string target)
    {
        var extract = Path.Combine(Path.GetTempPath(), "vfw-post-manager-update", "mac-app");
        if (Directory.Exists(extract))
        {
            Directory.Delete(extract, recursive: true);
        }

        Directory.CreateDirectory(extract);
        if (source.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            ZipFile.ExtractToDirectory(source, extract);
        }
        else
        {
            throw new InvalidOperationException("The Mac update file must be a zip archive.");
        }

        var app = Directory.GetDirectories(extract, "*.app", SearchOption.AllDirectories).FirstOrDefault()
            ?? throw new InvalidOperationException("The Mac update did not contain an app.");
        if (Directory.Exists(target))
        {
            Directory.Delete(target, recursive: true);
        }

        Directory.Move(app, target);
        Process.Start(new ProcessStartInfo("open", target) { UseShellExecute = false });
    }

    private static void Run(string fileName, string arguments)
    {
        using var process = Process.Start(new ProcessStartInfo(fileName, arguments) { UseShellExecute = false });
        process?.WaitForExit();
    }

    private static string? ReadValue(string[] args, string name)
    {
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (args[i].Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return args[i + 1];
            }
        }

        return null;
    }

    private static int? ReadInt(string[] args, string name) =>
        int.TryParse(ReadValue(args, name), out var value) ? value : null;
}
