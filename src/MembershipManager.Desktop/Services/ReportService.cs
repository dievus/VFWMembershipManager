using MembershipManager.Data;
using Microsoft.EntityFrameworkCore;

namespace MembershipManager.Services;

public sealed class DashboardSummary
{
    public int ActiveCount { get; init; }
    public int LapsedCount { get; init; }
    public int UnpaidCount { get; init; }
    public int Expiring30Count { get; init; }
    public int Expiring60Count { get; init; }
    public int SponsorReviewCount { get; init; }
    public decimal NewMembershipRevenue { get; init; }
    public decimal NewMembershipRevenueThisYear { get; init; }
    public int NewMembershipCount { get; init; }
    public bool RatesUnset { get; init; }
    public IReadOnlyList<TypeCountRow> ByType { get; init; } = Array.Empty<TypeCountRow>();
    public IReadOnlyList<MemberListItem> Unpaid { get; init; } = Array.Empty<MemberListItem>();
    public IReadOnlyList<MemberListItem> Lapsed { get; init; } = Array.Empty<MemberListItem>();
    public IReadOnlyList<MemberListItem> Expiring { get; init; } = Array.Empty<MemberListItem>();
    public IReadOnlyList<MemberListItem> SponsorReview { get; init; } = Array.Empty<MemberListItem>();
}

public sealed class TypeCountRow
{
    public string TypeName { get; init; } = string.Empty;
    public int Active { get; init; }
    public int Lapsed { get; init; }
    public int Deceased { get; init; }
    public int Transferred { get; init; }
    public int Total { get; init; }
}

public sealed class ReportTable
{
    public string Title { get; init; } = string.Empty;
    public IReadOnlyList<string> Columns { get; init; } = Array.Empty<string>();
    public IReadOnlyList<IReadOnlyList<string>> Rows { get; init; } = Array.Empty<IReadOnlyList<string>>();
}

