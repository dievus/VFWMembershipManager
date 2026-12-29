using MembershipManager.Data;

namespace MembershipManager.Tests;

internal static class TestDb
{
    public static string Create(string prefix = "vfw-test")
    {
        var directory = Path.Combine(Path.GetTempPath(), $"{prefix}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        return Path.Combine(directory, "membership.db");
    }

    public static void Cleanup(string path)
    {
        DatabaseInitializer.ReleaseConnections();
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory) && Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
            return;
        }

        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }
}
