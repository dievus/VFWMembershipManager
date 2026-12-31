using MembershipManager.Data;

namespace MembershipManager.Tests;

public class MembershipRulesTests
{
    [Theory]
    [InlineData(MembershipType.VfwPost, MemberStatus.Active, true)]
    [InlineData(MembershipType.VfwAuxiliary, MemberStatus.Active, true)]
    [InlineData(MembershipType.Associate, MemberStatus.Active, true)]
    [InlineData(MembershipType.Social, MemberStatus.Active, true)]
    [InlineData(MembershipType.Associate, MemberStatus.Lapsed, false)]
    public void CanSponsor_RequiresActiveMemberWhenTypeIsAllowed(MembershipType type, MemberStatus status, bool expected)
    {
        Assert.Equal(expected, MembershipRules.CanSponsor(type, status));
    }

    [Fact]
    public void CanSponsor_BlocksTypeWhenYearlyLimitIsZero()
    {
        var rules = new SponsorshipRules(new Dictionary<MembershipType, int?>
        {
            [MembershipType.Social] = 0
        });

        Assert.False(MembershipRules.CanSponsor(MembershipType.Social, MemberStatus.Active, rules));
        Assert.True(MembershipRules.CanSponsor(MembershipType.VfwPost, MemberStatus.Active, rules));
    }

    [Fact]
    public void SocialMember_WithoutSponsor_NeedsReview()
    {
        Assert.True(MembershipRules.NeedsSponsorReview(MembershipType.Social, MemberStatus.Active, null, null));
    }

    [Fact]
    public void SocialMember_WithLapsedSponsor_NeedsReview()
    {
        Assert.True(MembershipRules.NeedsSponsorReview(
            MembershipType.Social,
            MemberStatus.Active,
            MembershipType.Associate,
            MemberStatus.Lapsed));
    }

    [Fact]
    public void SocialMember_WithActiveAssociateSponsor_DoesNotNeedReview()
    {
        Assert.False(MembershipRules.NeedsSponsorReview(
            MembershipType.Social,
            MemberStatus.Active,
            MembershipType.Associate,
            MemberStatus.Active));
    }

    [Fact]
    public void SocialMember_WithActiveSocialSponsor_DoesNotNeedReview()
    {
        Assert.False(MembershipRules.NeedsSponsorReview(
            MembershipType.Social,
            MemberStatus.Active,
            MembershipType.Social,
            MemberStatus.Active));
    }

    [Fact]
    public void GrandfatheredSocialMember_DoesNotNeedSponsorReview()
    {
        Assert.False(MembershipRules.NeedsSponsorReview(
            MembershipType.Social,
            MemberStatus.Active,
            null,
            null,
            true));
        Assert.False(MembershipRules.RequiresSponsor(MembershipType.Social, true));
        Assert.True(MembershipRules.RequiresSponsor(MembershipType.Social, false));
        Assert.True(MembershipRules.AllowsGrandfathered(MembershipType.Social));
        Assert.False(MembershipRules.AllowsGrandfathered(MembershipType.VfwPost));
    }

    [Fact]
    public void ActiveMember_PastPeriodEnd_ShouldLapse()
    {
        Assert.True(MembershipRules.ShouldLapse(MemberStatus.Active, new DateTime(2026, 12, 27), new DateTime(2026, 12, 28)));
        Assert.False(MembershipRules.ShouldLapse(MemberStatus.Deceased, new DateTime(2026, 12, 27), new DateTime(2026, 12, 28)));
        Assert.False(MembershipRules.ShouldLapse(MemberStatus.Active, new DateTime(2026, 12, 28), new DateTime(2026, 12, 28)));
    }

    [Fact]
    public void PaidThrough_RequiresPaymentCoveringToday()
    {
        var payments = new[]
        {
            new Payment
            {
                PeriodStart = new DateTime(2026, 1, 1),
                PeriodEnd = new DateTime(2026, 12, 31)
            }
        };

        Assert.True(MembershipRules.IsPaidThrough(payments, new DateTime(2026, 12, 28)));
        Assert.False(MembershipRules.IsPaidThrough(payments, new DateTime(2027, 1, 1)));
        Assert.True(MembershipRules.IsPaidThrough(
            new[] { new Payment { PeriodStart = new DateTime(2027, 1, 1), PeriodEnd = new DateTime(2027, 12, 31) } },
            new DateTime(2026, 12, 28)));
    }

