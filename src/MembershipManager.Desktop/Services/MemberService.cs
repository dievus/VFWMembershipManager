using MembershipManager.Data;
using Microsoft.EntityFrameworkCore;

namespace MembershipManager.Services;

public sealed class MemberListItem
{
    public int Id { get; init; }
    public string LocalMemberNumber { get; init; } = string.Empty;
    public string FirstName { get; init; } = string.Empty;
    public string LastName { get; init; } = string.Empty;
    public string FullName { get; init; } = string.Empty;
    public string TypeName { get; init; } = string.Empty;
    public string MembershipTypeName { get; init; } = string.Empty;
    public string StatusName { get; init; } = string.Empty;
    public string PaidLabel { get; init; } = string.Empty;
    public string PeriodLabel { get; init; } = string.Empty;
    public string PeriodEndLabel { get; init; } = string.Empty;
    public DateTime PeriodStart { get; init; }
    public DateTime PeriodEnd { get; init; }
    public string Phone { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string SponsorName { get; init; } = string.Empty;
    public bool NeedsSponsorReview { get; init; }
    public bool IsPaid { get; init; }
    public string ApplicationLabel { get; init; } = string.Empty;
    public MembershipType Type { get; init; }
    public MemberStatus Status { get; init; }
}

public sealed class SponsorOption
{
    public int Id { get; init; }
    public string Label { get; init; } = string.Empty;
    public override string ToString() => Label;
}

public sealed class MemberService
{
    private readonly string _databasePath;

    public MemberService(string databasePath)
    {
        _databasePath = databasePath;
    }

