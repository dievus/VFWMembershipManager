using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using MembershipManager.Data;
using Microsoft.EntityFrameworkCore;

namespace MembershipManager.Services;

public sealed class ImportResult
{
    public int Created { get; init; }
    public int Updated { get; init; }
    public IReadOnlyList<string> Errors { get; init; } = Array.Empty<string>();

    public string Summary =>
        $"Created {Created}, updated {Updated}." +
        (Errors.Count == 0 ? " No errors." : $" {Errors.Count} row(s) had errors.");
}

public sealed class ImportExportService
{
    private readonly string _databasePath;

    public static readonly string[] MemberHeaders =
    {
        "LocalMemberNumber", "FirstName", "LastName", "MembershipType", "Status", "JoinDate",
        "PeriodStart", "PeriodEnd", "NationalMemberNumber", "StreetAddress", "City", "State",
        "PostalCode", "Phone", "Email", "DateOfBirth", "BranchOfService", "SponsorLocalMemberNumber",
        "LifeMember", "Grandfathered", "DuesPaid", "Notes"
    };

    public static readonly string[] PaymentHeaders =
    {
        "LocalMemberNumber", "PaymentDate", "Amount", "Method", "PeriodStart", "PeriodEnd", "Notes"
    };

    public ImportExportService(string databasePath)
    {
        _databasePath = databasePath;
    }

    public void ExportMembersCsv(string path)
    {
        File.WriteAllText(path, BuildMemberCsv(), new UTF8Encoding(true));
    }

    public void ExportPaymentsCsv(string path)
    {
        File.WriteAllText(path, BuildPaymentCsv(), new UTF8Encoding(true));
    }

    public void ExportMembersExcel(string path)
    {
        WriteExcel(path, "Members", MemberHeaders, MemberRows());
    }

    public void ExportPaymentsExcel(string path)
    {
        WriteExcel(path, "Payments", PaymentHeaders, PaymentRows());
    }

    public void WriteMemberTemplate(string path, bool excel)
    {
        if (excel)
        {
            WriteExcel(path, "Members", MemberHeaders, Array.Empty<IReadOnlyList<string>>());
        }
        else
        {
            File.WriteAllText(path, CsvHelper.Write(MemberHeaders, Array.Empty<IReadOnlyList<string>>()), new UTF8Encoding(true));
        }
    }

    public void WritePaymentTemplate(string path, bool excel)
    {
        if (excel)
        {
            WriteExcel(path, "Payments", PaymentHeaders, Array.Empty<IReadOnlyList<string>>());
        }
        else
        {
            File.WriteAllText(path, CsvHelper.Write(PaymentHeaders, Array.Empty<IReadOnlyList<string>>()), new UTF8Encoding(true));
        }
    }

    public void ExportReport(string path, ReportTable table, bool excel)
    {
        if (excel)
        {
            WriteExcel(path, table.Title, table.Columns, table.Rows);
        }
        else
        {
            File.WriteAllText(path, CsvHelper.Write(table.Columns, table.Rows), new UTF8Encoding(true));
        }
    }

