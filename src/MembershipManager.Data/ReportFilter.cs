namespace MembershipManager.Data;

public sealed class ReportFilter
{
    public string? Query { get; init; }
    public MembershipType? Type { get; init; }
    public MemberStatus? Status { get; init; }
    public bool? Paid { get; init; }

    public static ReportFilter FromLabels(string? query, string? type, string? status, string? paid)
    {
        MembershipType? parsedType = MembershipLabels.TryParseType(type, out var membershipType) &&
            !string.IsNullOrWhiteSpace(type) &&
            !type.Equals("All types", StringComparison.OrdinalIgnoreCase)
            ? membershipType
            : null;
        MemberStatus? parsedStatus = MembershipLabels.TryParseStatus(status, out var memberStatus) &&
            !string.IsNullOrWhiteSpace(status) &&
            !status.Equals("All statuses", StringComparison.OrdinalIgnoreCase)
            ? memberStatus
            : null;
        bool? parsedPaid = paid switch
        {
            "Paid" or "true" => true,
            "Unpaid" or "false" => false,
            _ => null
        };

        return new ReportFilter
        {
            Query = string.IsNullOrWhiteSpace(query) ? null : query.Trim(),
            Type = parsedType,
            Status = parsedStatus,
            Paid = parsedPaid
        };
    }

    public string TitleSuffix(string reportKey)
    {
        var parts = new List<string>();
        if (Type is not null)
        {
            parts.Add(MembershipLabels.TypeName(Type.Value));
        }

        if (Status is not null)
        {
            parts.Add(MembershipLabels.StatusName(Status.Value));
        }

        if (Paid is true && reportKey is not "paid")
        {
            parts.Add("Paid");
        }

        if (Paid is false && reportKey is not "unpaid")
        {
            parts.Add("Unpaid");
        }

        if (!string.IsNullOrWhiteSpace(Query))
        {
            parts.Add($"Search: {Query}");
        }

        return parts.Count == 0 ? string.Empty : " — " + string.Join(" — ", parts);
    }
}
