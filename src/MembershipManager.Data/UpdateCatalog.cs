using System.Reflection;
using System.Text.Json;

namespace MembershipManager.Data;

public sealed class AppUpdate
{
    public string Tag { get; init; } = string.Empty;
    public Version Version { get; init; } = new(0, 0);
    public string Notes { get; init; } = string.Empty;
    public string AssetName { get; init; } = string.Empty;
    public string DownloadUrl { get; init; } = string.Empty;
    public bool IsNewer { get; init; }

    public string Prompt =>
        $"Version {Version} is available.{Environment.NewLine}{Environment.NewLine}{Notes}".Trim();
}

public static class UpdateCatalog
{
    public const string Repository = "dievus/VFWMembershipManager";
    public const string LatestUrl = "https://api.github.com/repos/" + Repository + "/releases/latest";
    public const string WindowsSetupAsset = "VFW-Post-Manager-Setup.exe";
    public const string WindowsPortableAsset = "PostManager.exe";

    public static Version CurrentVersion =>
        (Assembly.GetEntryAssembly() ?? typeof(UpdateCatalog).Assembly).GetName().Version ?? new Version(0, 0);

    public static bool IsNewer(Version latest, Version current) => latest > current;

    public static Version ParseVersion(string? tag)
    {
        var text = (tag ?? string.Empty).Trim();
        if (text.StartsWith('v') || text.StartsWith('V'))
        {
            text = text[1..];
        }

        var dash = text.IndexOf('-');
        if (dash > 0)
        {
            text = text[..dash];
        }

        return Version.TryParse(text, out var version) ? version : new Version(0, 0);
    }

    public static AppUpdate? Parse(string json, Version current, string platform)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var tag = root.TryGetProperty("tag_name", out var tagElement) ? tagElement.GetString() ?? string.Empty : string.Empty;
        var notes = root.TryGetProperty("body", out var body) ? body.GetString() ?? string.Empty : string.Empty;
        var version = ParseVersion(tag);
        string? name = null;
        string? url = null;
        if (root.TryGetProperty("assets", out var assets))
        {
            foreach (var asset in assets.EnumerateArray())
            {
                var assetName = asset.GetProperty("name").GetString() ?? string.Empty;
                if (!Matches(platform, assetName))
                {
                    continue;
                }

                name = assetName;
                url = asset.GetProperty("browser_download_url").GetString();
                if (Prefers(platform, assetName))
                {
                    break;
                }
            }
        }

        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        return new AppUpdate
        {
            Tag = tag,
            Version = version,
            Notes = notes.Trim(),
            AssetName = name,
            DownloadUrl = url,
            IsNewer = IsNewer(version, current)
        };
    }

    public static string PlatformKey()
    {
        if (OperatingSystem.IsWindows())
        {
            var path = Environment.ProcessPath ?? string.Empty;
            return path.Contains("Program Files", StringComparison.OrdinalIgnoreCase)
                ? "win-setup"
                : "win-portable";
        }

        if (OperatingSystem.IsMacOS())
        {
            return System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture == System.Runtime.InteropServices.Architecture.Arm64
                ? "osx-arm64"
                : "osx-x64";
        }

        return "linux-deb";
    }

    public static string ApplyMode(string platform) => platform switch
    {
        "win-setup" => "setup",
        "win-portable" => "portable",
        "linux-deb" => "deb",
        _ => "app"
    };

    private static bool Matches(string platform, string assetName) => platform switch
    {
        "win-setup" => assetName.Equals(WindowsSetupAsset, StringComparison.OrdinalIgnoreCase),
        "win-portable" => assetName.Equals(WindowsPortableAsset, StringComparison.OrdinalIgnoreCase),
        "linux-deb" => assetName.EndsWith("_amd64.deb", StringComparison.OrdinalIgnoreCase),
        "osx-arm64" => assetName.Contains("osx-arm64", StringComparison.OrdinalIgnoreCase) &&
                       (assetName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) || assetName.EndsWith(".dmg", StringComparison.OrdinalIgnoreCase)),
        "osx-x64" => assetName.Contains("osx-x64", StringComparison.OrdinalIgnoreCase) &&
                     (assetName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) || assetName.EndsWith(".dmg", StringComparison.OrdinalIgnoreCase)),
        _ => false
    };

    private static bool Prefers(string platform, string assetName) =>
        platform.StartsWith("osx-", StringComparison.OrdinalIgnoreCase) &&
        assetName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);
}