    public IReadOnlyList<MemberListItem> Search(
        string? query,
        MembershipType? type,
        MemberStatus? status,
        bool? paid)
    {
        using var db = new MembershipDbContext(_databasePath);
        RefreshLapses(db);
        var today = DateTime.Today;
        var rules = LoadRules(db);
        var members = db.Members
            .AsNoTracking()
            .Include(m => m.Sponsor)
            .Include(m => m.Payments)
            .Include(m => m.Documents)
            .OrderBy(m => m.LastName)
            .ThenBy(m => m.FirstName)
            .ToList();

        IEnumerable<Member> filtered = members;
        if (!string.IsNullOrWhiteSpace(query))
        {
            var q = query.Trim();
            filtered = filtered.Where(m =>
                m.FullName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                m.LocalMemberNumber.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                ContactRules.PhoneMatches(m.Phone, q) ||
                (m.Email?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (m.NationalMemberNumber?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        if (type.HasValue)
        {
            filtered = filtered.Where(m => m.Type == type.Value);
        }

        if (status.HasValue)
        {
            filtered = filtered.Where(m => m.Status == status.Value);
        }

        var rows = filtered.Select(m => ToListItem(m, today, rules)).ToList();
        if (paid.HasValue)
        {
            rows = rows.Where(r => r.IsPaid == paid.Value).ToList();
        }

        return rows;
    }

    public Member? Get(int id)
    {
        using var db = new MembershipDbContext(_databasePath);
        return db.Members
            .AsNoTracking()
            .Include(m => m.Sponsor)
            .Include(m => m.Payments)
            .FirstOrDefault(m => m.Id == id);
    }

    public IReadOnlyList<SponsorOption> GetEligibleSponsors(int? excludeMemberId, int? includeSponsorId)
    {
        using var db = new MembershipDbContext(_databasePath);
        var today = DateTime.Today;
        var rules = SponsorshipRules.FromStored(
            db.AppSettings.AsNoTracking()
                .Where(s => s.Key.StartsWith("Sponsorship."))
                .ToDictionary(s => s.Key, s => s.Value));
        var used = db.SocialSponsorships.AsNoTracking()
            .Where(row => row.Year == today.Year)
            .AsEnumerable()
            .GroupBy(row => row.SponsorId)
            .ToDictionary(group => group.Key, group => group.Select(row => row.SocialMemberId).Distinct().Count());
        var members = db.Members.AsNoTracking().OrderBy(m => m.LastName).ThenBy(m => m.FirstName).ToList();
        return members
            .Where(m =>
                (excludeMemberId is null || m.Id != excludeMemberId) &&
                (CanOfferSponsor(m, rules, used) || m.Id == includeSponsorId))
            .Select(m => new SponsorOption
            {
                Id = m.Id,
                Label = SponsorLabel(m, rules, used)
            })
            .ToList();
    }

    public Member Save(Member input, bool recordOpeningPayment, decimal openingAmount, PaymentMethod openingMethod, string? recordedBy)
    {
        Validate(input);

        using var db = new MembershipDbContext(_databasePath);
        var now = DateTime.Now;
        Member entity;
        if (input.Id == 0)
        {
            entity = new Member
            {
                LocalMemberNumber = NextMemberNumber(db),
                AddedInApp = true,
                CreatedAt = now
            };
            db.Members.Add(entity);
        }
        else
        {
            entity = db.Members.Include(m => m.Payments).FirstOrDefault(m => m.Id == input.Id)
                ?? throw new InvalidOperationException("That member was not found.");
        }

        if (input.Type != MembershipType.Social)
        {
            input.SponsorId = null;
        }

        var originalSponsorId = input.Id == 0 ? null : entity.SponsorId;
        if (input.Type == MembershipType.Social)
        {
            ValidateSponsor(db, entity.Id, input.SponsorId, originalSponsorId, input.IsGrandfathered);
        }

        entity.FirstName = input.FirstName.Trim();
        entity.LastName = input.LastName.Trim();
        entity.Type = input.Type;
        entity.Status = input.Status;
        entity.JoinDate = input.JoinDate.Date;
        entity.PeriodStart = input.PeriodStart.Date;
        entity.PeriodEnd = input.PeriodEnd.Date;
        entity.NationalMemberNumber = NullIfBlank(input.NationalMemberNumber);
        entity.StreetAddress = NullIfBlank(input.StreetAddress);
        entity.City = NullIfBlank(input.City);
        entity.State = NullIfBlank(input.State);
        entity.PostalCode = NullIfBlank(input.PostalCode);
        entity.Phone = NullIfBlank(input.Phone);
        entity.Email = NullIfBlank(input.Email);
        entity.DateOfBirth = input.DateOfBirth?.Date;
        entity.BranchOfService = NullIfBlank(input.BranchOfService);
        entity.SponsorId = input.SponsorId;
        entity.IsLifeMember = MembershipRules.AllowsLifeMembership(input.Type) && input.IsLifeMember;
        entity.IsGrandfathered = MembershipRules.AllowsGrandfathered(input.Type) && input.IsGrandfathered;
        if (entity.IsGrandfathered)
        {
            entity.GrandfatheredGrantedOn ??= DateTime.Today;
        }
        else
        {
            entity.GrandfatheredGrantedOn = null;
        }
        if (input.Id == 0)
        {
            entity.DuesUnpaid = !recordOpeningPayment && !entity.IsLifeMember;
        }
        entity.Notes = NullIfBlank(input.Notes);
        entity.UpdatedAt = now;

        if (entity.IsLifeMember)
        {
            entity.PeriodEnd = MembershipRules.LifePeriodEnd;
            if (entity.Status == MemberStatus.Lapsed)
            {
                entity.Status = MemberStatus.Active;
            }
        }

        if (entity.PeriodEnd < entity.PeriodStart)
        {
            throw new InvalidOperationException("Period end must be on or after period start.");
        }

        if (entity.Status == MemberStatus.Active && MembershipRules.ShouldLapse(entity.Status, entity.PeriodEnd, DateTime.Today, entity.IsLifeMember) && !recordOpeningPayment)
        {
            entity.Status = MemberStatus.Lapsed;
        }

        db.SaveChanges();

        if (entity.Type == MembershipType.Social &&
            entity.SponsorId is int sponsorId &&
            originalSponsorId != sponsorId)
        {
            SponsorshipService.Record(db, sponsorId, entity.Id, DateTime.Now);
            db.SaveChanges();
        }

        if (recordOpeningPayment)
        {
            if (openingAmount < 0)
            {
                throw new InvalidOperationException("Payment amount cannot be negative.");
            }

            db.Payments.Add(new Payment
            {
                MemberId = entity.Id,
                PaymentDate = DateTime.Today,
                Amount = decimal.Round(openingAmount, 2),
                Method = openingMethod,
                PeriodStart = entity.PeriodStart,
                PeriodEnd = entity.PeriodEnd,
                Notes = "Opening payment recorded with member entry",
                RecordedBy = recordedBy,
                IsNewMembership = MembershipRules.CountsAsNewMembershipRevenue(
                    entity.AddedInApp,
                    db.Payments.Count(p => p.MemberId == entity.Id)),
                CreatedAt = DateTime.Now
            });

            if (entity.Status is MemberStatus.Active or MemberStatus.Lapsed)
            {
                entity.Status = entity.PeriodEnd >= DateTime.Today ? MemberStatus.Active : MemberStatus.Lapsed;
            }

            entity.DuesUnpaid = false;
            db.SaveChanges();
        }

        var label = $"{entity.LocalMemberNumber} {entity.FirstName} {entity.LastName}";
        if (input.Id == 0)
        {
            var opening = recordOpeningPayment ? $" Opening payment {openingAmount:C}." : string.Empty;
            ActivityLogService.Record(_databasePath, "Added member", $"Added {label}.{opening}", entity.Id);
        }
        else
        {
            ActivityLogService.Record(_databasePath, "Updated member", $"Updated {label}.", entity.Id);
        }

        return entity;
    }

    public void Delete(int id)
    {
        using var db = new MembershipDbContext(_databasePath);
        var member = db.Members.FirstOrDefault(m => m.Id == id)
            ?? throw new InvalidOperationException("That member was not found.");
        var label = $"{member.LocalMemberNumber} {member.FirstName} {member.LastName}";
        var dependents = db.Members.Where(m => m.SponsorId == id).ToList();
        foreach (var dependent in dependents)
        {
            dependent.SponsorId = null;
            dependent.UpdatedAt = DateTime.Now;
        }

        db.Members.Remove(member);
        db.SaveChanges();
        new ApplicationDocumentService(_databasePath).DeleteMemberFiles(id);
        ActivityLogService.Record(_databasePath, "Deleted member", $"Deleted {label}.", id);
    }

    public void SetStatus(int id, MemberStatus status)
    {
        using var db = new MembershipDbContext(_databasePath);
        var member = db.Members.FirstOrDefault(m => m.Id == id)
            ?? throw new InvalidOperationException("That member was not found.");
        member.Status = status;
        member.UpdatedAt = DateTime.Now;
        db.SaveChanges();
        ActivityLogService.Record(
            _databasePath,
            "Updated member",
            $"Set {member.LocalMemberNumber} {member.FirstName} {member.LastName} to {MembershipLabels.StatusName(status)}.",
            member.Id);
    }

    public IReadOnlyList<Payment> GetPayments(int memberId)
    {
        using var db = new MembershipDbContext(_databasePath);
        return db.Payments.AsNoTracking()
            .Where(p => p.MemberId == memberId)
            .OrderByDescending(p => p.PaymentDate)
            .ThenByDescending(p => p.Id)
            .ToList();
    }

    private void Validate(Member input)
    {
        if (string.IsNullOrWhiteSpace(input.FirstName) || string.IsNullOrWhiteSpace(input.LastName))
        {
            throw new InvalidOperationException("First and last name are required.");
        }

        if (input.JoinDate == default)
        {
            throw new InvalidOperationException("Join date is required.");
        }

        if (!ContactRules.TryNormalizePhone(input.Phone, out var phone, out var phoneError))
        {
            throw new InvalidOperationException(phoneError);
        }

        if (!ContactRules.TryNormalizeEmail(input.Email, out var email, out var emailError))
        {
            throw new InvalidOperationException(emailError);
        }

        input.Phone = phone ?? string.Empty;
        input.Email = email ?? string.Empty;

        if (input.IsLifeMember && !MembershipRules.AllowsLifeMembership(input.Type))
        {
            throw new InvalidOperationException("Life membership is only available for VFW Post and VFW Auxiliary members.");
        }

        if (input.IsGrandfathered && !MembershipRules.AllowsGrandfathered(input.Type))
        {
            throw new InvalidOperationException("Grandfathered status is only available for Social members.");
        }

        if (MembershipRules.RequiresSponsor(input.Type, input.IsGrandfathered) && input.SponsorId is null)
        {
            throw new InvalidOperationException("Social members must have a sponsor.");
        }
    }

    private static void ValidateSponsor(MembershipDbContext db, int memberId, int? sponsorId, int? originalSponsorId, bool isGrandfathered)
    {
        if (sponsorId is null)
        {
            if (isGrandfathered)
            {
                return;
            }

            throw new InvalidOperationException("Social members must have a sponsor.");
        }

        if (memberId != 0 && sponsorId == memberId)
        {
            throw new InvalidOperationException("A member cannot sponsor themselves.");
        }

        var sponsor = db.Members.FirstOrDefault(m => m.Id == sponsorId)
            ?? throw new InvalidOperationException("The selected sponsor was not found.");

        var keepingExisting = originalSponsorId == sponsorId;
        if (keepingExisting)
        {
            return;
        }

        var rules = SponsorshipRules.FromStored(
            db.AppSettings.AsNoTracking()
                .Where(s => s.Key.StartsWith("Sponsorship."))
                .ToDictionary(s => s.Key, s => s.Value));
        if (!MembershipRules.CanSponsor(sponsor.Type, sponsor.Status, rules))
        {
            throw new InvalidOperationException("The sponsor must be an active member whose membership type is allowed to sponsor Social members.");
        }

        if (!SponsorshipService.CanAcceptNew(db, sponsor, originalSponsorId, DateTime.Today, rules))
        {
            throw new InvalidOperationException($"{sponsor.FullName} has already sponsored the yearly limit of new Social members.");
        }
    }

    private static bool CanOfferSponsor(Member member, SponsorshipRules rules, IReadOnlyDictionary<int, int> used) =>
        MembershipRules.CanSponsor(member.Type, member.Status, rules) &&
        rules.HasSlots(member.Type, used.GetValueOrDefault(member.Id));

    private static string SponsorLabel(Member member, SponsorshipRules rules, IReadOnlyDictionary<int, int> used)
    {
        var label = $"{member.LocalMemberNumber} — {member.FullName} ({MembershipLabels.TypeName(member.Type)}, {MembershipLabels.StatusName(member.Status)})";
        var remaining = rules.Remaining(member.Type, used.GetValueOrDefault(member.Id));
        if (remaining is null)
        {
            return label;
        }

        return remaining == 1 ? $"{label} — 1 left this year" : $"{label} — {remaining} left this year";
    }

    private static string NextMemberNumber(MembershipDbContext db)
    {
        var numbers = db.Members.AsNoTracking().Select(m => m.LocalMemberNumber).ToList();
        var max = 0;
        foreach (var number in numbers)
        {
            var digits = new string(number.Where(char.IsDigit).ToArray());
            if (int.TryParse(digits, out var value) && value > max)
            {
                max = value;
            }
        }

        return $"M-{max + 1:0000}";
    }

    private static SponsorshipRules LoadRules(MembershipDbContext db) =>
        SponsorshipRules.FromStored(
            db.AppSettings.AsNoTracking()
                .Where(s => s.Key.StartsWith("Sponsorship."))
                .ToDictionary(s => s.Key, s => s.Value));

    private static MemberListItem ToListItem(Member member, DateTime today, SponsorshipRules rules)
    {
        var paid = MembershipRules.IsPaidThrough(member, today);
        var needsReview = MembershipRules.NeedsSponsorReview(
            member.Type,
            member.Status,
            member.Sponsor?.Type,
            member.Sponsor?.Status,
            member.IsGrandfathered,
            rules);

        return new MemberListItem
        {
            Id = member.Id,
            LocalMemberNumber = member.LocalMemberNumber,
            FirstName = member.FirstName,
            LastName = member.LastName,
            FullName = member.FullName,
            TypeName = member.IsLifeMember
                ? $"{MembershipLabels.TypeName(member.Type)} · Life"
                : MembershipLabels.TypeName(member.Type),
            MembershipTypeName = MembershipLabels.TypeName(member.Type),
            StatusName = MembershipLabels.StatusName(member.Status),
            PaidLabel = member.IsLifeMember ? "Life" : paid ? "Paid" : "Unpaid",
            PeriodLabel = member.IsLifeMember
                ? "Life"
                : $"{member.PeriodStart:MMM d, yyyy} – {member.PeriodEnd:MMM d, yyyy}",
            PeriodEndLabel = member.IsLifeMember ? "Life" : member.PeriodEnd.ToString("MMM d, yyyy"),
            PeriodStart = member.PeriodStart,
            PeriodEnd = member.IsLifeMember ? MembershipRules.LifePeriodEnd : member.PeriodEnd,
            Phone = member.Phone ?? string.Empty,
            Email = member.Email ?? string.Empty,
            SponsorName = member.Sponsor?.FullName ?? (member.IsGrandfathered ? "Grandfathered" : string.Empty),
            NeedsSponsorReview = needsReview,
            IsPaid = paid,
            Type = member.Type,
            Status = member.Status,
            ApplicationLabel = member.Documents.Count switch
            {
                0 => "None",
                1 => "On file",
                var count => $"{count} files"
            }
        };
    }

    private static void RefreshLapses(MembershipDbContext db)
    {
        DatabaseInitializer.LapseExpired(db, DateTime.Today);
        DatabaseInitializer.RemoveExpiredGrandfathered(db, DateTime.Today);
    }

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
