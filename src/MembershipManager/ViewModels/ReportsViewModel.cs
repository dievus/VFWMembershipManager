using System.Collections.ObjectModel;
using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MembershipManager.Data;
using MembershipManager.Services;
using Microsoft.Win32;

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
            new OptionItem<string>("paid", "Paid dues"),
            new OptionItem<string>("unpaid", "Unpaid dues"),
            new OptionItem<string>("expiring", "Expiring within 60 days")
        };
        TypeFilters = new[] { "All types" }.Concat(Enum.GetValues<MembershipType>().Select(MembershipLabels.TypeName)).ToList();
        StatusFilters = new[] { "All statuses" }.Concat(Enum.GetValues<MemberStatus>().Select(MembershipLabels.StatusName)).ToList();
        PaidFilters = new[] { "All dues", "Paid", "Unpaid" };
        SelectedReport = ReportOptions[0];
        SelectedType = TypeFilters[0];
        SelectedStatus = StatusFilters[0];
        SelectedPaid = PaidFilters[0];
        Load();
    }

    public IReadOnlyList<OptionItem<string>> ReportOptions { get; }
    public IReadOnlyList<string> TypeFilters { get; }
    public IReadOnlyList<string> StatusFilters { get; }
    public IReadOnlyList<string> PaidFilters { get; }

    [ObservableProperty] private OptionItem<string> selectedReport = null!;
    [ObservableProperty] private string searchText = string.Empty;
    [ObservableProperty] private string selectedType = "All types";
    [ObservableProperty] private string selectedStatus = "All statuses";
    [ObservableProperty] private string selectedPaid = "All dues";
    [ObservableProperty] private string title = string.Empty;
    [ObservableProperty] private DataView? rows;
    [ObservableProperty] private string statusMessage = string.Empty;

    partial void OnSelectedReportChanged(OptionItem<string> value) => Load();
    partial void OnSearchTextChanged(string value) => Load();
    partial void OnSelectedTypeChanged(string value) => Load();
    partial void OnSelectedStatusChanged(string value) => Load();
    partial void OnSelectedPaidChanged(string value) => Load();

    [RelayCommand]
    private void Load()
    {
        _table = _services.Reports.Build(
            SelectedReport.Value,
            ReportFilter.FromLabels(SearchText, SelectedType, SelectedStatus, SelectedPaid));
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
    private void ExportCsv() => Export(false);

    [RelayCommand]
    private void ExportExcel() => Export(true);

    [RelayCommand]
    private void Print()
    {
        var document = new FlowDocument
        {
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
            FontSize = 12,
            PagePadding = new Thickness(40)
        };
        document.Blocks.Add(new Paragraph(new Run(_table.Title)) { FontSize = 18, FontWeight = FontWeights.SemiBold });
        document.Blocks.Add(new Paragraph(new Run($"Printed {DateTime.Now:MMM d, yyyy h:mm tt}")));

        var table = new Table { CellSpacing = 0 };
        foreach (var _ in _table.Columns)
        {
            table.Columns.Add(new TableColumn());
        }

        var group = new TableRowGroup();
        var header = new TableRow();
        foreach (var column in _table.Columns)
        {
            header.Cells.Add(new TableCell(new Paragraph(new Run(column))) { FontWeight = FontWeights.SemiBold, Padding = new Thickness(4) });
        }

        group.Rows.Add(header);
        foreach (var row in _table.Rows)
        {
            var tableRow = new TableRow();
            foreach (var cell in row)
            {
                tableRow.Cells.Add(new TableCell(new Paragraph(new Run(cell))) { Padding = new Thickness(4) });
            }

            group.Rows.Add(tableRow);
        }

        table.RowGroups.Add(group);
        document.Blocks.Add(table);

        var dialog = new PrintDialog();
        if (dialog.ShowDialog() == true)
        {
            document.PageWidth = dialog.PrintableAreaWidth;
            dialog.PrintDocument(((IDocumentPaginatorSource)document).DocumentPaginator, _table.Title);
        }
    }

    private static Type ColumnType(string column) => column switch
    {
        "Period end" or "Date of birth" => typeof(DateTime),
        "Days left" or "Active" or "Lapsed" or "Deceased" or "Transferred" or "Total" => typeof(int),
        _ => typeof(string)
    };

    private static object CellValue(string column, string cell)
    {
        if (column is "Period end" or "Date of birth")
        {
            if (DateTime.TryParse(cell, out var date))
            {
                return date.Date;
            }

            return column == "Period end" && cell == "Life" ? MembershipManager.Data.MembershipRules.LifePeriodEnd : DBNull.Value;
        }

        if (ColumnType(column) == typeof(int) && int.TryParse(cell, out var number))
        {
            return number;
        }

        return cell;
    }

    private void Export(bool excel)
    {
        var dialog = new SaveFileDialog
        {
            Filter = excel ? "Excel workbook (*.xlsx)|*.xlsx" : "CSV file (*.csv)|*.csv",
            FileName = $"{_table.Title.Replace(' ', '_')}.{(excel ? "xlsx" : "csv")}"
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        _services.ImportExport.ExportReport(dialog.FileName, _table, excel);
        StatusMessage = $"Exported {_table.Rows.Count} row(s).";
    }
}
