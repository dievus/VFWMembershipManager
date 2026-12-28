using MembershipManager.Data;
using Microsoft.EntityFrameworkCore;

namespace MembershipManager.Tests;

public class ApplicationFilesTests
{
    [Theory]
    [InlineData("application.pdf")]
    [InlineData("scan.JPG")]
    [InlineData("page.png")]
    [InlineData("form.tiff")]
    public void Validate_AcceptsPdfAndImageScans(string fileName)
    {
        var path = WriteTemp(fileName, "scan");
        try
        {
            ApplicationFiles.Validate(path);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Validate_RejectsUnsupportedFiles()
    {
        var path = WriteTemp("notes.exe", "nope");
        try
        {
            var error = Assert.Throws<InvalidOperationException>(() => ApplicationFiles.Validate(path));
            Assert.Contains("PDF", error.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Initialize_AddsDocumentTableToAnExistingDatabase()
    {
        var path = Path.Combine(Path.GetTempPath(), $"vfw-docs-{Guid.NewGuid():N}.db");
        try
        {
            DatabaseInitializer.Initialize(path);
            using (var db = new MembershipDbContext(path))
            {
                db.Database.ExecuteSqlRaw("DROP TABLE IF EXISTS MemberDocuments;");
                db.Members.Add(new Member
                {
                    LocalMemberNumber = "M-0001",
                    FirstName = "John",
                    LastName = "Smith",
                    Type = MembershipType.VfwPost,
                    Status = MemberStatus.Active,
                    JoinDate = new DateTime(2026, 1, 1),
                    PeriodStart = new DateTime(2026, 1, 1),
                    PeriodEnd = new DateTime(2026, 12, 31),
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                });
                db.SaveChanges();
            }

            DatabaseInitializer.Initialize(path);

            using (var db = new MembershipDbContext(path))
            {
                var member = db.Members.Single();
                db.MemberDocuments.Add(new MemberDocument
                {
                    MemberId = member.Id,
                    OriginalFileName = "application.pdf",
                    StoredFileName = "abc.pdf",
                    FileSize = 12,
                    UploadedAt = DateTime.Now
                });
                db.SaveChanges();
                Assert.Equal("application.pdf", db.MemberDocuments.Single().OriginalFileName);
            }
        }
        finally
        {
            DatabaseInitializer.ReleaseConnections();
            var applications = DatabasePaths.ApplicationsDirectory(path);
            if (Directory.Exists(applications))
            {
                Directory.Delete(applications, recursive: true);
            }

            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    private static string WriteTemp(string fileName, string contents)
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}-{fileName}");
        File.WriteAllText(path, contents);
        return path;
    }
}
