using Microsoft.EntityFrameworkCore;

namespace MembershipManager.Data;

public sealed class SponsorshipService
{
    private readonly string _databasePath;

    public SponsorshipService(string databasePath)
    {
        _databasePath = databasePath;
    }

    public SponsorshipRules GetRules()
    {
        using var db = new MembershipDbContext(_databasePath);
        var values = db.AppSettings.AsNoTracking()
            .Where(s => s.Key.StartsWith("Sponsorship."))
            .ToDictionary(s => s.Key, s => s.Value);
        return SponsorshipRules.FromStored(values);
    }

    public void SetRules(SponsorshipRules rules)
    {
        rules.Validate();
        using var db = new MembershipDbContext(_databasePath);
        foreach (var pair in rules.ToStored())
        {
            var setting = db.AppSettings.FirstOrDefault(s => s.Key == pair.Key);
            if (setting is null)
            {
                db.AppSettings.Add(new AppSetting { Key = pair.Key, Value = pair.Value });
            }
            else
            {
                setting.Value = pair.Value;
            }
        }

        db.SaveChanges();
    }

    public int CountUsed(int sponsorId, int year)
    {
        using var db = new MembershipDbContext(_databasePath);
        return CountUsed(db, sponsorId, year);
    }

    public static int CountUsed(MembershipDbContext db, int sponsorId, int year) =>
        db.SocialSponsorships.AsNoTracking()
            .Where(row => row.SponsorId == sponsorId && row.Year == year)
            .Select(row => row.SocialMemberId)
            .Distinct()
            .Count();

    public bool CanAcceptNew(Member sponsor, int? originalSponsorId, DateTime today)
    {
        using var db = new MembershipDbContext(_databasePath);
        return CanAcceptNew(db, sponsor, originalSponsorId, today, GetRules());
    }

    public static bool CanAcceptNew(
        MembershipDbContext db,
        Member sponsor,
        int? originalSponsorId,
        DateTime today,
        SponsorshipRules rules)
    {
        if (originalSponsorId == sponsor.Id)
        {
            return true;
        }

        if (!MembershipRules.CanSponsor(sponsor.Type, sponsor.Status, rules))
        {
            return false;
        }

        var used = CountUsed(db, sponsor.Id, today.Year);
        return rules.HasSlots(sponsor.Type, used);
    }

    public static void Record(MembershipDbContext db, int sponsorId, int socialMemberId, DateTime assignedAt)
    {
        var year = assignedAt.Year;
        if (db.SocialSponsorships.Any(row =>
                row.SponsorId == sponsorId &&
                row.SocialMemberId == socialMemberId &&
                row.Year == year))
        {
            return;
        }

        db.SocialSponsorships.Add(new SocialSponsorship
        {
            SponsorId = sponsorId,
            SocialMemberId = socialMemberId,
            AssignedAt = assignedAt,
            Year = year
        });
    }

    public string LabelSuffix(Member sponsor, DateTime today)
    {
        var rules = GetRules();
        var remaining = rules.Remaining(sponsor.Type, CountUsed(sponsor.Id, today.Year));
        if (remaining is null)
        {
            return string.Empty;
        }

        return remaining == 1 ? " — 1 left this year" : $" — {remaining} left this year";
    }
}