public sealed class ReportGridRow
{
    public string Number { get; init; } = string.Empty;
    public string FirstName { get; init; } = string.Empty;
    public string LastName { get; init; } = string.Empty;
    public DateTime DateOfBirth { get; init; }
    public string DateOfBirthLabel { get; init; } = string.Empty;
    public string Type { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string Paid { get; init; } = string.Empty;
    public DateTime PeriodEnd { get; init; }
    public string PeriodEndLabel { get; init; } = string.Empty;
    public int DaysLeft { get; init; }
    public string Phone { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public int Active { get; init; }
    public int Lapsed { get; init; }
    public int Deceased { get; init; }
    public int Transferred { get; init; }
    public int Total { get; init; }

    public static ReportGridRow From(IReadOnlyList<string> columns, IReadOnlyList<string> cells)
    {
        string Cell(string name)
        {
            var index = -1;
            for (var i = 0; i < columns.Count; i++)
            {
                if (columns[i] == name)
                {
                    index = i;
                    break;
                }
            }

            return index >= 0 && index < cells.Count ? cells[index] : string.Empty;
        }

        var periodText = Cell("Period end");
        DateTime periodEnd = default;
        var periodLabel = periodText;
        if (periodText == "Life")
        {
            periodEnd = MembershipRules.LifePeriodEnd;
            periodLabel = "Life";
        }
        else if (DateTime.TryParse(periodText, out var parsed))
        {
            periodEnd = parsed.Date;
            periodLabel = parsed.Date == MembershipRules.LifePeriodEnd.Date ? "Life" : parsed.ToString("MMM d, yyyy");
        }

        var birthText = Cell("Date of birth");
        DateTime dateOfBirth = default;
        var birthLabel = birthText;
        if (DateTime.TryParse(birthText, out var birth))
        {
            dateOfBirth = birth.Date;
            birthLabel = birth.ToString("MMM d, yyyy");
        }

        return new ReportGridRow
        {
            Number = Cell("Number"),
            FirstName = Cell("First name"),
            LastName = Cell("Last name"),
            DateOfBirth = dateOfBirth,
            DateOfBirthLabel = birthLabel,
            Type = Cell("Type"),
            Status = Cell("Status"),
            Paid = Cell("Paid"),
            PeriodEnd = periodEnd,
            PeriodEndLabel = periodLabel,
            DaysLeft = int.TryParse(Cell("Days left"), out var daysLeft) ? daysLeft : 0,
            Phone = Cell("Phone"),
            Email = Cell("Email"),
            Active = int.TryParse(Cell("Active"), out var active) ? active : 0,
            Lapsed = int.TryParse(Cell("Lapsed"), out var lapsed) ? lapsed : 0,
            Deceased = int.TryParse(Cell("Deceased"), out var deceased) ? deceased : 0,
            Transferred = int.TryParse(Cell("Transferred"), out var transferred) ? transferred : 0,
            Total = int.TryParse(Cell("Total"), out var total) ? total : 0
        };
    }
}

public sealed class ReportService
{
    private readonly string _databasePath;
    private readonly MemberService _members;
    private readonly SettingsService _settings;

    public ReportService(string databasePath)
    {
        _databasePath = databasePath;
        _members = new MemberService(databasePath);
        _settings = new SettingsService(databasePath);
    }

    public DashboardSummary GetDashboard()
    {
        var today = DateTime.Today;
        using var db = new MembershipDbContext(_databasePath);
        DatabaseInitializer.LapseExpired(db, today);
        DatabaseInitializer.RemoveExpiredGrandfathered(db, today);
        var members = db.Members.AsNoTracking().Include(m => m.Sponsor).Include(m => m.Payments).ToList();
        var newMembershipPayments = db.Payments.AsNoTracking().Where(p => p.IsNewMembership).ToList();
        var rows = _members.Search(null, null, null, null);

        var unpaid = rows.Where(r => r.Status == MemberStatus.Active && !r.IsPaid).ToList();
        var lapsed = rows
            .Where(r => r.Status == MemberStatus.Lapsed)
            .OrderBy(r => r.PeriodEnd)
            .ThenBy(r => r.FullName)
            .ToList();
        var expiring = members
            .Where(m =>
            {
                var paid = MembershipRules.IsPaidThrough(m, today);
                return m.Status == MemberStatus.Active && MembershipRules.IsExpiring(m.PeriodEnd, paid, today, 60, m.IsLifeMember);
            })
            .Select(m => rows.First(r => r.Id == m.Id))
            .OrderBy(r => r.PeriodEnd)
            .ThenBy(r => r.FullName)
            .ToList();
        var sponsorReview = rows.Where(r => r.NeedsSponsorReview).ToList();

        var byType = Enum.GetValues<MembershipType>().Select(type =>
        {
            var group = members.Where(m => m.Type == type).ToList();
            return new TypeCountRow
            {
                TypeName = MembershipLabels.TypeName(type),
                Active = group.Count(m => m.Status == MemberStatus.Active),
                Lapsed = group.Count(m => m.Status == MemberStatus.Lapsed),
                Deceased = group.Count(m => m.Status == MemberStatus.Deceased),
                Transferred = group.Count(m => m.Status == MemberStatus.Transferred),
                Total = group.Count
            };
        }).ToList();

        return new DashboardSummary
        {
            ActiveCount = members.Count(m => m.Status == MemberStatus.Active),
            LapsedCount = members.Count(m => m.Status == MemberStatus.Lapsed),
            UnpaidCount = unpaid.Count,
            Expiring30Count = members.Count(m =>
                m.Status == MemberStatus.Active &&
                MembershipRules.IsExpiring(m.PeriodEnd, MembershipRules.IsPaidThrough(m, today), today, 30, m.IsLifeMember)),
            Expiring60Count = members.Count(m =>
                m.Status == MemberStatus.Active &&
                MembershipRules.IsExpiring(m.PeriodEnd, MembershipRules.IsPaidThrough(m, today), today, 60, m.IsLifeMember)),
            SponsorReviewCount = sponsorReview.Count,
            NewMembershipRevenue = newMembershipPayments.Sum(p => p.Amount),
            NewMembershipRevenueThisYear = newMembershipPayments.Where(p => p.PaymentDate.Year == today.Year).Sum(p => p.Amount),
            NewMembershipCount = newMembershipPayments.Count,
            RatesUnset = _settings.AnyRateUnset(),
            ByType = byType,
            Unpaid = unpaid,
            Lapsed = lapsed,
            Expiring = expiring,
            SponsorReview = sponsorReview
        };
    }

    public ReportTable Build(string reportKey, MembershipType? type = null) =>
        Build(reportKey, new ReportFilter { Type = type });

    public ReportTable Build(string reportKey, ReportFilter? filter)
    {
        filter ??= new ReportFilter();
        var today = DateTime.Today;
        using var db = new MembershipDbContext(_databasePath);
        DatabaseInitializer.LapseExpired(db, today);
        DatabaseInitializer.RemoveExpiredGrandfathered(db, today);
        var members = db.Members.AsNoTracking().Include(m => m.Sponsor).Include(m => m.Payments)
            .OrderBy(m => m.LastName).ThenBy(m => m.FirstName).ToList();
        members = ApplyFilter(members, filter, today);

        var table = reportKey switch
        {
            "counts" => Counts(members, filter.Type),
            "unpaid" => Unpaid(members, today),
            "paid" => Paid(members, today),
            "expiring" => Expiring(members, today),
            _ => Roster(members, today)
        };

        var suffix = filter.TitleSuffix(reportKey);
        if (string.IsNullOrEmpty(suffix))
        {
            return table;
        }

        return new ReportTable
        {
            Title = table.Title + suffix,
            Columns = table.Columns,
            Rows = table.Rows
        };
    }

    private static List<Member> ApplyFilter(List<Member> members, ReportFilter filter, DateTime today)
    {
        IEnumerable<Member> filtered = members;
        if (!string.IsNullOrWhiteSpace(filter.Query))
        {
            var query = filter.Query.Trim();
            filtered = filtered.Where(m =>
                m.FullName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                m.FirstName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                m.LastName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                m.LocalMemberNumber.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                (m.Phone?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (m.Email?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (m.NationalMemberNumber?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        if (filter.Type is not null)
        {
            filtered = filtered.Where(m => m.Type == filter.Type);
        }

        if (filter.Status is not null)
        {
            filtered = filtered.Where(m => m.Status == filter.Status);
        }

        if (filter.Paid is not null)
        {
            filtered = filtered.Where(m => MembershipRules.IsPaidThrough(m, today) == filter.Paid);
        }

        return filtered.ToList();
    }

    private static string TypeLabel(Member member) =>
        member.IsLifeMember
            ? $"{MembershipLabels.TypeName(member.Type)} · Life"
            : MembershipLabels.TypeName(member.Type);

    private static ReportTable Roster(List<Member> members, DateTime today) => new()
    {
        Title = "Member roster",
        Columns = new[] { "Number", "First name", "Last name", "Date of birth", "Type", "Status", "Paid", "Period end", "Phone", "Email" },
        Rows = members.Select(m => (IReadOnlyList<string>)new[]
        {
            m.LocalMemberNumber,
            m.FirstName,
            m.LastName,
            m.DateOfBirth?.ToString("yyyy-MM-dd") ?? "",
            TypeLabel(m),
            MembershipLabels.StatusName(m.Status),
            m.IsLifeMember ? "Life" : MembershipRules.IsPaidThrough(m, today) ? "Paid" : "Unpaid",
            m.IsLifeMember ? "Life" : m.PeriodEnd.ToString("yyyy-MM-dd"),
            m.Phone ?? "",
            m.Email ?? ""
        }).ToList()
    };

    private static ReportTable Counts(List<Member> members, MembershipType? typeFilter = null) => new()
    {
        Title = "Counts by type and status",
        Columns = new[] { "Type", "Active", "Lapsed", "Deceased", "Transferred", "Total" },
        Rows = Enum.GetValues<MembershipType>().Where(type => typeFilter is null || type == typeFilter).Select(type =>
        {
            var group = members.Where(m => m.Type == type).ToList();
            return (IReadOnlyList<string>)new[]
            {
                MembershipLabels.TypeName(type),
                group.Count(m => m.Status == MemberStatus.Active).ToString(),
                group.Count(m => m.Status == MemberStatus.Lapsed).ToString(),
                group.Count(m => m.Status == MemberStatus.Deceased).ToString(),
                group.Count(m => m.Status == MemberStatus.Transferred).ToString(),
                group.Count.ToString()
            };
        }).ToList()
    };

    private static ReportTable Paid(List<Member> members, DateTime today) => new()
    {
        Title = "Paid members",
        Columns = new[] { "Number", "First name", "Last name", "Type", "Status", "Period end", "Phone", "Email" },
        Rows = members
            .Where(m => MembershipRules.IsPaidThrough(m, today))
            .Select(m => (IReadOnlyList<string>)new[]
            {
                m.LocalMemberNumber,
                m.FirstName,
                m.LastName,
                TypeLabel(m),
                MembershipLabels.StatusName(m.Status),
                m.IsLifeMember ? "Life" : m.PeriodEnd.ToString("yyyy-MM-dd"),
                m.Phone ?? "",
                m.Email ?? ""
            }).ToList()
    };

    private static ReportTable Unpaid(List<Member> members, DateTime today) => new()
    {
        Title = "Unpaid members",
        Columns = new[] { "Number", "First name", "Last name", "Type", "Status", "Period end", "Phone", "Email" },
        Rows = members
            .Where(m => m.Status is MemberStatus.Active or MemberStatus.Lapsed)
            .Where(m => !MembershipRules.IsPaidThrough(m, today))
            .Select(m => (IReadOnlyList<string>)new[]
            {
                m.LocalMemberNumber,
                m.FirstName,
                m.LastName,
                TypeLabel(m),
                MembershipLabels.StatusName(m.Status),
                m.IsLifeMember ? "Life" : m.PeriodEnd.ToString("yyyy-MM-dd"),
                m.Phone ?? "",
                m.Email ?? ""
            }).ToList()
    };

    private static ReportTable Expiring(List<Member> members, DateTime today) => new()
    {
        Title = "Memberships expiring within 60 days",
        Columns = new[] { "Number", "First name", "Last name", "Type", "Period end", "Days left", "Phone", "Email" },
        Rows = members
            .Where(m => m.Status == MemberStatus.Active)
            .Where(m => MembershipRules.IsExpiring(m.PeriodEnd, MembershipRules.IsPaidThrough(m, today), today, 60, m.IsLifeMember))
            .OrderBy(m => m.PeriodEnd)
            .Select(m => (IReadOnlyList<string>)new[]
            {
                m.LocalMemberNumber,
                m.FirstName,
                m.LastName,
                TypeLabel(m),
                m.PeriodEnd.ToString("yyyy-MM-dd"),
                (m.PeriodEnd.Date - today).Days.ToString(),
                m.Phone ?? "",
                m.Email ?? ""
            }).ToList()
    };
}
