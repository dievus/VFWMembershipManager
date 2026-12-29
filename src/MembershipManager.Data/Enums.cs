namespace MembershipManager.Data;

public enum MembershipType
{
    VfwPost = 0,
    VfwAuxiliary = 1,
    Associate = 2,
    Social = 3
}

public enum MemberStatus
{
    Active = 0,
    Lapsed = 1,
    Deceased = 2,
    Transferred = 3
}

public enum PaymentMethod
{
    Cash = 0,
    Check = 1,
    Card = 2,
    Other = 3
}

public enum AccountRole
{
    Officer = 0,
    Staff = 1
}

public static class MembershipLabels
{
    public static string TypeName(MembershipType type) => type switch
    {
        MembershipType.VfwPost => "VFW Post",
        MembershipType.VfwAuxiliary => "VFW Auxiliary",
        MembershipType.Associate => "Associate",
        MembershipType.Social => "Social",
        _ => type.ToString()
    };

    public static string StatusName(MemberStatus status) => status switch
    {
        MemberStatus.Active => "Active",
        MemberStatus.Lapsed => "Lapsed",
        MemberStatus.Deceased => "Deceased",
        MemberStatus.Transferred => "Transferred",
        _ => status.ToString()
    };

    public static string MethodName(PaymentMethod method) => method switch
    {
        PaymentMethod.Cash => "Cash",
        PaymentMethod.Check => "Check",
        PaymentMethod.Card => "Card",
        PaymentMethod.Other => "Other",
        _ => method.ToString()
    };

    public static string RoleName(AccountRole role) => role switch
    {
        AccountRole.Staff => "Staff",
        _ => "Officer"
    };

    public static bool TryParseRole(string? value, out AccountRole role)
    {
        role = AccountRole.Officer;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        return Enum.TryParse(value.Trim(), true, out role);
    }

    public static bool TryParseType(string? value, out MembershipType type)
    {
        type = default;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var normalized = value.Trim().Replace("_", " ").Replace("-", " ");
        if (normalized.Equals("VFW Post", StringComparison.OrdinalIgnoreCase) ||
            normalized.Equals("VfwPost", StringComparison.OrdinalIgnoreCase) ||
            normalized.Equals("Post", StringComparison.OrdinalIgnoreCase))
        {
            type = MembershipType.VfwPost;
            return true;
        }

        if (normalized.Equals("VFW Auxiliary", StringComparison.OrdinalIgnoreCase) ||
            normalized.Equals("VfwAuxiliary", StringComparison.OrdinalIgnoreCase) ||
            normalized.Equals("Auxiliary", StringComparison.OrdinalIgnoreCase))
        {
            type = MembershipType.VfwAuxiliary;
            return true;
        }

        if (normalized.Equals("Associate", StringComparison.OrdinalIgnoreCase))
        {
            type = MembershipType.Associate;
            return true;
        }

        if (normalized.Equals("Social", StringComparison.OrdinalIgnoreCase))
        {
            type = MembershipType.Social;
            return true;
        }

        return Enum.TryParse(normalized, true, out type);
    }

    public static bool TryParseStatus(string? value, out MemberStatus status)
    {
        status = default;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        return Enum.TryParse(value.Trim(), true, out status);
    }

    public static bool TryParseMethod(string? value, out PaymentMethod method)
    {
        method = default;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        return Enum.TryParse(value.Trim(), true, out method);
    }
}
