namespace MembershipManager.Data;

public static class MembershipRules
{
    public static bool RequiresSponsor(MembershipType type) => type == MembershipType.Social;

    public static bool RequiresNationalNumber(MembershipType type) =>
        type is MembershipType.VfwPost or MembershipType.VfwAuxiliary;

    public static bool IsVeteranType(MembershipType type) =>
        type is MembershipType.VfwPost or MembershipType.Associate;

    public static bool CanSponsor(MembershipType type, MemberStatus status) =>
        status == MemberStatus.Active && type != MembershipType.Social;

    public static bool NeedsSponsorReview(
        MembershipType memberType,
        MemberStatus memberStatus,
        MembershipType? sponsorType,
        MemberStatus? sponsorStatus)
    {
        if (memberType != MembershipType.Social || memberStatus != MemberStatus.Active)
        {
            return false;
        }

        if (sponsorType is null || sponsorStatus is null)
        {
            return true;
        }

        return !CanSponsor(sponsorType.Value, sponsorStatus.Value);
    }

    public static bool ShouldLapse(MemberStatus status, DateTime periodEnd, DateTime today) =>
        status == MemberStatus.Active && periodEnd.Date < today.Date;

    public static bool IsPaidThrough(IEnumerable<Payment> payments, DateTime today)
    {
        today = today.Date;
        return payments.Any(p => p.PeriodStart.Date <= today && p.PeriodEnd.Date >= today);
    }

    public static bool IsExpiring(DateTime periodEnd, bool isPaid, DateTime today, int withinDays)
    {
        today = today.Date;
        periodEnd = periodEnd.Date;
        return isPaid && periodEnd >= today && periodEnd <= today.AddDays(withinDays);
    }
}
