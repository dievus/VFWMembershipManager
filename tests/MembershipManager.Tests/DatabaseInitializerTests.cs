using MembershipManager.Data;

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
}
