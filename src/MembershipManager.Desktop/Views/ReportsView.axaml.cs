using System.Data;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Data.Converters;
using MembershipManager.Data;
using MembershipManager.ViewModels;

namespace MembershipManager.Views;

public partial class ReportsView : UserControl
{
    public ReportsView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is ReportsViewModel viewModel)
            {
                viewModel.PropertyChanged += (_, args) =>
                {
                    if (args.PropertyName == nameof(ReportsViewModel.Rows))
                    {
                        RebuildColumns(viewModel.Rows);
                    }
                };
                RebuildColumns(viewModel.Rows);
            }
        };
    }

    private void RebuildColumns(DataView? rows)
    {
        ReportsGrid.Columns.Clear();
        if (rows?.Table is null)
        {
            return;
        }

        foreach (DataColumn column in rows.Table.Columns)
        {
            var width = ColumnWidth(column.ColumnName);
            var textColumn = new DataGridTextColumn
            {
                Header = column.ColumnName,
                Width = new DataGridLength(width),
                MinWidth = width,
                Binding = new Binding($"[{column.ColumnName}]")
                {
                    Converter = column.ColumnName == "Period end" ? PeriodEndDisplayConverter.Instance : null,
                    TargetNullValue = string.Empty
                }
            };
            ReportsGrid.Columns.Add(textColumn);
        }
    }

    private static double ColumnWidth(string header) => header switch
    {
        "Number" => 130,
        "First name" => 140,
        "Last name" => 160,
        "Type" => 190,
        "Status" => 90,
        "Paid" => 80,
        "Period end" => 120,
        "Days left" => 90,
        "Phone" => 140,
        "Email" => 220,
        "Active" or "Lapsed" or "Deceased" or "Transferred" or "Total" => 100,
        _ => 140
    };
}

file sealed class PeriodEndDisplayConverter : IValueConverter
{
    public static PeriodEndDisplayConverter Instance { get; } = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is DateTime date)
        {
            return date.Date == MembershipRules.LifePeriodEnd.Date ? "Life" : date.ToString("MMM d, yyyy");
        }

        return value?.ToString() ?? string.Empty;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
