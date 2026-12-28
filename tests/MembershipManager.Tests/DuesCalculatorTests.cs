using MembershipManager.Data;

namespace MembershipManager.Tests;

public class DuesCalculatorTests
{
    [Fact]
    public void Associate_OnOrBeforeJune30_ChargesFullCalendarYear()
    {
        var quote = DuesCalculator.Quote(MembershipType.Associate, new DateTime(2026, 6, 30), 40m, null);

        Assert.Equal(40m, quote.Amount);
        Assert.False(quote.IsProrated);
        Assert.Equal(new DateTime(2026, 1, 1), quote.PeriodStart);
        Assert.Equal(new DateTime(2026, 12, 31), quote.PeriodEnd);
    }

    [Fact]
    public void Associate_AfterJune30_ChargesHalfThroughDecember31()
    {
        var quote = DuesCalculator.Quote(MembershipType.Associate, new DateTime(2026, 7, 1), 40m, null);

        Assert.Equal(20m, quote.Amount);
        Assert.True(quote.IsProrated);
        Assert.Equal(new DateTime(2026, 1, 1), quote.PeriodStart);
        Assert.Equal(new DateTime(2026, 12, 31), quote.PeriodEnd);
    }

    [Fact]
    public void Social_DecemberJoin_IsProrated()
    {
        var quote = DuesCalculator.Quote(MembershipType.Social, new DateTime(2026, 12, 28), 30m, null);

        Assert.Equal(15m, quote.Amount);
        Assert.True(quote.IsProrated);
        Assert.Equal(new DateTime(2026, 12, 31), quote.PeriodEnd);
    }

    [Fact]
    public void Associate_AlreadyPaidCurrentYear_RenewsNextYearAtFullFee()
    {
        var quote = DuesCalculator.Quote(
            MembershipType.Associate,
            new DateTime(2026, 12, 28),
            40m,
            new DateTime(2026, 12, 31));

        Assert.Equal(40m, quote.Amount);
        Assert.False(quote.IsProrated);
        Assert.Equal(new DateTime(2027, 1, 1), quote.PeriodStart);
        Assert.Equal(new DateTime(2027, 12, 31), quote.PeriodEnd);
    }

    [Fact]
    public void Post_UsesAnniversaryPeriodAndFullFeeAfterJune30()
    {
        var quote = DuesCalculator.Quote(MembershipType.VfwPost, new DateTime(2026, 8, 15), 50m, null);

        Assert.Equal(50m, quote.Amount);
        Assert.False(quote.IsProrated);
        Assert.Equal(new DateTime(2026, 8, 15), quote.PeriodStart);
        Assert.Equal(new DateTime(2027, 8, 14), quote.PeriodEnd);
    }

    [Fact]
    public void Auxiliary_RenewalBeforeExpiry_StartsDayAfterCurrentPeriod()
    {
        var quote = DuesCalculator.Quote(
            MembershipType.VfwAuxiliary,
            new DateTime(2026, 12, 1),
            35m,
            new DateTime(2027, 2, 28));

        Assert.Equal(35m, quote.Amount);
        Assert.Equal(new DateTime(2027, 3, 1), quote.PeriodStart);
        Assert.Equal(new DateTime(2028, 2, 29), quote.PeriodEnd);
    }

    [Fact]
    public void Post_RenewalAfterLapse_StartsOnPaymentDate()
    {
        var quote = DuesCalculator.Quote(
            MembershipType.VfwPost,
            new DateTime(2027, 3, 10),
            50m,
            new DateTime(2027, 2, 28));

        Assert.Equal(new DateTime(2027, 3, 10), quote.PeriodStart);
        Assert.Equal(new DateTime(2028, 3, 9), quote.PeriodEnd);
    }

    [Fact]
    public void HalfFee_RoundsAwayFromZero()
    {
        var quote = DuesCalculator.Quote(MembershipType.Social, new DateTime(2026, 9, 1), 25.01m, null);
        Assert.Equal(12.51m, quote.Amount);
    }

    [Fact]
    public void CustomCutoff_UsesOfficerDate()
    {
        var rules = ProrationRules.Default with { CutoffMonth = 3, CutoffDay = 31 };
        var before = DuesCalculator.Quote(MembershipType.Associate, new DateTime(2026, 3, 31), 40m, null, rules);
        var after = DuesCalculator.Quote(MembershipType.Associate, new DateTime(2026, 4, 1), 40m, null, rules);

        Assert.Equal(40m, before.Amount);
        Assert.False(before.IsProrated);
        Assert.Equal(20m, after.Amount);
        Assert.True(after.IsProrated);
    }

    [Fact]
    public void PercentCharge_UsesOfficerPercent()
    {
        var rules = ProrationRules.Default with
        {
            ChargeMode = ProrationChargeMode.Percent,
            Percent = 25m
        };
        var quote = DuesCalculator.Quote(MembershipType.Social, new DateTime(2026, 8, 1), 40m, null, rules);

        Assert.Equal(10m, quote.Amount);
        Assert.True(quote.IsProrated);
    }

    [Fact]
    public void FixedCharge_UsesOfficerAmount()
    {
        var rules = ProrationRules.Default with
        {
            ChargeMode = ProrationChargeMode.FixedAmount,
            FixedAmount = 12.50m
        };
        var quote = DuesCalculator.Quote(MembershipType.Associate, new DateTime(2026, 10, 1), 40m, null, rules);

        Assert.Equal(12.50m, quote.Amount);
        Assert.True(quote.IsProrated);
    }

    [Fact]
    public void DisabledProration_ChargesFullFeeAfterCutoff()
    {
        var rules = ProrationRules.Default with { Enabled = false };
        var quote = DuesCalculator.Quote(MembershipType.Associate, new DateTime(2026, 8, 1), 40m, null, rules);

        Assert.Equal(40m, quote.Amount);
        Assert.False(quote.IsProrated);
    }

    [Fact]
    public void UnselectedType_IsNotProrated()
    {
        var rules = ProrationRules.Default with
        {
            Types = new HashSet<MembershipType> { MembershipType.Social }
        };
        var quote = DuesCalculator.Quote(MembershipType.Associate, new DateTime(2026, 8, 1), 40m, null, rules);

        Assert.Equal(40m, quote.Amount);
        Assert.False(quote.IsProrated);
    }

    [Fact]
    public void Post_CanUseOfficerProrationWhenSelected()
    {
        var rules = ProrationRules.Default with
        {
            Types = new HashSet<MembershipType> { MembershipType.VfwPost }
        };
        var quote = DuesCalculator.Quote(MembershipType.VfwPost, new DateTime(2026, 8, 15), 50m, null, rules);

        Assert.Equal(25m, quote.Amount);
        Assert.True(quote.IsProrated);
        Assert.Equal(new DateTime(2026, 8, 15), quote.PeriodStart);
        Assert.Equal(new DateTime(2027, 8, 14), quote.PeriodEnd);
    }

    [Fact]
    public void LifeMember_HasNoAnnualDues()
    {
        var quote = DuesCalculator.Quote(
            MembershipType.VfwPost,
            new DateTime(2026, 12, 28),
            45m,
            new DateTime(2027, 1, 1),
            isLifeMember: true);

        Assert.Equal(0m, quote.Amount);
        Assert.False(quote.IsProrated);
        Assert.Equal(MembershipRules.LifePeriodEnd, quote.PeriodEnd);
    }
}
