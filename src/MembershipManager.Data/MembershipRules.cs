namespace MembershipManager.Data;

public static class MembershipRules
{
    public static bool RequiresSponsor(MembershipType type) => type == MembershipType.Social;

    public static bool RequiresSponsor(MembershipType type, bool isGrandfathered) =>
        type == MembershipType.Social && !isGrandfathered;

    public static bool AllowsGrandfathered(MembershipType type) => type == MembershipType.Social;

    public static bool RequiresNationalNumber(MembershipType type) =>
        type is MembershipType.VfwPost or MembershipType.VfwAuxiliary;

    public static bool AllowsLifeMembership(MembershipType type) =>
        type is MembershipType.VfwPost or MembershipType.VfwAuxiliary;

    public static readonly DateTime LifePeriodEnd = new(9999, 12, 31);

    public static bool IsVeteranType(MembershipType type) =>
        type is MembershipType.VfwPost or MembershipType.Associate;

    public static bool CanSponsor(MembershipType type, MemberStatus status, SponsorshipRules? rules = null) =>
        status == MemberStatus.Active && (rules ?? SponsorshipRules.Defaults).Allows(type);

    public static bool NeedsSponsorReview(
        MembershipType memberType,
        MemberStatus memberStatus,
        MembershipType? sponsorType,
        MemberStatus? sponsorStatus,
        bool isGrandfathered = false,
        SponsorshipRules? rules = null)
    {
        if (memberType != MembershipType.Social || memberStatus != MemberStatus.Active || isGrandfathered)
        {
            return false;
        }

        if (sponsorType is null || sponsorStatus is null)
        {
            return true;
        }

        return !CanSponsor(sponsorType.Value, sponsorStatus.Value, rules);
    }

    public static bool ShouldLapse(MemberStatus status, DateTime periodEnd, DateTime today, bool isLifeMember = false) =>
        !isLifeMember && status == MemberStatus.Active && periodEnd.Date < today.Date;

    public static DateTime GrandfatheredDeadline(int year) => new(year, 6, 30);

    public static bool HasUpdatedForYear(Member member, int year)
    {
        var yearStart = new DateTime(year, 1, 1);
        var yearEnd = new DateTime(year, 12, 31);
        if (member.PeriodStart.Year == year)
        {
            return true;
        }

        if (member.PeriodStart.Date <= yearEnd && member.PeriodEnd.Date >= yearEnd)
        {
            return true;
        }

        return member.Payments.Any(payment =>
            payment.PaymentDate.Year == year ||
            (payment.PeriodStart.Date <= yearEnd && payment.PeriodEnd.Date >= yearStart));
    }

    public static bool ShouldRemoveGrandfathered(Member member, DateTime today)
    {
        if (!member.IsGrandfathered || member.Type != MembershipType.Social)
        {
            return false;
        }

        today = today.Date;
        var deadline = GrandfatheredDeadline(today.Year);
        if (today <= deadline)
        {
            return false;
        }

        var grantedOn = (member.GrandfatheredGrantedOn ?? member.CreatedAt).Date;
        if (grantedOn > deadline)
        {
            return false;
        }

        return !HasUpdatedForYear(member, today.Year);
    }

    public static bool IsPaidThrough(Member member, DateTime today)
    {
        if (member.IsLifeMember)
        {
            return true;
        }

        today = today.Date;
        if (member.Payments.Any(p => p.PeriodEnd.Date >= today))
        {
            return true;
        }

        return member.Status == MemberStatus.Active &&
               !member.DuesUnpaid &&
               member.PeriodEnd.Date >= today;
    }

    public static bool IsPaidThrough(IEnumerable<Payment> payments, DateTime today, bool isLifeMember = false)
    {
        if (isLifeMember)
        {
            return true;
        }

        today = today.Date;
        return payments.Any(p => p.PeriodEnd.Date >= today);
    }

    public static bool TryParseDuesPaid(string? value, out bool duesPaid) =>
        TryParseYesNo(value, "paid", out duesPaid);

    public static bool CountsAsNewMembershipRevenue(bool addedInApp, int priorPaymentCount) =>
        addedInApp && priorPaymentCount == 0;

    public static bool IsExpiring(DateTime periodEnd, bool isPaid, DateTime today, int withinDays, bool isLifeMember = false)
    {
        if (isLifeMember)
        {
            return false;
        }

        today = today.Date;
        periodEnd = periodEnd.Date;
        return isPaid && periodEnd >= today && periodEnd <= today.AddDays(withinDays);
    }

    public static bool TryParseLifeMember(string? value, out bool isLifeMember) =>
        TryParseYesNo(value, "life", out isLifeMember);

    public static bool TryParseGrandfathered(string? value, out bool isGrandfathered) =>
        TryParseYesNo(value, "grandfathered", out isGrandfathered);

    private static bool TryParseYesNo(string? value, string yesAlias, out bool parsed)
    {
        parsed = false;
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        var normalized = value.Trim();
        if (normalized.Equals("yes", StringComparison.OrdinalIgnoreCase) ||
            normalized.Equals("y", StringComparison.OrdinalIgnoreCase) ||
            normalized.Equals("true", StringComparison.OrdinalIgnoreCase) ||
            normalized.Equals("1", StringComparison.OrdinalIgnoreCase) ||
            normalized.Equals(yesAlias, StringComparison.OrdinalIgnoreCase))
        {
            parsed = true;
            return true;
        }

        if (normalized.Equals("no", StringComparison.OrdinalIgnoreCase) ||
            normalized.Equals("n", StringComparison.OrdinalIgnoreCase) ||
            normalized.Equals("false", StringComparison.OrdinalIgnoreCase) ||
            normalized.Equals("0", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }
}