    public ImportResult ImportMembers(string path)
    {
        var rows = ReadRows(path, "Members");
        var errors = new List<string>();
        var created = 0;
        var updated = 0;

        using var db = new MembershipDbContext(_databasePath);
        var existing = db.Members.ToDictionary(m => m.LocalMemberNumber, StringComparer.OrdinalIgnoreCase);
        var pendingSponsors = new List<(Member Member, string SponsorNumber, int RowNumber)>();

        for (var i = 0; i < rows.Count; i++)
        {
            var rowNumber = i + 2;
            var row = rows[i];
            try
            {
                var first = CsvHelper.Get(row, "FirstName", "First Name");
                var last = CsvHelper.Get(row, "LastName", "Last Name");
                if (string.IsNullOrWhiteSpace(first) || string.IsNullOrWhiteSpace(last))
                {
                    throw new InvalidOperationException("First and last name are required.");
                }

                if (!MembershipLabels.TryParseType(CsvHelper.Get(row, "MembershipType", "Type"), out var type))
                {
                    throw new InvalidOperationException("Membership type is missing or invalid.");
                }

                var statusText = CsvHelper.Get(row, "Status");
                var status = MemberStatus.Active;
                if (!string.IsNullOrWhiteSpace(statusText) && !MembershipLabels.TryParseStatus(statusText, out status))
                {
                    throw new InvalidOperationException("Status is invalid.");
                }

                if (!TryParseDate(CsvHelper.Get(row, "JoinDate", "Join Date"), out var joinDate))
                {
                    throw new InvalidOperationException("Join date is missing or invalid.");
                }

                var number = CsvHelper.Get(row, "LocalMemberNumber", "Member Number", "Number");
                Member member;
                var isNew = false;
                if (!string.IsNullOrWhiteSpace(number) && existing.TryGetValue(number, out var found))
                {
                    member = found;
                    updated++;
                }
                else
                {
                    member = new Member
                    {
                        LocalMemberNumber = string.IsNullOrWhiteSpace(number) ? NextNumber(db, existing.Keys) : number,
                        CreatedAt = DateTime.Now
                    };
                    db.Members.Add(member);
                    existing[member.LocalMemberNumber] = member;
                    created++;
                    isNew = true;
                }

                member.FirstName = first;
                member.LastName = last;
                member.Type = type;
                member.Status = status;
                member.JoinDate = joinDate;
                member.PeriodStart = TryParseDate(CsvHelper.Get(row, "PeriodStart", "Period Start"), out var periodStart)
                    ? periodStart
                    : (isNew ? DuesCalculator.Quote(type, joinDate, 0, null).PeriodStart : member.PeriodStart);
                member.PeriodEnd = TryParseDate(CsvHelper.Get(row, "PeriodEnd", "Period End"), out var periodEnd)
                    ? periodEnd
                    : (isNew ? DuesCalculator.Quote(type, joinDate, 0, null).PeriodEnd : member.PeriodEnd);
                member.NationalMemberNumber = EmptyToNull(CsvHelper.Get(row, "NationalMemberNumber", "National Number"));
                member.StreetAddress = EmptyToNull(CsvHelper.Get(row, "StreetAddress", "Address"));
                member.City = EmptyToNull(CsvHelper.Get(row, "City"));
                member.State = EmptyToNull(CsvHelper.Get(row, "State"));
                member.PostalCode = EmptyToNull(CsvHelper.Get(row, "PostalCode", "Zip"));
                if (!ContactRules.TryNormalizePhone(CsvHelper.Get(row, "Phone"), out var phone, out var phoneError))
                {
                    throw new InvalidOperationException(phoneError);
                }

                if (!ContactRules.TryNormalizeEmail(CsvHelper.Get(row, "Email"), out var email, out var emailError))
                {
                    throw new InvalidOperationException(emailError);
                }

                member.Phone = phone;
                member.Email = email;
                member.DateOfBirth = TryParseDate(CsvHelper.Get(row, "DateOfBirth", "Date of Birth"), out var dob) ? dob : null;
                member.BranchOfService = EmptyToNull(CsvHelper.Get(row, "BranchOfService", "Branch"));
                member.Notes = EmptyToNull(CsvHelper.Get(row, "Notes"));
                member.UpdatedAt = DateTime.Now;

                var lifeText = CsvHelper.Get(row, "LifeMember", "Life Member", "Life");
                if (!MembershipRules.TryParseLifeMember(lifeText, out var isLifeMember))
                {
                    throw new InvalidOperationException("Life member value is invalid. Use Yes or No.");
                }

                if (isLifeMember && !MembershipRules.AllowsLifeMembership(type))
                {
                    throw new InvalidOperationException("Life membership is only available for VFW Post and VFW Auxiliary members.");
                }

                member.IsLifeMember = isLifeMember;
                if (member.IsLifeMember)
                {
                    member.PeriodEnd = MembershipRules.LifePeriodEnd;
                    if (member.Status == MemberStatus.Lapsed)
                    {
                        member.Status = MemberStatus.Active;
                    }
                }

                var grandfatheredText = CsvHelper.Get(row, "Grandfathered", "IsGrandfathered");
                if (!MembershipRules.TryParseGrandfathered(grandfatheredText, out var isGrandfathered))
                {
                    throw new InvalidOperationException("Grandfathered value is invalid. Use Yes or No.");
                }

                if (isGrandfathered && !MembershipRules.AllowsGrandfathered(type))
                {
                    throw new InvalidOperationException("Grandfathered status is only available for Social members.");
                }

                member.IsGrandfathered = isGrandfathered;
                if (isGrandfathered)
                {
                    member.GrandfatheredGrantedOn ??= DateTime.Today;
                }
                else
                {
                    member.GrandfatheredGrantedOn = null;
                }

                var duesPaidText = CsvHelper.Get(row, "DuesPaid", "Dues Paid", "Paid");
                if (!MembershipRules.TryParseDuesPaid(duesPaidText, out var duesPaid))
                {
                    throw new InvalidOperationException("Dues paid value is invalid. Use Yes or No.");
                }

                member.DuesUnpaid = !member.IsLifeMember && !string.IsNullOrWhiteSpace(duesPaidText) && !duesPaid;

                var sponsorNumber = CsvHelper.Get(row, "SponsorLocalMemberNumber", "Sponsor");
                if (type == MembershipType.Social)
                {
                    if (!string.IsNullOrWhiteSpace(sponsorNumber))
                    {
                        pendingSponsors.Add((member, sponsorNumber, rowNumber));
                    }
                }
                else
                {
                    member.SponsorId = null;
                }
            }
            catch (Exception ex)
            {
                errors.Add($"Row {rowNumber}: {ex.Message}");
            }
        }

        db.SaveChanges();

        var sponsorshipRules = SponsorshipRules.FromStored(
            db.AppSettings.AsNoTracking()
                .Where(s => s.Key.StartsWith("Sponsorship."))
                .ToDictionary(s => s.Key, s => s.Value));
        var usedThisYear = db.SocialSponsorships.AsNoTracking()
            .Where(row => row.Year == DateTime.Today.Year)
            .AsEnumerable()
            .GroupBy(row => row.SponsorId)
            .ToDictionary(group => group.Key, group => group.Select(row => row.SocialMemberId).Distinct().Count());

        foreach (var pending in pendingSponsors)
        {
            if (!existing.TryGetValue(pending.SponsorNumber, out var sponsor) &&
                !db.Members.Any(m => m.LocalMemberNumber == pending.SponsorNumber))
            {
                errors.Add($"Row {pending.RowNumber}: Sponsor {pending.SponsorNumber} was not found.");
                continue;
            }

            sponsor ??= db.Members.First(m => m.LocalMemberNumber == pending.SponsorNumber);
            if (sponsor.Id == pending.Member.Id)
            {
                errors.Add($"Row {pending.RowNumber}: A member cannot sponsor themselves.");
                continue;
            }

            var originalSponsorId = pending.Member.SponsorId;
            if (originalSponsorId == sponsor.Id)
            {
                continue;
            }

            if (!MembershipRules.CanSponsor(sponsor.Type, sponsor.Status, sponsorshipRules))
            {
                errors.Add($"Row {pending.RowNumber}: The sponsor must be an active member whose membership type is allowed to sponsor Social members.");
                continue;
            }

            var used = usedThisYear.GetValueOrDefault(sponsor.Id);
            if (!sponsorshipRules.HasSlots(sponsor.Type, used))
            {
                errors.Add($"Row {pending.RowNumber}: {sponsor.FullName} has already sponsored the yearly limit of new Social members.");
                continue;
            }

            pending.Member.SponsorId = sponsor.Id;
            SponsorshipService.Record(db, sponsor.Id, pending.Member.Id, DateTime.Now);
            usedThisYear[sponsor.Id] = used + 1;
        }

        db.SaveChanges();

        var paymentsCreated = 0;
        if (HasSheet(path, "Payments"))
        {
            var paymentResult = ImportPayments(path, writeLog: false);
            paymentsCreated = paymentResult.Created;
            errors.AddRange(paymentResult.Errors);
        }

        var result = new ImportResult { Created = created, Updated = updated, Errors = errors };
        ActivityLogService.Record(
            _databasePath,
            "Imported members",
            $"{result.Summary} Payments created {paymentsCreated}.");
        return result;
    }