    [Fact]
    public void ActiveMember_StaysPaidUntilPeriodEndsUnlessMarkedUnpaid()
    {
        var current = new Member
        {
            Status = MemberStatus.Active,
            PeriodEnd = new DateTime(2026, 12, 31)
        };
        var prepaid = new Member
        {
            Status = MemberStatus.Active,
            PeriodStart = new DateTime(2027, 1, 1),
            PeriodEnd = new DateTime(2027, 12, 31)
        };
        var unpaid = new Member
        {
            Status = MemberStatus.Active,
            PeriodEnd = new DateTime(2026, 12, 31),
            DuesUnpaid = true
        };
        var lapsed = new Member
        {
            Status = MemberStatus.Lapsed,
            PeriodEnd = new DateTime(2026, 11, 30)
        };

        Assert.True(MembershipRules.IsPaidThrough(current, new DateTime(2026, 12, 28)));
        Assert.True(MembershipRules.IsPaidThrough(prepaid, new DateTime(2026, 12, 28)));
        Assert.False(MembershipRules.IsPaidThrough(unpaid, new DateTime(2026, 12, 28)));
        Assert.False(MembershipRules.IsPaidThrough(lapsed, new DateTime(2026, 12, 28)));
        Assert.False(MembershipRules.IsPaidThrough(current, new DateTime(2027, 1, 1)));
    }

    [Fact]
    public void LifeMember_DoesNotLapseAndIsPaid()
    {
        Assert.False(MembershipRules.ShouldLapse(MemberStatus.Active, new DateTime(2020, 1, 1), new DateTime(2026, 12, 28), true));
        Assert.True(MembershipRules.IsPaidThrough(Array.Empty<Payment>(), new DateTime(2026, 12, 28), true));
        Assert.True(MembershipRules.IsPaidThrough(new Member { IsLifeMember = true, Status = MemberStatus.Active, PeriodEnd = new DateTime(2020, 1, 1) }, new DateTime(2026, 12, 28)));
        Assert.False(MembershipRules.IsExpiring(MembershipRules.LifePeriodEnd, true, new DateTime(2026, 12, 28), 60, true));
        Assert.True(MembershipRules.AllowsLifeMembership(MembershipType.VfwPost));
        Assert.True(MembershipRules.AllowsLifeMembership(MembershipType.VfwAuxiliary));
        Assert.False(MembershipRules.AllowsLifeMembership(MembershipType.Social));
    }

    [Theory]
    [InlineData("Yes", true)]
    [InlineData("life", true)]
    [InlineData("No", false)]
    [InlineData("", false)]
    public void LifeMember_ParsesImportValues(string value, bool expected)
    {
        Assert.True(MembershipRules.TryParseLifeMember(value, out var parsed));
        Assert.Equal(expected, parsed);
    }

    [Theory]
    [InlineData("Yes", true)]
    [InlineData("grandfathered", true)]
    [InlineData("No", false)]
    [InlineData("", false)]
    public void Grandfathered_ParsesImportValues(string value, bool expected)
    {
        Assert.True(MembershipRules.TryParseGrandfathered(value, out var parsed));
        Assert.Equal(expected, parsed);
    }

    [Fact]
    public void GrandfatheredSocialMember_KeepsStatusThroughJune30()
    {
        var member = GrandfatheredSocial(new DateTime(2026, 12, 28), new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));

        Assert.False(MembershipRules.ShouldRemoveGrandfathered(member, new DateTime(2027, 6, 30)));
        Assert.True(MembershipRules.ShouldRemoveGrandfathered(member, new DateTime(2027, 7, 1)));
    }

    [Fact]
    public void GrandfatheredSocialMember_KeepsStatusAfterJune30WhenRenewed()
    {
        var member = GrandfatheredSocial(new DateTime(2026, 12, 28), new DateTime(2027, 1, 1), new DateTime(2027, 12, 31));
        member.Payments.Add(new Payment
        {
            PaymentDate = new DateTime(2027, 3, 15),
            PeriodStart = new DateTime(2027, 1, 1),
            PeriodEnd = new DateTime(2027, 12, 31)
        });

        Assert.False(MembershipRules.ShouldRemoveGrandfathered(member, new DateTime(2027, 7, 1)));
    }

    [Fact]
    public void GrandfatheredSocialMember_GrantedAfterJune30_IsNotRemovedThatYear()
    {
        var member = GrandfatheredSocial(new DateTime(2026, 12, 28), new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));

        Assert.False(MembershipRules.ShouldRemoveGrandfathered(member, new DateTime(2026, 12, 28)));
    }

    [Theory]
    [InlineData(true, 0, true)]
    [InlineData(true, 1, false)]
    [InlineData(false, 0, false)]
    [InlineData(false, 2, false)]
    public void NewMembershipRevenue_CountsOnlyFirstPaymentForMembersAddedInApp(bool addedInApp, int priorPayments, bool expected)
    {
        Assert.Equal(expected, MembershipRules.CountsAsNewMembershipRevenue(addedInApp, priorPayments));
    }

    private static Member GrandfatheredSocial(DateTime grantedOn, DateTime periodStart, DateTime periodEnd) => new()
    {
        Type = MembershipType.Social,
        Status = MemberStatus.Active,
        IsGrandfathered = true,
        GrandfatheredGrantedOn = grantedOn,
        CreatedAt = grantedOn,
        PeriodStart = periodStart,
        PeriodEnd = periodEnd
    };
}
