using MembershipManager.Data;

namespace MembershipManager.Tests;

public class MembershipRulesTests
{
    [Theory]
    [InlineData(MembershipType.VfwPost, MemberStatus.Active, true)]
    [InlineData(MembershipType.VfwAuxiliary, MemberStatus.Active, true)]
    [InlineData(MembershipType.Associate, MemberStatus.Active, true)]
    [InlineData(MembershipType.Social, MemberStatus.Active, false)]
    [InlineData(MembershipType.Associate, MemberStatus.Lapsed, false)]
    public void CanSponsor_RequiresActiveNonSocialMember(MembershipType type, MemberStatus status, bool expected)
    {
        Assert.Equal(expected, MembershipRules.CanSponsor(type, status));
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
    }
}
