namespace MembershipManager.Data;

public sealed class SponsorshipRules
{
    public const string UnlimitedValue = "unlimited";

    private readonly Dictionary<MembershipType, int?> _limits;

    public SponsorshipRules(IReadOnlyDictionary<MembershipType, int?> limits)
    {
        _limits = Enum.GetValues<MembershipType>().ToDictionary(
            type => type,
            type => limits.TryGetValue(type, out var value) ? value : null);
    }

    public static SponsorshipRules Defaults { get; } = new(
        Enum.GetValues<MembershipType>().ToDictionary(type => type, _ => (int?)null));

    public int? LimitFor(MembershipType type) => _limits[type];

    public bool Allows(MembershipType type) => LimitFor(type) is null or > 0;

    public int? Remaining(MembershipType type, int usedThisYear)
    {
        var limit = LimitFor(type);
        if (limit is null)
        {
            return null;
        }

        return Math.Max(limit.Value - usedThisYear, 0);
    }

    public bool HasSlots(MembershipType type, int usedThisYear)
    {
        var remaining = Remaining(type, usedThisYear);
        return Allows(type) && (remaining is null || remaining > 0);
    }

    public static string KeyFor(MembershipType type) => $"Sponsorship.{type}";

    public static SponsorshipRules FromStored(IReadOnlyDictionary<string, string> values)
    {
        var limits = new Dictionary<MembershipType, int?>();
        foreach (var type in Enum.GetValues<MembershipType>())
        {
            limits[type] = ParseLimit(values.TryGetValue(KeyFor(type), out var raw) ? raw : null);
        }

        return new SponsorshipRules(limits);
    }

    public IReadOnlyDictionary<string, string> ToStored() =>
        Enum.GetValues<MembershipType>().ToDictionary(
            KeyFor,
            type => LimitFor(type) is int limit ? limit.ToString() : UnlimitedValue);

    public void Validate()
    {
        foreach (var type in Enum.GetValues<MembershipType>())
        {
            if (LimitFor(type) is int limit && limit < 0)
            {
                throw new InvalidOperationException("Sponsorship limits cannot be negative. Use 0 if that membership type cannot sponsor.");
            }
        }
    }

    public static int? ParseLimit(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw) ||
            raw.Equals(UnlimitedValue, StringComparison.OrdinalIgnoreCase) ||
            raw.Equals("none", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (!int.TryParse(raw.Trim(), out var limit) || limit < 0)
        {
            throw new InvalidOperationException("Enter a whole number of new Social members, 0 if that type cannot sponsor, or leave the box blank for no yearly limit.");
        }

        return limit;
    }

    public static string FormatLimit(int? limit) => limit is int value ? value.ToString() : string.Empty;
}
