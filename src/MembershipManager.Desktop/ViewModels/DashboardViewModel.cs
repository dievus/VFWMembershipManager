using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MembershipManager.Services;

namespace MembershipManager.ViewModels;

public partial class DashboardViewModel : ObservableObject
{
    private readonly AppServices _services;

    public DashboardViewModel(AppServices services)
    {
        _services = services;
        Refresh();
    }

    [ObservableProperty] private int activeCount;
    [ObservableProperty] private int lapsedCount;
    [ObservableProperty] private int unpaidCount;
    [ObservableProperty] private int expiring30Count;
    [ObservableProperty] private int expiring60Count;
    [ObservableProperty] private int sponsorReviewCount;
    [ObservableProperty] private decimal newMembershipRevenue;
    [ObservableProperty] private decimal newMembershipRevenueThisYear;
    [ObservableProperty] private string newMembershipRevenueThisYearLabel = 0m.ToString("C");
    [ObservableProperty] private int newMembershipCount;
    [ObservableProperty] private bool ratesUnset;
    [ObservableProperty] private ObservableCollection<TypeCountRow> byType = new();
    [ObservableProperty] private ObservableCollection<MemberListItem> lapsed = new();
    [ObservableProperty] private ObservableCollection<MemberListItem> expiring = new();
    [ObservableProperty] private ObservableCollection<MemberListItem> sponsorReview = new();

    [RelayCommand]
    private void Refresh()
    {
        var summary = _services.Reports.GetDashboard();
        ActiveCount = summary.ActiveCount;
        LapsedCount = summary.LapsedCount;
        UnpaidCount = summary.UnpaidCount;
        Expiring30Count = summary.Expiring30Count;
        Expiring60Count = summary.Expiring60Count;
        SponsorReviewCount = summary.SponsorReviewCount;
        NewMembershipRevenue = summary.NewMembershipRevenue;
        NewMembershipRevenueThisYear = summary.NewMembershipRevenueThisYear;
        NewMembershipRevenueThisYearLabel = summary.NewMembershipRevenueThisYear.ToString("C");
        NewMembershipCount = summary.NewMembershipCount;
        RatesUnset = summary.RatesUnset;
        ByType = new ObservableCollection<TypeCountRow>(summary.ByType);
        Lapsed = new ObservableCollection<MemberListItem>(summary.Lapsed);
        Expiring = new ObservableCollection<MemberListItem>(summary.Expiring);
        SponsorReview = new ObservableCollection<MemberListItem>(summary.SponsorReview);
    }
}
