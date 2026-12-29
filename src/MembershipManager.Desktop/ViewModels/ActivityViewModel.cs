using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MembershipManager.Data;
using MembershipManager.Services;

namespace MembershipManager.ViewModels;

public partial class ActivityViewModel : ObservableObject
{
    private readonly AppServices _services;
    private IReadOnlyList<ActivityRow> _all = Array.Empty<ActivityRow>();

    public ActivityViewModel(AppServices services)
    {
        _services = services;
        Load();
    }

    public ObservableCollection<ActivityRow> Rows { get; } = new();
    public string Subtitle => _services.CurrentUser?.IsCanteenManager == true
        ? "Who changed inventory records."
        : "Who signed in and who changed records.";

    [ObservableProperty] private string searchText = string.Empty;
    [ObservableProperty] private string statusMessage = string.Empty;

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    [RelayCommand]
    private void Refresh() => Load();

    private void Load()
    {
        var logs = _services.Activity.Recent()
            .Where(log => ActivityVisibility.VisibleTo(_services.CurrentUser, log))
            .ToList();

        _all = logs.Select(ActivityRow.From).ToList();
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        var query = SearchText.Trim();
        Rows.Clear();
        foreach (var row in _all)
        {
            if (query.Length == 0 || row.Matches(query))
            {
                Rows.Add(row);
            }
        }

        StatusMessage = Rows.Count == 1 ? "1 activity record." : $"{Rows.Count} activity records.";
    }
}

public sealed class ActivityRow
{
    public string When { get; init; } = string.Empty;
    public string Who { get; init; } = string.Empty;
    public string Username { get; init; } = string.Empty;
    public string Action { get; init; } = string.Empty;
    public string Details { get; init; } = string.Empty;

    public static ActivityRow From(MembershipManager.Data.ActivityLog log) => new()
    {
        When = log.OccurredAt.ToString("MMM d, yyyy h:mm tt"),
        Who = string.IsNullOrWhiteSpace(log.DisplayName) ? "Unknown" : log.DisplayName,
        Username = log.Username,
        Action = log.Action,
        Details = log.Details
    };

    public bool Matches(string query) =>
        When.Contains(query, StringComparison.OrdinalIgnoreCase)
        || Who.Contains(query, StringComparison.OrdinalIgnoreCase)
        || Username.Contains(query, StringComparison.OrdinalIgnoreCase)
        || Action.Contains(query, StringComparison.OrdinalIgnoreCase)
        || Details.Contains(query, StringComparison.OrdinalIgnoreCase);
}