    public ImportResult ImportPayments(string path) => ImportPayments(path, writeLog: true);

    private ImportResult ImportPayments(string path, bool writeLog)
    {
        var rows = ReadRows(path, "Payments");
        var errors = new List<string>();
        var created = 0;

        using var db = new MembershipDbContext(_databasePath);
        var members = db.Members.ToDictionary(m => m.LocalMemberNumber, StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < rows.Count; i++)
        {
            var rowNumber = i + 2;
            var row = rows[i];
            try
            {
                var number = CsvHelper.Get(row, "LocalMemberNumber", "Member Number", "Number");
                if (!members.TryGetValue(number, out var member))
                {
                    throw new InvalidOperationException($"Member {number} was not found.");
                }

                if (!TryParseDate(CsvHelper.Get(row, "PaymentDate", "Date"), out var paymentDate))
                {
                    throw new InvalidOperationException("Payment date is missing or invalid.");
                }

                if (!decimal.TryParse(CsvHelper.Get(row, "Amount"), NumberStyles.Number, CultureInfo.CurrentCulture, out var amount) &&
                    !decimal.TryParse(CsvHelper.Get(row, "Amount"), NumberStyles.Number, CultureInfo.InvariantCulture, out amount))
                {
                    throw new InvalidOperationException("Amount is missing or invalid.");
                }

                var methodText = CsvHelper.Get(row, "Method");
                var method = PaymentMethod.Cash;
                if (!string.IsNullOrWhiteSpace(methodText) && !MembershipLabels.TryParseMethod(methodText, out method))
                {
                    throw new InvalidOperationException("Payment method is invalid.");
                }

                if (!TryParseDate(CsvHelper.Get(row, "PeriodStart", "Period Start"), out var periodStart))
                {
                    throw new InvalidOperationException("Period start is missing or invalid.");
                }

                if (!TryParseDate(CsvHelper.Get(row, "PeriodEnd", "Period End"), out var periodEnd))
                {
                    throw new InvalidOperationException("Period end is missing or invalid.");
                }

                db.Payments.Add(new Payment
                {
                    MemberId = member.Id,
                    PaymentDate = paymentDate,
                    Amount = decimal.Round(amount, 2),
                    Method = method,
                    PeriodStart = periodStart,
                    PeriodEnd = periodEnd,
                    Notes = EmptyToNull(CsvHelper.Get(row, "Notes")),
                    RecordedBy = "Import",
                    CreatedAt = DateTime.Now
                });

                if (periodEnd >= member.PeriodEnd)
                {
                    member.PeriodStart = periodStart;
                    member.PeriodEnd = periodEnd;
                    if (member.Status is MemberStatus.Active or MemberStatus.Lapsed)
                    {
                        member.Status = periodEnd >= DateTime.Today ? MemberStatus.Active : MemberStatus.Lapsed;
                    }
                }

                if (periodEnd >= DateTime.Today)
                {
                    member.DuesUnpaid = false;
                }

                member.UpdatedAt = DateTime.Now;
                created++;
            }
            catch (Exception ex)
            {
                errors.Add($"Row {rowNumber}: {ex.Message}");
            }
        }

        db.SaveChanges();
        var result = new ImportResult { Created = created, Updated = 0, Errors = errors };
        if (writeLog)
        {
            ActivityLogService.Record(_databasePath, "Imported payments", result.Summary);
        }

        return result;
    }

