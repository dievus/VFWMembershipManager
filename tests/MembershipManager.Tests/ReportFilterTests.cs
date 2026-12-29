using MembershipManager.Data;

namespace MembershipManager.Tests;

public class ReportFilterTests
{
    [Fact]
    public void FromLabels_parses_member_list_filters()
    {
        var filter = ReportFilter.FromLabels("Adams", "Social", "Active", "Unpaid");

        Assert.Equal("Adams", filter.Query);
        Assert.Equal(MembershipType.Social, filter.Type);
        Assert.Equal(MemberStatus.Active, filter.Status);
        Assert.False(filter.Paid);
    }

    [Fact]
    public void FromLabels_ignores_all_filters()
    {
        var filter = ReportFilter.FromLabels("  ", "All types", "All statuses", "All dues");

        Assert.Null(filter.Query);
        Assert.Null(filter.Type);
        Assert.Null(filter.Status);
        Assert.Null(filter.Paid);
    }

    [Fact]
    public void TitleSuffix_includes_paid_and_search()
    {
        var filter = ReportFilter.FromLabels("Cross", "VFW Post", "Active", "Paid");

        Assert.Equal(" — VFW Post — Active — Paid — Search: Cross", filter.TitleSuffix("roster"));
        Assert.Equal(" — VFW Post — Active — Search: Cross", filter.TitleSuffix("paid"));
    }
}
