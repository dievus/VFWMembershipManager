using MembershipManager.Data;

namespace MembershipManager.Tests;

public class ContactRulesTests
{
    [Theory]
    [InlineData("4197349981", "(419) 734-9981")]
    [InlineData("(419)7349981", "(419) 734-9981")]
    [InlineData("(419) 360-6996", "(419) 360-6996")]
    [InlineData("1-419-734-9981", "(419) 734-9981")]
    [InlineData("419", "(419")]
    [InlineData("419734", "(419) 734")]
    [InlineData("", "")]
    public void FormatPhoneInput_UsesOneStandardBlock(string input, string expected)
    {
        Assert.Equal(expected, ContactRules.FormatPhoneInput(input));
    }

    [Fact]
    public void TryNormalizePhone_AcceptsBlankAndTenDigitNumbers()
    {
        Assert.True(ContactRules.TryNormalizePhone("  ", out var blank, out _));
        Assert.Null(blank);
        Assert.True(ContactRules.TryNormalizePhone("419.734.9981", out var formatted, out _));
        Assert.Equal("(419) 734-9981", formatted);
    }

    [Fact]
    public void TryNormalizePhone_RejectsIncompleteNumbers()
    {
        Assert.False(ContactRules.TryNormalizePhone("(419)388029", out _, out var error));
        Assert.Contains("10-digit", error);
    }

    [Fact]
    public void TryNormalizeEmail_TrimsAndRejectsInvalidAddresses()
    {
        Assert.True(ContactRules.TryNormalizeEmail("  Pat.Lee@example.com ", out var email, out _));
        Assert.Equal("Pat.Lee@example.com", email);
        Assert.False(ContactRules.TryNormalizeEmail("not-an-email", out _, out var error));
        Assert.Contains("valid email", error);
    }

    [Fact]
    public void PhoneMatches_FindsFormattedNumbersFromDigits()
    {
        Assert.True(ContactRules.PhoneMatches("(419) 734-9981", "7349981"));
        Assert.True(ContactRules.PhoneMatches("(419) 734-9981", "(419) 734"));
    }
}
