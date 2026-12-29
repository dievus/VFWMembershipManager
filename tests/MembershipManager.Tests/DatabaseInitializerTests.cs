using MembershipManager.Data;
using Microsoft.Data.Sqlite;

namespace MembershipManager.Tests;

public class DatabaseInitializerTests
{
    [Fact]
    public void Initialize_SeedsRatesAndLapsesExpiredActiveMembers()
    {
        var path = Path.Combine(Path.GetTempPath(), $"vfw-test-{Guid.NewGuid():N}.db");
        try
        {
            DatabaseInitializer.Initialize(path);
            using (var db = new MembershipDbContext(path))
            {
                Assert.Equal(4, db.DuesRates.Count());
                var stored = db.AppSettings.ToDictionary(s => s.Key, s => s.Value);
                var proration = ProrationRules.FromStored(stored);
                Assert.True(proration.Enabled);
                Assert.Equal(6, proration.CutoffMonth);
                Assert.Equal(30, proration.CutoffDay);
                Assert.Equal(ProrationChargeMode.Half, proration.ChargeMode);
                Assert.Contains(MembershipType.Associate, proration.Types);
                Assert.Contains(MembershipType.Social, proration.Types);
                Assert.DoesNotContain(MembershipType.VfwPost, proration.Types);
                db.Members.Add(new Member
                {
                    LocalMemberNumber = "M-0001",
                    FirstName = "Pat",
                    LastName = "Lee",
                    Type = MembershipType.Associate,
                    Status = MemberStatus.Active,
                    JoinDate = new DateTime(2025, 1, 15),
                    PeriodStart = new DateTime(2025, 1, 1),
                    PeriodEnd = new DateTime(2025, 12, 31),
                    IsLifeMember = false,
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                });
                db.SaveChanges();
            }

            using (var db = new MembershipDbContext(path))
            {
                var lapsed = DatabaseInitializer.LapseExpired(db, new DateTime(2026, 1, 1));
                Assert.Equal(1, lapsed);
                Assert.Equal(MemberStatus.Lapsed, db.Members.Single().Status);
                Assert.True(Directory.Exists(DatabasePaths.ApplicationsDirectory(path)));
                Assert.False(db.Members.Single().IsLifeMember);
                Assert.False(db.Members.Single().IsGrandfathered);
                Assert.False(db.Members.Single().DuesUnpaid);
                Assert.False(db.Members.Single().AddedInApp);
                Assert.Null(db.Members.Single().GrandfatheredGrantedOn);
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

    [Fact]
    public void RemoveExpiredGrandfathered_ClearsStatusAfterJune30WithoutRenewal()
    {
        var path = Path.Combine(Path.GetTempPath(), $"vfw-test-{Guid.NewGuid():N}.db");
        try
        {
            DatabaseInitializer.Initialize(path);
            using (var db = new MembershipDbContext(path))
            {
                db.Members.Add(new Member
                {
                    LocalMemberNumber = "S-1",
                    FirstName = "Pat",
                    LastName = "Lee",
                    Type = MembershipType.Social,
                    Status = MemberStatus.Active,
                    JoinDate = new DateTime(2026, 1, 1),
                    PeriodStart = new DateTime(2026, 1, 1),
                    PeriodEnd = new DateTime(2026, 12, 31),
                    IsGrandfathered = true,
                    GrandfatheredGrantedOn = new DateTime(2026, 12, 28),
                    CreatedAt = new DateTime(2026, 12, 28),
                    UpdatedAt = new DateTime(2026, 12, 28)
                });
                db.SaveChanges();
            }

            using (var db = new MembershipDbContext(path))
            {
                Assert.Equal(0, DatabaseInitializer.RemoveExpiredGrandfathered(db, new DateTime(2027, 6, 30)));
                Assert.True(db.Members.Single().IsGrandfathered);
                Assert.Equal(1, DatabaseInitializer.RemoveExpiredGrandfathered(db, new DateTime(2027, 7, 1)));
                Assert.False(db.Members.Single().IsGrandfathered);
                Assert.Null(db.Members.Single().GrandfatheredGrantedOn);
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

    [Fact]
    public void Initialize_DoesNotLapseLifeMembers()
    {
        var path = Path.Combine(Path.GetTempPath(), $"vfw-test-{Guid.NewGuid():N}.db");
        try
        {
            DatabaseInitializer.Initialize(path);
            using (var db = new MembershipDbContext(path))
            {
                db.Members.Add(new Member
                {
                    LocalMemberNumber = "P-1",
                    FirstName = "Life",
                    LastName = "Member",
                    Type = MembershipType.VfwPost,
                    Status = MemberStatus.Active,
                    JoinDate = new DateTime(2010, 1, 1),
                    PeriodStart = new DateTime(2010, 1, 1),
                    PeriodEnd = new DateTime(2011, 1, 1),
                    IsLifeMember = true,
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                });
                db.SaveChanges();
            }

            using (var db = new MembershipDbContext(path))
            {
                var lapsed = DatabaseInitializer.LapseExpired(db, new DateTime(2026, 12, 28));
                Assert.Equal(0, lapsed);
                Assert.Equal(MemberStatus.Active, db.Members.Single().Status);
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

    [Fact]
    public void Initialize_DoesNotOverwriteSavedProration()
    {
        var path = Path.Combine(Path.GetTempPath(), $"vfw-test-{Guid.NewGuid():N}.db");
        try
        {
            DatabaseInitializer.Initialize(path);
            using (var db = new MembershipDbContext(path))
            {
                db.AppSettings.Single(s => s.Key == ProrationRules.CutoffDayKey).Value = "15";
                db.AppSettings.Single(s => s.Key == ProrationRules.ChargeModeKey).Value = nameof(ProrationChargeMode.Percent);
                db.AppSettings.Single(s => s.Key == ProrationRules.PercentKey).Value = "25";
                db.SaveChanges();
            }

            DatabaseInitializer.Initialize(path);
            using (var db = new MembershipDbContext(path))
            {
                var proration = ProrationRules.FromStored(db.AppSettings.ToDictionary(s => s.Key, s => s.Value));
                Assert.Equal(15, proration.CutoffDay);
                Assert.Equal(ProrationChargeMode.Percent, proration.ChargeMode);
                Assert.Equal(25m, proration.Percent);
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

    [Fact]
    public void Initialize_AddsOfficerRoleToExistingAccounts()
    {
        var path = Path.Combine(Path.GetTempPath(), $"vfw-test-{Guid.NewGuid():N}.db");
        try
        {
            using (var connection = new SqliteConnection($"Data Source={path}"))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = """
                    CREATE TABLE Users (
                        Id INTEGER PRIMARY KEY,
                        Username TEXT NOT NULL,
                        PasswordHash TEXT NOT NULL,
                        DisplayName TEXT NOT NULL,
                        CreatedAt TEXT NOT NULL
                    );
                    INSERT INTO Users (Username, PasswordHash, DisplayName, CreatedAt)
                    VALUES ('adjutant', 'hash', 'Post Adjutant', '2026-01-01');
                    """;
                command.ExecuteNonQuery();
            }

            using var db = new MembershipDbContext(path);
            DatabaseInitializer.EnsureUserRoleColumn(db);
            var account = db.Users.Single();
            Assert.Equal(AccountRole.Officer, account.Role);
            Assert.True(account.IsOfficer);
        }
        finally
        {
            DatabaseInitializer.ReleaseConnections();
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public void Initialize_AddsActivityLogTableToExistingDatabase()
    {
        var path = Path.Combine(Path.GetTempPath(), $"vfw-test-{Guid.NewGuid():N}.db");
        try
        {
            using (var connection = new SqliteConnection($"Data Source={path}"))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText =
                    """
                    CREATE TABLE Users (
                        Id INTEGER NOT NULL CONSTRAINT PK_Users PRIMARY KEY AUTOINCREMENT,
                        Username TEXT NOT NULL,
                        PasswordHash TEXT NOT NULL,
                        DisplayName TEXT NOT NULL,
                        CreatedAt TEXT NOT NULL
                    );
                    """;
                command.ExecuteNonQuery();
            }

            using var db = new MembershipDbContext(path);
            DatabaseInitializer.EnsureActivityLogTable(db);
            db.ActivityLogs.Add(new ActivityLog
            {
                OccurredAt = new DateTime(2026, 12, 29, 14, 30, 0),
                Username = "adjutant",
                DisplayName = "Post Adjutant",
                Action = "Signed in",
                Details = "Post Adjutant signed in on the web UI."
            });
            db.SaveChanges();

            var row = db.ActivityLogs.Single();
            Assert.Equal("adjutant", row.Username);
            Assert.Equal("Signed in", row.Action);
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

    [Fact]
    public void Initialize_AddsNewMembershipRevenueColumns()
    {
        var path = Path.Combine(Path.GetTempPath(), $"vfw-test-{Guid.NewGuid():N}.db");
        try
        {
            DatabaseInitializer.Initialize(path);
            using var db = new MembershipDbContext(path);
            var member = new Member
            {
                LocalMemberNumber = "M-0001",
                FirstName = "Pat",
                LastName = "Lee",
                Type = MembershipType.Associate,
                Status = MemberStatus.Active,
                JoinDate = new DateTime(2026, 1, 15),
                PeriodStart = new DateTime(2026, 1, 1),
                PeriodEnd = new DateTime(2026, 12, 31),
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now
            };
            db.Members.Add(member);
            db.SaveChanges();
            db.Payments.Add(new Payment
            {
                MemberId = member.Id,
                PaymentDate = DateTime.Today,
                Amount = 25m,
                Method = PaymentMethod.Cash,
                PeriodStart = member.PeriodStart,
                PeriodEnd = member.PeriodEnd,
                CreatedAt = DateTime.Now
            });
            db.SaveChanges();

            Assert.False(db.Members.Single().AddedInApp);
            Assert.False(db.Payments.Single().IsNewMembership);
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
}
