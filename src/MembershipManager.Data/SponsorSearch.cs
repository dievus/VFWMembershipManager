namespace MembershipManager.Data;

public static class SponsorSearch
{
    public static bool Matches(string? label, string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return true;
        }

        return (label ?? string.Empty).Contains(query.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}