    private string BuildMemberCsv() => CsvHelper.Write(MemberHeaders, MemberRows());

    private string BuildPaymentCsv() => CsvHelper.Write(PaymentHeaders, PaymentRows());

    private List<IReadOnlyList<string>> MemberRows()
    {
        using var db = new MembershipDbContext(_databasePath);
        var members = db.Members.AsNoTracking().Include(m => m.Sponsor).Include(m => m.Payments)
            .OrderBy(m => m.LastName).ThenBy(m => m.FirstName).ToList();
        return members.Select(m => (IReadOnlyList<string>)new[]
        {
            m.LocalMemberNumber,
            m.FirstName,
            m.LastName,
            MembershipLabels.TypeName(m.Type),
            MembershipLabels.StatusName(m.Status),
            m.JoinDate.ToString("yyyy-MM-dd"),
            m.PeriodStart.ToString("yyyy-MM-dd"),
            m.PeriodEnd.ToString("yyyy-MM-dd"),
            m.NationalMemberNumber ?? "",
            m.StreetAddress ?? "",
            m.City ?? "",
            m.State ?? "",
            m.PostalCode ?? "",
            m.Phone ?? "",
            m.Email ?? "",
            m.DateOfBirth?.ToString("yyyy-MM-dd") ?? "",
            m.BranchOfService ?? "",
            m.Sponsor?.LocalMemberNumber ?? "",
            m.IsLifeMember ? "Yes" : "No",
            m.IsGrandfathered ? "Yes" : "No",
            m.IsLifeMember || MembershipRules.IsPaidThrough(m, DateTime.Today) ? "Yes" : "No",
            m.Notes ?? ""
        }).ToList();
    }

