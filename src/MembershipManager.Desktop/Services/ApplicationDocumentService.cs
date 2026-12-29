using System.Diagnostics;
using MembershipManager.Data;
using Microsoft.EntityFrameworkCore;

namespace MembershipManager.Services;

public sealed class ApplicationDocumentInfo
{
    public int Id { get; init; }
    public string OriginalFileName { get; init; } = string.Empty;
    public string StoredPath { get; init; } = string.Empty;
    public DateTime UploadedAt { get; init; }
}

public sealed class ApplicationDocumentService
{
    private readonly string _databasePath;

    public ApplicationDocumentService(string databasePath)
    {
        _databasePath = databasePath;
    }

    public IReadOnlyList<ApplicationDocumentInfo> List(int memberId)
    {
        using var db = new MembershipDbContext(_databasePath);
        return db.MemberDocuments.AsNoTracking()
            .Where(d => d.MemberId == memberId)
            .OrderBy(d => d.UploadedAt)
            .ThenBy(d => d.Id)
            .AsEnumerable()
            .Select(d => new ApplicationDocumentInfo
            {
                Id = d.Id,
                OriginalFileName = d.OriginalFileName,
                StoredPath = ApplicationFiles.StoredPath(_databasePath, memberId, d.StoredFileName),
                UploadedAt = d.UploadedAt
            })
            .ToList();
    }

    public void SaveChanges(int memberId, IEnumerable<string> newFilePaths, IEnumerable<int> removedIds, string? uploadedBy)
    {
        var additions = newFilePaths.ToList();
        foreach (var path in additions)
        {
            ApplicationFiles.Validate(path);
        }

        using var db = new MembershipDbContext(_databasePath);
        if (!db.Members.Any(m => m.Id == memberId))
        {
            throw new InvalidOperationException("That member was not found.");
        }

        var removed = db.MemberDocuments
            .Where(d => d.MemberId == memberId && removedIds.Contains(d.Id))
            .ToList();
        var removedPaths = removed
            .Select(d => ApplicationFiles.StoredPath(_databasePath, memberId, d.StoredFileName))
            .ToList();

        db.MemberDocuments.RemoveRange(removed);

        var directory = ApplicationFiles.MemberDirectory(_databasePath, memberId);
        Directory.CreateDirectory(directory);
        var copied = new List<string>();

        try
        {
            foreach (var path in additions)
            {
                var storedName = $"{Guid.NewGuid():N}{Path.GetExtension(path).ToLowerInvariant()}";
                var destination = Path.Combine(directory, storedName);
                File.Copy(path, destination, overwrite: false);
                copied.Add(destination);
                db.MemberDocuments.Add(new MemberDocument
                {
                    MemberId = memberId,
                    OriginalFileName = Path.GetFileName(path),
                    StoredFileName = storedName,
                    FileSize = new FileInfo(destination).Length,
                    UploadedAt = DateTime.Now,
                    UploadedBy = string.IsNullOrWhiteSpace(uploadedBy) ? null : uploadedBy.Trim()
                });
            }

            db.SaveChanges();
        }
        catch
        {
            foreach (var path in copied)
            {
                TryDelete(path);
            }

            throw;
        }

        foreach (var path in removedPaths)
        {
            TryDelete(path);
        }

        if (additions.Count > 0 || removed.Count > 0)
        {
            var parts = new List<string>();
            if (additions.Count > 0)
            {
                parts.Add($"attached {additions.Count} application file(s)");
            }

            if (removed.Count > 0)
            {
                parts.Add($"removed {removed.Count} application file(s)");
            }

            ActivityLogService.Record(
                _databasePath,
                "Updated applications",
                $"Member {memberId}: {string.Join("; ", parts)}.",
                memberId);
        }
    }

    public void DeleteMemberFiles(int memberId)
    {
        var directory = ApplicationFiles.MemberDirectory(_databasePath, memberId);
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    public static void Open(string path)
    {
        if (!File.Exists(path))
        {
            throw new InvalidOperationException("That application file is no longer on this computer.");
        }

        if (OperatingSystem.IsWindows())
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            return;
        }

        var opener = OperatingSystem.IsMacOS() ? "open" : "xdg-open";
        var start = new ProcessStartInfo(opener) { UseShellExecute = false };
        start.ArgumentList.Add(path);
        Process.Start(start);
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
    }
}
