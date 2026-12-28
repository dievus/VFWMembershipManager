using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MembershipManager.Data;
using MembershipManager.Services;

namespace MembershipManager.ViewModels;

public partial class MembersViewModel : ObservableObject
{
    private readonly AppServices _services;

    public MembersViewModel(AppServices services)
    {
        _services = services;
        TypeFilters = new[] { "All types" }.Concat(Enum.GetValues<MembershipType>().Select(MembershipLabels.TypeName)).ToList();
        StatusFilters = new[] { "All statuses" }.Concat(Enum.GetValues<MemberStatus>().Select(MembershipLabels.StatusName)).ToList();
        PaidFilters = new[] { "All dues", "Paid", "Unpaid" };
        Refresh();
    }

    public IReadOnlyList<string> TypeFilters { get; }
    public IReadOnlyList<string> StatusFilters { get; }
    public IReadOnlyList<string> PaidFilters { get; }
    public AppServices Services => _services;

    [ObservableProperty] private string searchText = string.Empty;
    [ObservableProperty] private string selectedType = "All types";
    [ObservableProperty] private string selectedStatus = "All statuses";
    [ObservableProperty] private string selectedPaid = "All dues";
    [ObservableProperty] private ObservableCollection<MemberListItem> members = new();
    [ObservableProperty] private MemberListItem? selectedMember;
    [ObservableProperty] private string statusMessage = string.Empty;

    partial void OnSearchTextChanged(string value) => Refresh();
    partial void OnSelectedTypeChanged(string value) => Refresh();
    partial void OnSelectedStatusChanged(string value) => Refresh();
    partial void OnSelectedPaidChanged(string value) => Refresh();

    [RelayCommand]
    public void Refresh()
    {
        MembershipType? type = null;
        if (MembershipLabels.TryParseType(SelectedType, out var parsedType) && SelectedType != "All types")
        {
            type = parsedType;
        }

        MemberStatus? status = null;
        if (MembershipLabels.TryParseStatus(SelectedStatus, out var parsedStatus) && SelectedStatus != "All statuses")
        {
            status = parsedStatus;
        }

        bool? paid = SelectedPaid switch
        {
            "Paid" => true,
            "Unpaid" => false,
            _ => null
        };

        var rows = _services.Members.Search(SearchText, type, status, paid);
        Members = new ObservableCollection<MemberListItem>(rows);
        StatusMessage = rows.Count == 0
            ? "No members match this search. Add a member from your paper records."
            : $"{rows.Count} member(s)";
    }

    public bool TryGetSelected(out MemberListItem member)
    {
        member = SelectedMember!;
        return SelectedMember is not null;
    }
}
