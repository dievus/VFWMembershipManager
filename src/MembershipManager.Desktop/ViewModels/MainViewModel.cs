using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MembershipManager.Data;
using MembershipManager.Plugins;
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
        RefreshPlugins();
        if (ShowMembershipNav)
        {
            ShowDashboard();
        }
        else if (PluginNavItems.Count > 0)
        {
            ShowPlugin(PluginNavItems[0].Id);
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
    public string VersionLabel { get; } = "Version " + UpdateCatalog.CurrentVersion.ToString(3);
    public ObservableCollection<PluginNavItem> PluginNavItems { get; } = new();

    public bool ShowMembershipNav => _services.CurrentUser?.IsOfficer == true;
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
    private void ShowPlugin(string pluginId)
    {
        var plugin = PluginCatalog.Find(pluginId);
        if (plugin is null || !_services.Plugins.IsEnabled(plugin.Definition.Id) || !plugin.Definition.CanAccess(_services.CurrentUser))
        {
            return;
        }

        Section = plugin.Definition.Id;
        CurrentPage = plugin.CreatePage(_services);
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
        OnPropertyChanged(nameof(ShowActivityNav));
        RefreshPlugins();
        if (PluginCatalog.Find(Section) is not null && PluginNavItems.All(item => item.Id != Section))
        {
            if (ShowMembershipNav)
            {
                ShowDashboard();
            }
            else if (PluginNavItems.Count > 0)
            {
                ShowPlugin(PluginNavItems[0].Id);
            }
            else
            {
                ShowActivity();
            }
        }
    }

    private void RefreshPlugins()
    {
        PluginNavItems.Clear();
        foreach (var plugin in _services.Plugins.ListFor(_services.CurrentUser))
        {
            var id = plugin.Id;
            PluginNavItems.Add(new PluginNavItem
            {
                Id = id,
                NavLabel = plugin.NavLabel,
                ShowCommand = new RelayCommand(() => ShowPlugin(id))
            });
        }
    }
}

public sealed class PluginNavItem
{
    public string Id { get; init; } = string.Empty;
    public string NavLabel { get; init; } = string.Empty;
    public IRelayCommand ShowCommand { get; init; } = null!;
    public string AutomationId => "Nav" + Id;
}
