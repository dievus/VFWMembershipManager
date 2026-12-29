using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MembershipManager.Data;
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
        if (ShowMembershipNav)
        {
            ShowDashboard();
        }
        else if (ShowInventoryNav)
        {
            ShowInventory();
        }
        else
        {
            ShowActivity();
        }
    }

    [ObservableProperty] private object? currentPage;
    [ObservableProperty] private string section = "Dashboard";
    [ObservableProperty] private string postName = string.Empty;
    [ObservableProperty] private string officerName = string.Empty;

    public bool ShowMembershipNav => _services.CurrentUser?.IsOfficer == true;
    public bool ShowInventoryNav =>
        _services.CurrentUser?.CanManageInventory == true &&
        _services.Plugins.IsEnabled(PluginRegistry.InventoryId);
    public bool ShowActivityNav => _services.CurrentUser?.CanUseDesktop == true;

    [RelayCommand]
    private void ShowDashboard()
    {
        if (!ShowMembershipNav)
        {
            return;
        }

        Section = "Dashboard";
        CurrentPage = new DashboardViewModel(_services);
    }

    [RelayCommand]
    private void ShowMembers()
    {
        if (!ShowMembershipNav)
        {
            return;
        }

        Section = "Members";
        CurrentPage = new MembersViewModel(_services);
    }

    [RelayCommand]
    private void ShowReports()
    {
        if (!ShowMembershipNav)
        {
            return;
        }

        Section = "Reports";
        CurrentPage = new ReportsViewModel(_services);
    }

    [RelayCommand]
    private void ShowImportExport()
    {
        if (!ShowMembershipNav)
        {
            return;
        }

        Section = "ImportExport";
        CurrentPage = new ImportExportViewModel(_services);
    }

    [RelayCommand]
    private void ShowInventory()
    {
        if (!ShowInventoryNav)
        {
            return;
        }

        Section = "Inventory";
        CurrentPage = new InventoryViewModel(_services);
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
        if (!ShowMembershipNav)
        {
            return;
        }

        Section = "Settings";
        CurrentPage = new SettingsViewModel(_services, RefreshHeader);
    }

    public void RefreshHeader()
    {
        PostName = _services.Settings.GetPostName();
        OfficerName = _services.CurrentUser?.DisplayName ?? "Officer";
        OnPropertyChanged(nameof(ShowMembershipNav));
        OnPropertyChanged(nameof(ShowInventoryNav));
        OnPropertyChanged(nameof(ShowActivityNav));
        if (Section == "Inventory" && !ShowInventoryNav)
        {
            if (ShowMembershipNav)
            {
                ShowDashboard();
            }
            else
            {
                ShowActivity();
            }
        }
    }
}
