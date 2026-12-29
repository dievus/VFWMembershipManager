using MembershipManager.Data;
using Microsoft.EntityFrameworkCore;

namespace MembershipManager.Services;

public sealed class PaymentService
{
    private readonly string _databasePath;
    private readonly SettingsService _settings;

    public PaymentService(string databasePath)
    {
        _databasePath = databasePath;
        _settings = new SettingsService(databasePath);
    }

    public DuesQuote QuoteFor(int memberId, DateTime paymentDate)
    {
        using var db = new MembershipDbContext(_databasePath);
        var member = db.Members.AsNoTracking().FirstOrDefault(m => m.Id == memberId)
            ?? throw new InvalidOperationException("That member was not found.");
        var payments = db.Payments.AsNoTracking().Where(p => p.MemberId == memberId).ToList();
        var rate = _settings.GetRate(member.Type);
        var currentPeriodPaid = payments.Any(p => p.PeriodEnd.Date >= member.PeriodEnd.Date && p.PeriodStart.Date <= member.PeriodEnd.Date);
        DateTime? currentEnd = currentPeriodPaid ? member.PeriodEnd : null;
        return DuesCalculator.Quote(member.Type, paymentDate, rate, currentEnd, _settings.GetProration(), member.IsLifeMember);
    }

    public DuesQuote QuoteForNew(MembershipType type, DateTime asOf)
    {
        var rate = _settings.GetRate(type);
        return DuesCalculator.Quote(type, asOf, rate, null, _settings.GetProration());
    }

    public Payment Record(
        int memberId,
        DateTime paymentDate,
        decimal amount,
        PaymentMethod method,
        DateTime periodStart,
        DateTime periodEnd,
        string? notes,
        string? recordedBy)
    {
        if (amount < 0)
        {
            throw new InvalidOperationException("Payment amount cannot be negative.");
        }

        if (periodEnd.Date < periodStart.Date)
        {
            throw new InvalidOperationException("Period end must be on or after period start.");
        }

        using var db = new MembershipDbContext(_databasePath);
        var member = db.Members.FirstOrDefault(m => m.Id == memberId)
            ?? throw new InvalidOperationException("That member was not found.");
        var priorPaymentCount = db.Payments.Count(p => p.MemberId == memberId);

        var payment = new Payment
        {
            MemberId = memberId,
            PaymentDate = paymentDate.Date,
            Amount = decimal.Round(amount, 2),
            Method = method,
            PeriodStart = periodStart.Date,
            PeriodEnd = periodEnd.Date,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            RecordedBy = recordedBy,
            IsNewMembership = MembershipRules.CountsAsNewMembershipRevenue(member.AddedInApp, priorPaymentCount),
            CreatedAt = DateTime.Now
        };
        db.Payments.Add(payment);

        if (payment.PeriodEnd >= member.PeriodEnd)
        {
            member.PeriodStart = payment.PeriodStart;
            member.PeriodEnd = payment.PeriodEnd;
            if (member.Status is MemberStatus.Active or MemberStatus.Lapsed)
            {
                member.Status = member.PeriodEnd >= DateTime.Today ? MemberStatus.Active : MemberStatus.Lapsed;
            }
        }

        if (payment.PeriodEnd >= DateTime.Today)
        {
            member.DuesUnpaid = false;
        }

        member.UpdatedAt = DateTime.Now;
        db.SaveChanges();
        ActivityLogService.Record(
            _databasePath,
            "Recorded payment",
            $"{member.LocalMemberNumber} {member.FirstName} {member.LastName}: {payment.Amount:C} {MembershipLabels.MethodName(payment.Method)}.",
            member.Id);
        return payment;
    }
}