    private List<IReadOnlyList<string>> PaymentRows()
    {
        using var db = new MembershipDbContext(_databasePath);
        var payments = db.Payments.AsNoTracking().Include(p => p.Member)
            .OrderBy(p => p.PaymentDate).ThenBy(p => p.Id).ToList();
        return payments.Select(p => (IReadOnlyList<string>)new[]
        {
            p.Member?.LocalMemberNumber ?? "",
            p.PaymentDate.ToString("yyyy-MM-dd"),
            p.Amount.ToString("0.00", CultureInfo.InvariantCulture),
            MembershipLabels.MethodName(p.Method),
            p.PeriodStart.ToString("yyyy-MM-dd"),
            p.PeriodEnd.ToString("yyyy-MM-dd"),
            p.Notes ?? ""
        }).ToList();
    }

    private static bool HasSheet(string path, string sheetName)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        if (extension is not ".xlsx" and not ".xlsm")
        {
            return false;
        }

        using var workbook = new XLWorkbook(path);
        return workbook.Worksheets.Contains(sheetName);
    }

    private static List<Dictionary<string, string>> ReadRows(string path, string? preferredSheet = null)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        if (extension is ".xlsx" or ".xlsm")
        {
            using var workbook = new XLWorkbook(path);
            var sheet = !string.IsNullOrWhiteSpace(preferredSheet) && workbook.Worksheets.Contains(preferredSheet)
                ? workbook.Worksheet(preferredSheet)
                : workbook.Worksheets.First();
            var range = sheet.RangeUsed();
            if (range is null)
            {
                return new List<Dictionary<string, string>>();
            }

            var headers = range.FirstRow().Cells().Select(c => CsvHelper.NormalizeHeader(c.GetString())).ToList();
            var rows = new List<Dictionary<string, string>>();
            foreach (var excelRow in range.RowsUsed().Skip(1))
            {
                var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                for (var i = 0; i < headers.Count; i++)
                {
                    var cell = excelRow.Cell(i + 1);
                    row[headers[i]] = cell.DataType == XLDataType.DateTime
                        ? cell.GetDateTime().ToString("yyyy-MM-dd")
                        : cell.GetFormattedString().Trim();
                }

                if (row.Values.All(string.IsNullOrWhiteSpace))
                {
                    continue;
                }

                rows.Add(row);
            }

            return rows;
        }

        return CsvHelper.Read(File.ReadAllText(path));
    }

    private static void WriteExcel(string path, string sheetName, IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string>> rows)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(sheetName.Length > 31 ? sheetName[..31] : sheetName);
        for (var i = 0; i < headers.Count; i++)
        {
            sheet.Cell(1, i + 1).Value = headers[i];
            sheet.Cell(1, i + 1).Style.Font.Bold = true;
        }

        var rowIndex = 2;
        foreach (var row in rows)
        {
            for (var i = 0; i < row.Count; i++)
            {
                sheet.Cell(rowIndex, i + 1).Value = row[i];
            }

            rowIndex++;
        }

        sheet.Columns().AdjustToContents();
        workbook.SaveAs(path);
    }

    private static bool TryParseDate(string value, out DateTime date)
    {
        date = default;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        return DateTime.TryParse(value, CultureInfo.CurrentCulture, DateTimeStyles.None, out date) ||
               DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }

    private static string? EmptyToNull(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string NextNumber(MembershipDbContext db, IEnumerable<string> known)
    {
        var max = 0;
        foreach (var number in known.Concat(db.Members.Select(m => m.LocalMemberNumber)))
        {
            var digits = new string(number.Where(char.IsDigit).ToArray());
            if (int.TryParse(digits, out var value) && value > max)
            {
                max = value;
            }
        }

        return $"M-{max + 1:0000}";
    }
}
