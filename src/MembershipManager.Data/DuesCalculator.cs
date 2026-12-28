namespace MembershipManager.Data;

public sealed record DuesQuote(
    decimal Amount,
    DateTime PeriodStart,
    DateTime PeriodEnd,
    bool IsProrated,
    string Summary);

public static class DuesCalculator
{
    public static bool UsesCalendarYear(MembershipType type) =>
        type is MembershipType.Associate or MembershipType.Social;

    public static bool IsAfterJune30(DateTime date) =>
        date.Date > new DateTime(date.Year, 6, 30);

    public static (DateTime Start, DateTime End) CalendarPeriod(int year) =>
        (new DateTime(year, 1, 1), new DateTime(year, 12, 31));

    public static (DateTime Start, DateTime End) AnniversaryPeriod(DateTime start)
    {
        start = start.Date;
        return (start, start.AddYears(1).AddDays(-1));
    }

    public static DuesQuote Quote(
        MembershipType type,
        DateTime paymentDate,
        decimal annualAmount,
        DateTime? currentPeriodEnd,
        ProrationRules? proration = null,
        bool isLifeMember = false)
    {
        proration ??= ProrationRules.Default;
        paymentDate = paymentDate.Date;
        annualAmount = decimal.Round(annualAmount, 2, MidpointRounding.AwayFromZero);
        var typeName = MembershipLabels.TypeName(type);

        if (isLifeMember)
        {
            return new DuesQuote(
                0m,
                paymentDate,
                MembershipRules.LifePeriodEnd,
                false,
                $"{typeName} life members do not owe annual dues.");
        }

        if (UsesCalendarYear(type))
        {
            var year = ResolveCalendarYear(paymentDate, currentPeriodEnd);
            var (start, end) = CalendarPeriod(year);
            var prorate = proration.AppliesTo(type, paymentDate, year);
            var amount = prorate ? proration.Charge(annualAmount) : annualAmount;
            var feeText = prorate
                ? proration.DescribeCharge(annualAmount, typeName)
                : $"Full annual {typeName} dues of {amount:C}";
            var summary =
                $"{feeText} for {year}. Coverage runs {start:MMM d, yyyy} through {end:MMM d, yyyy}.";
            return new DuesQuote(amount, start, end, prorate, summary);
        }

        DateTime anniversaryStart;
        if (currentPeriodEnd.HasValue && currentPeriodEnd.Value.Date >= paymentDate)
        {
            anniversaryStart = currentPeriodEnd.Value.Date.AddDays(1);
        }
        else
        {
            anniversaryStart = paymentDate;
        }

        var (annStart, annEnd) = AnniversaryPeriod(anniversaryStart);
        var anniversaryProrate = proration.AppliesTo(type, paymentDate, paymentDate.Year);
        var anniversaryAmount = anniversaryProrate ? proration.Charge(annualAmount) : annualAmount;
        var anniversaryFee = anniversaryProrate
            ? proration.DescribeCharge(annualAmount, typeName)
            : $"Full annual {typeName} dues of {anniversaryAmount:C}";
        var annSummary =
            $"{anniversaryFee}. Coverage runs {annStart:MMM d, yyyy} through {annEnd:MMM d, yyyy}.";
        return new DuesQuote(anniversaryAmount, annStart, annEnd, anniversaryProrate, annSummary);
    }

    private static int ResolveCalendarYear(DateTime paymentDate, DateTime? currentPeriodEnd)
    {
        if (currentPeriodEnd.HasValue)
        {
            var coveredThrough = currentPeriodEnd.Value.Date;
            var coveredYearEnd = new DateTime(coveredThrough.Year, 12, 31);
            if (coveredThrough >= coveredYearEnd && coveredThrough.Year >= paymentDate.Year)
            {
                return coveredThrough.Year + 1;
            }
        }

        return paymentDate.Year;
    }
}
