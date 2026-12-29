using MembershipManager.Data;

namespace MembershipManager.Services;

public sealed class BackupService
{
    private readonly string _databasePath;

    public BackupService(string databasePath)
    {
        _databasePath = databasePath;
    }

    public void Backup(string destinationPath)
    {
        DatabaseInitializer.ReleaseConnections();
        Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
        File.Copy(_databasePath, destinationPath, overwrite: true);
        CopyDirectory(
            DatabasePaths.ApplicationsDirectory(_databasePath),
            ApplicationsBackupPath(destinationPath));
        ActivityLogService.Record(_databasePath, "Saved backup", "Saved a database backup.");
    }

    public void Restore(string sourcePath)
    {
        if (!File.Exists(sourcePath))
        {
            throw new InvalidOperationException("The selected backup file was not found.");
        }

        DatabaseInitializer.ReleaseConnections();
        var backupOfCurrent = _databasePath + ".before-restore";
        if (File.Exists(_databasePath))
        {
            File.Copy(_databasePath, backupOfCurrent, overwrite: true);
        }

        var applications = DatabasePaths.ApplicationsDirectory(_databasePath);
        var applicationsBeforeRestore = applications + ".before-restore";
        if (Directory.Exists(applications))
        {
            CopyDirectory(applications, applicationsBeforeRestore);
        }

        File.Copy(sourcePath, _databasePath, overwrite: true);

        var backupApplications = ApplicationsBackupPath(sourcePath);
        if (Directory.Exists(backupApplications))
        {
            if (Directory.Exists(applications))
            {
                Directory.Delete(applications, recursive: true);
            }

            CopyDirectory(backupApplications, applications);
        }

        DatabaseInitializer.Initialize(_databasePath);
        ActivityLogService.Record(_databasePath, "Restored backup", "Restored a database backup.");
    }

    public static string ApplicationsBackupPath(string databaseBackupPath) =>
        databaseBackupPath + ".applications";

    private static void CopyDirectory(string source, string destination)
    {
        if (Directory.Exists(destination))
        {
            Directory.Delete(destination, recursive: true);
        }

        Directory.CreateDirectory(destination);
        if (!Directory.Exists(source))
        {
            return;
        }

        foreach (var directory in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
        {
            Directory.CreateDirectory(Path.Combine(destination, Path.GetRelativePath(source, directory)));
        }

        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(destination, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, overwrite: true);
        }
    }
}
