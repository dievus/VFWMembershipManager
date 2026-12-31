using MembershipManager.Data;

namespace MembershipManager.Tests;

public class SponsorSearchTests
{
    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("   ", true)]
    [InlineData("jane", true)]
    [InlineData("S-123", true)]
    [InlineData("social", true)]
    [InlineData("nobody", false)]
    public void Matches_FindsNameNumberOrType(string? query, bool expected)
    {
        Assert.Equal(expected, SponsorSearch.Matches("S-123 — Jane Doe (Social, Active) — 2 left this year", query));
    }
}
