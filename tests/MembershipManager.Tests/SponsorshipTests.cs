using MembershipManager.Data;

namespace MembershipManager.Tests;

public class SponsorshipTests
{
    [Fact]
    public void Defaults_AllowEveryMembershipTypeWithNoYearlyCap()
    {
        var rules = SponsorshipRules.Defaults;
        Assert.True(rules.Allows(MembershipType.VfwPost));
        Assert.True(rules.Allows(MembershipType.VfwAuxiliary));
        Assert.True(rules.Allows(MembershipType.Associate));
        Assert.True(rules.Allows(MembershipType.Social));
        Assert.Null(rules.LimitFor(MembershipType.Social));
        Assert.True(rules.HasSlots(MembershipType.Social, 50));
    }

    [Fact]
    public void ZeroLimit_BlocksThatMembershipType()
    {
        var rules = new SponsorshipRules(new Dictionary<MembershipType, int?>
        {
            [MembershipType.Social] = 0,
            [MembershipType.VfwPost] = 2
        });

        Assert.False(rules.Allows(MembershipType.Social));
        Assert.False(rules.HasSlots(MembershipType.Social, 0));
        Assert.True(rules.HasSlots(MembershipType.VfwPost, 1));
        Assert.False(rules.HasSlots(MembershipType.VfwPost, 2));
        Assert.Equal(1, rules.Remaining(MembershipType.VfwPost, 1));
    }

    [Fact]
    public void YearlyCount_StartsOverOnJanuaryFirst()
    {
        var path = TestDb.Create("vfw-sponsor");
        try
        {
            DatabaseInitializer.Initialize(path);
            using var db = new MembershipDbContext(path);
            var sponsor = AddMember(db, "P-1", "Pat", "Sponsor", MembershipType.VfwPost);
            var first = AddMember(db, "S-1", "New", "Social", MembershipType.Social);
            var second = AddMember(db, "S-2", "Next", "Year", MembershipType.Social);
            db.SaveChanges();

            SponsorshipService.Record(db, sponsor.Id, first.Id, new DateTime(2026, 12, 31));
            db.SaveChanges();

            Assert.Equal(1, SponsorshipService.CountUsed(db, sponsor.Id, 2026));
            Assert.Equal(0, SponsorshipService.CountUsed(db, sponsor.Id, 2027));

            var rules = new SponsorshipRules(new Dictionary<MembershipType, int?>
            {
                [MembershipType.VfwPost] = 1
            });
            Assert.False(SponsorshipService.CanAcceptNew(db, sponsor, null, new DateTime(2026, 12, 31), rules));
            Assert.True(SponsorshipService.CanAcceptNew(db, sponsor, null, new DateTime(2027, 1, 1), rules));

            SponsorshipService.Record(db, sponsor.Id, second.Id, new DateTime(2027, 1, 1));
            db.SaveChanges();
            Assert.Equal(1, SponsorshipService.CountUsed(db, sponsor.Id, 2027));
        }
        finally
        {
            TestDb.Cleanup(path);
        }
    }

    [Fact]
    public void KeepingTheSameSponsor_DoesNotUseAnotherSlot()
    {
        var path = TestDb.Create("vfw-sponsor-keep");
        try
        {
            DatabaseInitializer.Initialize(path);
            using var db = new MembershipDbContext(path);
            var sponsor = AddMember(db, "P-1", "Pat", "Sponsor", MembershipType.VfwPost);
            var social = AddMember(db, "S-1", "New", "Social", MembershipType.Social);
            db.SaveChanges();

            SponsorshipService.Record(db, sponsor.Id, social.Id, new DateTime(2026, 6, 1));
            db.SaveChanges();
            SponsorshipService.Record(db, sponsor.Id, social.Id, new DateTime(2026, 11, 1));
            db.SaveChanges();

            Assert.Equal(1, SponsorshipService.CountUsed(db, sponsor.Id, 2026));

            var rules = new SponsorshipRules(new Dictionary<MembershipType, int?>
            {
                [MembershipType.VfwPost] = 1
            });
            Assert.True(SponsorshipService.CanAcceptNew(db, sponsor, sponsor.Id, new DateTime(2026, 12, 1), rules));
        }
        finally
        {
            TestDb.Cleanup(path);
        }
    }

    [Fact]
    public void Settings_RoundTripYearlyLimits()
    {
        var path = TestDb.Create("vfw-sponsor-settings");
        try
        {
            DatabaseInitializer.Initialize(path);
            var service = new SponsorshipService(path);
            service.SetRules(new SponsorshipRules(new Dictionary<MembershipType, int?>
            {
                [MembershipType.VfwPost] = 3,
                [MembershipType.VfwAuxiliary] = 2,
                [MembershipType.Associate] = 1,
                [MembershipType.Social] = 0
            }));

            var stored = service.GetRules();
            Assert.Equal(3, stored.LimitFor(MembershipType.VfwPost));
            Assert.Equal(2, stored.LimitFor(MembershipType.VfwAuxiliary));
            Assert.Equal(1, stored.LimitFor(MembershipType.Associate));
            Assert.Equal(0, stored.LimitFor(MembershipType.Social));
            Assert.False(stored.Allows(MembershipType.Social));
        }
        finally
        {
            TestDb.Cleanup(path);
        }
    }

    private static Member AddMember(MembershipDbContext db, string number, string first, string last, MembershipType type)
    {
        var member = new Member
        {
            LocalMemberNumber = number,
            FirstName = first,
            LastName = last,
            Type = type,
            Status = MemberStatus.Active,
            JoinDate = new DateTime(2026, 1, 1),
            PeriodStart = new DateTime(2026, 1, 1),
            PeriodEnd = new DateTime(2026, 12, 31),
            CreatedAt = DateTime.Now,
            UpdatedAt = DateTime.Now
        };
        db.Members.Add(member);
        return member;
    }
}
