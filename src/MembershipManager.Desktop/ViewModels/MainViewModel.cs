using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MembershipManager.Services;

namespace MembershipManager.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly AppServices _services;

    public MainViewModel(AppServices services)
    {
        _services = services;
        PostName = services.Settings.GetPostName();
        OfficerName = services.CurrentUser?.DisplayName ?? "Officer";
        ShowDashboard();
    }

    [ObservableProperty] private object? currentPage;
    [ObservableProperty] private string section = "Dashboard";
    [ObservableProperty] private string postName = string.Empty;
    [ObservableProperty] private string officerName = string.Empty;

    [RelayCommand]
    private void ShowDashboard()
    {
        Section = "Dashboard";
        CurrentPage = new DashboardViewModel(_services);
    }

    [RelayCommand]
    private void ShowMembers()
    {
        Section = "Members";
        CurrentPage = new MembersViewModel(_services);
    }

    [RelayCommand]
    private void ShowReports()
    {
        Section = "Reports";
        CurrentPage = new ReportsViewModel(_services);
    }

    [RelayCommand]
    private void ShowImportExport()
    {
        Section = "ImportExport";
        CurrentPage = new ImportExportViewModel(_services);
    }

    [RelayCommand]
    private void ShowActivity()
    {
        Section = "Activity";
        CurrentPage = new ActivityViewModel(_services);
    }

    [RelayCommand]
    private void ShowSettings()
    {
        Section = "Settings";
        CurrentPage = new SettingsViewModel(_services, RefreshHeader);
    }

    public void RefreshHeader()
    {
        PostName = _services.Settings.GetPostName();
        OfficerName = _services.CurrentUser?.DisplayName ?? "Officer";
    }
}
