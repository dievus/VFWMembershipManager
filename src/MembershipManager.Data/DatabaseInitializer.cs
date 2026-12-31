using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace MembershipManager.Data;

public static class DatabasePaths
{
    public static string DirectoryPath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "VfwPostManager");

    public static string LegacyDirectoryPath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "VfwMembershipManager");

    public static string DatabaseFile => Path.Combine(DirectoryPath, "membership.db");

    public static string ApplicationsDirectory(string databasePath) =>
        Path.Combine(Path.GetDirectoryName(databasePath) ?? DirectoryPath, "applications");

    public static void MigrateLegacyDataIfNeeded() =>
        MigrateLegacyDataIfNeeded(DirectoryPath, LegacyDirectoryPath);

    public static void MigrateLegacyDataIfNeeded(string newDirectory, string legacyDirectory)
    {
        var newDatabase = Path.Combine(newDirectory, "membership.db");
        if (File.Exists(newDatabase))
        {
            return;
        }

        var legacyDatabase = Path.Combine(legacyDirectory, "membership.db");
        if (!File.Exists(legacyDatabase))
        {
            return;
        }

        Directory.CreateDirectory(newDirectory);
        File.Copy(legacyDatabase, newDatabase, overwrite: false);
        CopyIfExists(Path.Combine(legacyDirectory, "web-https.pfx"), Path.Combine(newDirectory, "web-https.pfx"));
        CopyIfExists(Path.Combine(legacyDirectory, "web-https.cer"), Path.Combine(newDirectory, "web-https.cer"));

        var legacyApplications = Path.Combine(legacyDirectory, "applications");
        if (Directory.Exists(legacyApplications))
        {
            CopyDirectory(legacyApplications, Path.Combine(newDirectory, "applications"));
        }
    }

    private static void CopyIfExists(string source, string destination)
    {
        if (File.Exists(source) && !File.Exists(destination))
        {
            File.Copy(source, destination);
        }
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var directory in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
        {
            Directory.CreateDirectory(Path.Combine(destination, Path.GetRelativePath(source, directory)));
        }

        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(destination, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            if (!File.Exists(target))
            {
                File.Copy(file, target);
            }
        }
    }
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
        EnsureLifeMemberColumn(db);
        EnsureGrandfatheredColumn(db);
        EnsureGrandfatheredGrantedOnColumn(db);
        EnsureDuesUnpaidColumn(db);
        EnsureAddedInAppColumn(db);
        EnsureNewMembershipPaymentColumn(db);
        EnsureUserRoleColumn(db);
        EnsureActivityLogTable(db);
        EnsureInventoryTables(db);
        EnsureSocialSponsorshipTable(db);
        Directory.CreateDirectory(DatabasePaths.ApplicationsDirectory(databasePath));
        Seed(db);
        StandardizeContacts(db);
        LapseExpired(db, DateTime.Today);
        RemoveExpiredGrandfathered(db, DateTime.Today);
    }

    public static void StandardizeContacts(MembershipDbContext db)
    {
        var changed = false;
        foreach (var member in db.Members)
        {
            var phone = ContactRules.NormalizePhoneOrKeep(member.Phone);
            var email = ContactRules.NormalizeEmailOrKeep(member.Email);
            if (!string.Equals(member.Phone, phone, StringComparison.Ordinal))
            {
                member.Phone = phone;
                changed = true;
            }

            if (!string.Equals(member.Email, email, StringComparison.Ordinal))
            {
                member.Email = email;
                changed = true;
            }
        }

        foreach (var vendor in db.InventoryVendors)
        {
            var phone = ContactRules.NormalizePhoneOrKeep(vendor.Phone);
            var email = ContactRules.NormalizeEmailOrKeep(vendor.Email);
            if (!string.Equals(vendor.Phone, phone, StringComparison.Ordinal))
            {
                vendor.Phone = phone;
                changed = true;
            }

            if (!string.Equals(vendor.Email, email, StringComparison.Ordinal))
            {
                vendor.Email = email;
                changed = true;
            }
        }

        if (changed)
        {
            db.SaveChanges();
        }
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

    public static void EnsureLifeMemberColumn(MembershipDbContext db) =>
        EnsureMemberFlagColumn(db, "IsLifeMember");

    public static void EnsureGrandfatheredColumn(MembershipDbContext db) =>
        EnsureMemberFlagColumn(db, "IsGrandfathered");

    public static void EnsureGrandfatheredGrantedOnColumn(MembershipDbContext db)
    {
        if (HasMemberColumn(db, "GrandfatheredGrantedOn"))
        {
            return;
        }

        db.Database.ExecuteSqlRaw("ALTER TABLE Members ADD COLUMN GrandfatheredGrantedOn TEXT NULL;");
    }

    public static void EnsureDuesUnpaidColumn(MembershipDbContext db) =>
        EnsureMemberFlagColumn(db, "DuesUnpaid");

    public static void EnsureAddedInAppColumn(MembershipDbContext db) =>
        EnsureMemberFlagColumn(db, "AddedInApp");

    public static void EnsureNewMembershipPaymentColumn(MembershipDbContext db)
    {
        if (HasColumn(db, "Payments", "IsNewMembership"))
        {
            return;
        }

        db.Database.ExecuteSqlRaw("ALTER TABLE Payments ADD COLUMN IsNewMembership INTEGER NOT NULL DEFAULT 0;");
    }

    public static void EnsureActivityLogTable(MembershipDbContext db)
    {
        db.Database.ExecuteSqlRaw(
            """
            CREATE TABLE IF NOT EXISTS ActivityLogs (
                Id INTEGER NOT NULL CONSTRAINT PK_ActivityLogs PRIMARY KEY AUTOINCREMENT,
                OccurredAt TEXT NOT NULL,
                UserId INTEGER NULL,
                Username TEXT NOT NULL,
                DisplayName TEXT NOT NULL,
                Action TEXT NOT NULL,
                Details TEXT NOT NULL,
                MemberId INTEGER NULL
            );
            """);
        db.Database.ExecuteSqlRaw(
            "CREATE INDEX IF NOT EXISTS IX_ActivityLogs_OccurredAt ON ActivityLogs (OccurredAt);");
    }

    public static void EnsureInventoryTables(MembershipDbContext db)
    {
        db.Database.ExecuteSqlRaw(
            """
            CREATE TABLE IF NOT EXISTS InventoryVendors (
                Id INTEGER NOT NULL CONSTRAINT PK_InventoryVendors PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL,
                ContactName TEXT NULL,
                Phone TEXT NULL,
                Email TEXT NULL,
                TypicalOrderDay TEXT NULL,
                Notes TEXT NULL
            );
            """);
        db.Database.ExecuteSqlRaw(
            """
            CREATE TABLE IF NOT EXISTS InventoryItems (
                Id INTEGER NOT NULL CONSTRAINT PK_InventoryItems PRIMARY KEY AUTOINCREMENT,
                Sku TEXT NOT NULL,
                Name TEXT NOT NULL,
                Category TEXT NOT NULL,
                Unit TEXT NOT NULL,
                OnHand TEXT NOT NULL,
                ParLevel TEXT NOT NULL,
                ReorderPoint TEXT NOT NULL,
                UnitCost TEXT NOT NULL,
                VendorId INTEGER NULL,
                Active INTEGER NOT NULL,
                UpdatedAt TEXT NOT NULL,
                CONSTRAINT FK_InventoryItems_InventoryVendors_VendorId FOREIGN KEY (VendorId) REFERENCES InventoryVendors (Id) ON DELETE SET NULL
            );
            """);
        db.Database.ExecuteSqlRaw(
            "CREATE UNIQUE INDEX IF NOT EXISTS IX_InventoryItems_Sku ON InventoryItems (Sku);");
        db.Database.ExecuteSqlRaw(
            """
            CREATE TABLE IF NOT EXISTS InventoryMovements (
                Id INTEGER NOT NULL CONSTRAINT PK_InventoryMovements PRIMARY KEY AUTOINCREMENT,
                ItemId INTEGER NOT NULL,
                OccurredAt TEXT NOT NULL,
                Kind TEXT NOT NULL,
                Quantity TEXT NOT NULL,
                OnHandAfter TEXT NOT NULL,
                Notes TEXT NULL,
                RecordedBy TEXT NULL,
                CONSTRAINT FK_InventoryMovements_InventoryItems_ItemId FOREIGN KEY (ItemId) REFERENCES InventoryItems (Id) ON DELETE CASCADE
            );
            """);
        db.Database.ExecuteSqlRaw(
            """
            CREATE TABLE IF NOT EXISTS InventoryOrders (
                Id INTEGER NOT NULL CONSTRAINT PK_InventoryOrders PRIMARY KEY AUTOINCREMENT,
                VendorId INTEGER NOT NULL,
                CreatedAt TEXT NOT NULL,
                Status TEXT NOT NULL,
                Notes TEXT NULL,
                CONSTRAINT FK_InventoryOrders_InventoryVendors_VendorId FOREIGN KEY (VendorId) REFERENCES InventoryVendors (Id) ON DELETE RESTRICT
            );
            """);
        db.Database.ExecuteSqlRaw(
            """
            CREATE TABLE IF NOT EXISTS InventoryOrderLines (
                Id INTEGER NOT NULL CONSTRAINT PK_InventoryOrderLines PRIMARY KEY AUTOINCREMENT,
                OrderId INTEGER NOT NULL,
                ItemId INTEGER NOT NULL,
                SuggestedQty TEXT NOT NULL,
                OrderQty TEXT NOT NULL,
                CONSTRAINT FK_InventoryOrderLines_InventoryOrders_OrderId FOREIGN KEY (OrderId) REFERENCES InventoryOrders (Id) ON DELETE CASCADE,
                CONSTRAINT FK_InventoryOrderLines_InventoryItems_ItemId FOREIGN KEY (ItemId) REFERENCES InventoryItems (Id) ON DELETE RESTRICT
            );
            """);
    }

    public static void EnsureSocialSponsorshipTable(MembershipDbContext db)
    {
        db.Database.ExecuteSqlRaw(
            """
            CREATE TABLE IF NOT EXISTS SocialSponsorships (
                Id INTEGER NOT NULL CONSTRAINT PK_SocialSponsorships PRIMARY KEY AUTOINCREMENT,
                SponsorId INTEGER NOT NULL,
                SocialMemberId INTEGER NOT NULL,
                AssignedAt TEXT NOT NULL,
                Year INTEGER NOT NULL,
                CONSTRAINT FK_SocialSponsorships_Members_SponsorId FOREIGN KEY (SponsorId) REFERENCES Members (Id) ON DELETE RESTRICT,
                CONSTRAINT FK_SocialSponsorships_Members_SocialMemberId FOREIGN KEY (SocialMemberId) REFERENCES Members (Id) ON DELETE CASCADE
            );
            """);
        db.Database.ExecuteSqlRaw(
            "CREATE INDEX IF NOT EXISTS IX_SocialSponsorships_SponsorId_Year ON SocialSponsorships (SponsorId, Year);");
        db.Database.ExecuteSqlRaw(
            "CREATE UNIQUE INDEX IF NOT EXISTS IX_SocialSponsorships_SponsorId_SocialMemberId_Year ON SocialSponsorships (SponsorId, SocialMemberId, Year);");
    }

    public static void EnsureUserRoleColumn(MembershipDbContext db)
    {
        if (HasColumn(db, "Users", "Role"))
        {
            db.Database.ExecuteSqlRaw("UPDATE Users SET Role = 'Officer' WHERE Role IS NULL OR TRIM(Role) = '';");
            return;
        }

        db.Database.ExecuteSqlRaw("ALTER TABLE Users ADD COLUMN Role TEXT NOT NULL DEFAULT 'Officer';");
    }

    private static bool HasMemberColumn(MembershipDbContext db, string columnName) =>
        HasColumn(db, "Members", columnName);

    private static bool HasColumn(MembershipDbContext db, string tableName, string columnName)
    {
        var connection = db.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            connection.Open();
        }

        using var command = connection.CreateCommand();
        command.CommandText = tableName switch
        {
            "Payments" => "PRAGMA table_info(Payments);",
            "Users" => "PRAGMA table_info(Users);",
            _ => "PRAGMA table_info(Members);"
        };
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            if (string.Equals(reader["name"]?.ToString(), columnName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static void EnsureMemberFlagColumn(MembershipDbContext db, string columnName)
    {
        var hasColumn = HasMemberColumn(db, columnName);

        if (!hasColumn)
        {
            if (columnName == "IsLifeMember")
            {
                db.Database.ExecuteSqlRaw("ALTER TABLE Members ADD COLUMN IsLifeMember INTEGER NOT NULL DEFAULT 0;");
            }
            else if (columnName == "IsGrandfathered")
            {
                db.Database.ExecuteSqlRaw("ALTER TABLE Members ADD COLUMN IsGrandfathered INTEGER NOT NULL DEFAULT 0;");
            }
            else if (columnName == "DuesUnpaid")
            {
                db.Database.ExecuteSqlRaw("ALTER TABLE Members ADD COLUMN DuesUnpaid INTEGER NOT NULL DEFAULT 0;");
            }
            else if (columnName == "AddedInApp")
            {
                db.Database.ExecuteSqlRaw("ALTER TABLE Members ADD COLUMN AddedInApp INTEGER NOT NULL DEFAULT 0;");
            }
        }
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
            .Where(m => MembershipRules.ShouldLapse(m.Status, m.PeriodEnd, today, m.IsLifeMember))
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

    public static int RemoveExpiredGrandfathered(MembershipDbContext db, DateTime today)
    {
        today = today.Date;
        var expired = db.Members
            .Include(m => m.Payments)
            .Where(m => m.IsGrandfathered && m.Type == MembershipType.Social)
            .AsEnumerable()
            .Where(m => MembershipRules.ShouldRemoveGrandfathered(m, today))
            .ToList();

        foreach (var member in expired)
        {
            member.IsGrandfathered = false;
            member.GrandfatheredGrantedOn = null;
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
