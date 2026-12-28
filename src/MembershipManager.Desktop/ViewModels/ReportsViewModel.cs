using System.Collections.ObjectModel;
using System.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MembershipManager.Services;

namespace MembershipManager.ViewModels;

public partial class ReportsViewModel : ObservableObject
{
    private readonly AppServices _services;
    private ReportTable _table = new();

    public ReportsViewModel(AppServices services)
    {
        _services = services;
        ReportOptions = new[]
        {
            new OptionItem<string>("roster", "Member roster"),
            new OptionItem<string>("counts", "Counts by type and status"),
            new OptionItem<string>("unpaid", "Unpaid dues"),
            new OptionItem<string>("expiring", "Expiring within 60 days")
        };
        SelectedReport = ReportOptions[0];
        Load();
    }

    public IReadOnlyList<OptionItem<string>> ReportOptions { get; }

    [ObservableProperty] private OptionItem<string> selectedReport = null!;
    [ObservableProperty] private string title = string.Empty;
    [ObservableProperty] private DataView? rows;
    [ObservableProperty] private string statusMessage = string.Empty;

    partial void OnSelectedReportChanged(OptionItem<string> value) => Load();

    [RelayCommand]
    private void Load()
    {
        _table = _services.Reports.Build(SelectedReport.Value);
        Title = _table.Title;
        var table = new DataTable();
        foreach (var column in _table.Columns)
        {
            table.Columns.Add(column, ColumnType(column));
        }

        foreach (var row in _table.Rows)
        {
            table.Rows.Add(row.Select((cell, index) => CellValue(_table.Columns[index], cell)).ToArray());
        }

        Rows = table.DefaultView;
        StatusMessage = $"{_table.Rows.Count} row(s)";
    }

    [RelayCommand]
    private async Task ExportCsv() => await ExportAsync(false);

    [RelayCommand]
    private async Task ExportExcel() => await ExportAsync(true);

    [RelayCommand]
    private void Print()
    {
        try
        {
            ReportPrintService.Print(_table);
            StatusMessage = $"Sent {_table.Rows.Count} row(s) to print.";
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
    }

    private static Type ColumnType(string column) => column switch
    {
        "Period end" => typeof(DateTime),
        "Days left" or "Active" or "Lapsed" or "Deceased" or "Transferred" or "Total" => typeof(int),
        _ => typeof(string)
    };

    private static object CellValue(string column, string cell)
    {
        if (column == "Period end")
        {
            if (DateTime.TryParse(cell, out var date))
            {
                return date.Date;
            }

            return cell == "Life" ? MembershipManager.Data.MembershipRules.LifePeriodEnd : DBNull.Value;
        }

        if (ColumnType(column) == typeof(int) && int.TryParse(cell, out var number))
        {
            return number;
        }

        return cell;
    }

    private async Task ExportAsync(bool excel)
    {
        var path = await AppDialogs.SaveFileAsync(
            $"{_table.Title.Replace(' ', '_')}.{(excel ? "xlsx" : "csv")}",
            excel ? "Excel workbook" : "CSV file",
            excel ? "xlsx" : "csv");
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        _services.ImportExport.ExportReport(path, _table, excel);
        StatusMessage = $"Exported {_table.Rows.Count} row(s).";
    }
}
