using System.Globalization;
using System.Windows.Controls;
using System.Windows.Data;
using MembershipManager.Data;

namespace MembershipManager.Views;

public partial class ReportsView : UserControl
{
    public ReportsView()
    {
        InitializeComponent();
    }

    private void ReportsGrid_AutoGeneratingColumn(object? sender, DataGridAutoGeneratingColumnEventArgs e)
    {
        var header = e.Column.Header?.ToString();
        e.Column.Width = header switch
        {
            "Number" => 130,
            "First name" => 140,
            "Last name" => 160,
            "Date of birth" => 120,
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
        e.Column.MinWidth = e.Column.Width.DisplayValue;
        if (header is "Period end" or "Date of birth" && e.Column is DataGridTextColumn dateColumn)
        {
            dateColumn.Binding = new Binding(header)
            {
                Converter = PeriodEndDisplayConverter.Instance,
                TargetNullValue = string.Empty
            };
        }
    }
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
