using System.Text;
using System.Text.RegularExpressions;

namespace MembershipManager.Data;

public static class ContactRules
{
    public const string PhoneFormatHint = "(555) 111-2222";
    public const int FormattedPhoneLength = 14;

    private static readonly Regex EmailPattern = new(
        @"^[^@\s]+@[^@\s]+\.[^@\s]+$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static string Digits(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(value.Length);
        foreach (var ch in value)
        {
            if (char.IsDigit(ch))
            {
                builder.Append(ch);
            }
        }

        return builder.ToString();
    }

    public static string FormatPhoneInput(string? value)
    {
        var digits = NationalDigits(Digits(value), trimToTen: true);
        if (digits.Length == 0)
        {
            return string.Empty;
        }

        if (digits.Length <= 3)
        {
            return "(" + digits;
        }

        if (digits.Length <= 6)
        {
            return $"({digits[..3]}) {digits[3..]}";
        }

        return $"({digits[..3]}) {digits[3..6]}-{digits[6..]}";
    }

    public static bool TryNormalizePhone(string? value, out string? normalized, out string? error)
    {
        normalized = null;
        error = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        var digits = NationalDigits(Digits(value), trimToTen: false);
        if (digits.Length != 10)
        {
            error = $"Enter a 10-digit phone number as {PhoneFormatHint}, or leave phone blank.";
            return false;
        }

        normalized = $"({digits[..3]}) {digits[3..6]}-{digits[6..]}";
        return true;
    }

    public static string? NormalizePhoneOrKeep(string? value)
    {
        return TryNormalizePhone(value, out var normalized, out _) ? normalized : NullIfBlank(value);
    }

    public static bool TryNormalizeEmail(string? value, out string? normalized, out string? error)
    {
        normalized = null;
        error = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        var trimmed = value.Trim();
        if (!EmailPattern.IsMatch(trimmed))
        {
            error = "Enter a valid email address, or leave email blank.";
            return false;
        }

        normalized = trimmed;
        return true;
    }

    public static string? NormalizeEmailOrKeep(string? value)
    {
        return TryNormalizeEmail(value, out var normalized, out _) ? normalized : NullIfBlank(value);
    }

    public static bool PhoneMatches(string? phone, string query)
    {
        if (string.IsNullOrWhiteSpace(phone) || string.IsNullOrWhiteSpace(query))
        {
            return false;
        }

        if (phone.Contains(query, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var queryDigits = Digits(query);
        return queryDigits.Length >= 3 && Digits(phone).Contains(queryDigits, StringComparison.Ordinal);
    }

    private static string NationalDigits(string digits, bool trimToTen)
    {
        if (digits.Length == 11 && digits[0] == '1')
        {
            digits = digits[1..];
        }
        else if (trimToTen && digits.Length > 11 && digits[0] == '1')
        {
            digits = digits[1..];
        }

        if (trimToTen && digits.Length > 10)
        {
            digits = digits[..10];
        }

        return digits;
    }

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
