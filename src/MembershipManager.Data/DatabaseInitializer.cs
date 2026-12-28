using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace MembershipManager.Data;

public static class DatabasePaths
{
    public static string DirectoryPath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "VfwMembershipManager");

    public static string DatabaseFile => Path.Combine(DirectoryPath, "membership.db");

    public static string ApplicationsDirectory(string databasePath) =>
        Path.Combine(Path.GetDirectoryName(databasePath) ?? DirectoryPath, "applications");
}

public static class DatabaseInitializer
{
    public const string PostNameKey = "PostName";
    public const string DefaultPostName = "Local VFW Post";

    public static void Initialize(string databasePath)
    {
        var directory = Path.GetDirectoryName(databasePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using var db = new MembershipDbContext(databasePath);
        db.Database.EnsureCreated();
        EnsureDocumentTable(db);
        Directory.CreateDirectory(DatabasePaths.ApplicationsDirectory(databasePath));
        Seed(db);
        LapseExpired(db, DateTime.Today);
    }

    public static void EnsureDocumentTable(MembershipDbContext db)
    {
        db.Database.ExecuteSqlRaw(
            """
            CREATE TABLE IF NOT EXISTS MemberDocuments (
                Id INTEGER NOT NULL CONSTRAINT PK_MemberDocuments PRIMARY KEY AUTOINCREMENT,
                MemberId INTEGER NOT NULL,
                OriginalFileName TEXT NOT NULL,
                StoredFileName TEXT NOT NULL,
                FileSize INTEGER NOT NULL,
                UploadedAt TEXT NOT NULL,
                UploadedBy TEXT NULL,
                CONSTRAINT FK_MemberDocuments_Members_MemberId FOREIGN KEY (MemberId) REFERENCES Members (Id) ON DELETE CASCADE
            );
            """);
        db.Database.ExecuteSqlRaw(
            "CREATE INDEX IF NOT EXISTS IX_MemberDocuments_MemberId ON MemberDocuments (MemberId);");
    }

    public static void Seed(MembershipDbContext db)
    {
        if (!db.DuesRates.Any())
        {
            foreach (MembershipType type in Enum.GetValues<MembershipType>())
            {
                db.DuesRates.Add(new DuesRate { Type = type, AnnualAmount = 0m });
            }
        }

        if (!db.AppSettings.Any(s => s.Key == PostNameKey))
        {
            db.AppSettings.Add(new AppSetting { Key = PostNameKey, Value = DefaultPostName });
        }

        foreach (var pair in ProrationRules.Default.ToStored())
        {
            if (!db.AppSettings.Any(s => s.Key == pair.Key))
            {
                db.AppSettings.Add(new AppSetting { Key = pair.Key, Value = pair.Value });
            }
        }

        db.SaveChanges();
    }

    public static int LapseExpired(MembershipDbContext db, DateTime today)
    {
        today = today.Date;
        var expired = db.Members
            .Where(m => m.Status == MemberStatus.Active)
            .AsEnumerable()
            .Where(m => MembershipRules.ShouldLapse(m.Status, m.PeriodEnd, today))
            .ToList();

        foreach (var member in expired)
        {
            member.Status = MemberStatus.Lapsed;
            member.UpdatedAt = DateTime.Now;
        }

        if (expired.Count > 0)
        {
            db.SaveChanges();
        }

        return expired.Count;
    }

    public static void ReleaseConnections()
    {
        SqliteConnection.ClearAllPools();
    }
}
