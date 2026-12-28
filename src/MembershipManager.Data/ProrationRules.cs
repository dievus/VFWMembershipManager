namespace MembershipManager.Data;

public enum ProrationChargeMode
{
    Half = 0,
    Percent = 1,
    FixedAmount = 2
}

public sealed record ProrationRules(
    bool Enabled,
    int CutoffMonth,
    int CutoffDay,
    ProrationChargeMode ChargeMode,
    decimal Percent,
    decimal FixedAmount,
    IReadOnlySet<MembershipType> Types)
{
    public const string EnabledKey = "ProrationEnabled";
    public const string CutoffMonthKey = "ProrationCutoffMonth";
    public const string CutoffDayKey = "ProrationCutoffDay";
    public const string ChargeModeKey = "ProrationChargeMode";
    public const string PercentKey = "ProrationPercent";
    public const string FixedAmountKey = "ProrationFixedAmount";
    public const string TypesKey = "ProrationTypes";

    public static ProrationRules Default { get; } = new(
        true,
        6,
        30,
        ProrationChargeMode.Half,
        50m,
        0m,
        new HashSet<MembershipType> { MembershipType.Associate, MembershipType.Social });

    public DateTime CutoffFor(int year)
    {
        var month = Math.Clamp(CutoffMonth, 1, 12);
        var day = Math.Clamp(CutoffDay, 1, DateTime.DaysInMonth(year, month));
        return new DateTime(year, month, day);
    }

    public bool AppliesTo(MembershipType type, DateTime paymentDate, int coverageYear)
    {
        if (!Enabled || !Types.Contains(type))
        {
            return false;
        }

        if (DuesCalculator.UsesCalendarYear(type) && coverageYear != paymentDate.Year)
        {
            return false;
        }

        return paymentDate.Date > CutoffFor(paymentDate.Year);
    }

    public decimal Charge(decimal annualAmount)
    {
        annualAmount = decimal.Round(annualAmount, 2, MidpointRounding.AwayFromZero);
        return ChargeMode switch
        {
            ProrationChargeMode.Percent => decimal.Round(annualAmount * Percent / 100m, 2, MidpointRounding.AwayFromZero),
            ProrationChargeMode.FixedAmount => decimal.Round(FixedAmount, 2, MidpointRounding.AwayFromZero),
            _ => decimal.Round(annualAmount / 2m, 2, MidpointRounding.AwayFromZero)
        };
    }

    public string DescribeCharge(decimal annualAmount, string typeName)
    {
        var charged = Charge(annualAmount);
        return ChargeMode switch
        {
            ProrationChargeMode.Percent =>
                $"{Percent:0.##}% of the {annualAmount:C} annual {typeName} dues ({charged:C})",
            ProrationChargeMode.FixedAmount =>
                $"Prorated {typeName} dues of {charged:C}",
            _ =>
                $"Half of the {annualAmount:C} annual {typeName} dues"
        };
    }

    public static ProrationRules FromStored(IReadOnlyDictionary<string, string> values)
    {
        var defaults = Default;
        var enabled = ReadBool(values, EnabledKey, defaults.Enabled);
        var month = ReadInt(values, CutoffMonthKey, defaults.CutoffMonth);
        var day = ReadInt(values, CutoffDayKey, defaults.CutoffDay);
        var mode = ReadMode(values, ChargeModeKey, defaults.ChargeMode);
        var percent = ReadDecimal(values, PercentKey, defaults.Percent);
        var fixedAmount = ReadDecimal(values, FixedAmountKey, defaults.FixedAmount);
        var types = ReadTypes(values, TypesKey, defaults.Types);
        return new ProrationRules(enabled, month, day, mode, percent, fixedAmount, types);
    }

    public IReadOnlyDictionary<string, string> ToStored() => new Dictionary<string, string>
    {
        [EnabledKey] = Enabled ? "true" : "false",
        [CutoffMonthKey] = CutoffMonth.ToString(),
        [CutoffDayKey] = CutoffDay.ToString(),
        [ChargeModeKey] = ChargeMode.ToString(),
        [PercentKey] = Percent.ToString("0.##"),
        [FixedAmountKey] = FixedAmount.ToString("0.00"),
        [TypesKey] = string.Join(",", Types.OrderBy(t => t).Select(t => t.ToString()))
    };

    public void Validate()
    {
        if (CutoffMonth is < 1 or > 12)
        {
            throw new InvalidOperationException("Choose a cutoff month.");
        }

        if (CutoffDay < 1 || CutoffDay > DateTime.DaysInMonth(2024, CutoffMonth))
        {
            throw new InvalidOperationException("Enter a valid cutoff day for that month.");
        }

        if (Percent is < 0 or > 100)
        {
            throw new InvalidOperationException("Enter a proration percent from 0 to 100.");
        }

        if (FixedAmount < 0)
        {
            throw new InvalidOperationException("The prorated amount cannot be negative.");
        }
    }

    private static bool ReadBool(IReadOnlyDictionary<string, string> values, string key, bool fallback) =>
        values.TryGetValue(key, out var raw) && bool.TryParse(raw, out var parsed) ? parsed : fallback;

    private static int ReadInt(IReadOnlyDictionary<string, string> values, string key, int fallback) =>
        values.TryGetValue(key, out var raw) && int.TryParse(raw, out var parsed) ? parsed : fallback;

    private static decimal ReadDecimal(IReadOnlyDictionary<string, string> values, string key, decimal fallback) =>
        values.TryGetValue(key, out var raw) && decimal.TryParse(raw, out var parsed) ? parsed : fallback;

    private static ProrationChargeMode ReadMode(IReadOnlyDictionary<string, string> values, string key, ProrationChargeMode fallback) =>
        values.TryGetValue(key, out var raw) && Enum.TryParse(raw, true, out ProrationChargeMode parsed) ? parsed : fallback;

    private static IReadOnlySet<MembershipType> ReadTypes(
        IReadOnlyDictionary<string, string> values,
        string key,
        IReadOnlySet<MembershipType> fallback)
    {
        if (!values.TryGetValue(key, out var raw))
        {
            return fallback;
        }

        if (string.IsNullOrWhiteSpace(raw))
        {
            return new HashSet<MembershipType>();
        }

        var types = new HashSet<MembershipType>();
        foreach (var part in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (MembershipLabels.TryParseType(part, out var type))
            {
                types.Add(type);
            }
        }

        return types;
    }
}
