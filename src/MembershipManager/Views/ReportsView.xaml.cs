using System.Windows.Controls;

namespace MembershipManager.Views;

public partial class ReportsView : UserControl
{
    public ReportsView()
    {
        InitializeComponent();
    }

    private void ReportsGrid_AutoGeneratingColumn(object? sender, DataGridAutoGeneratingColumnEventArgs e)
    {
        e.Column.Width = e.Column.Header?.ToString() switch
        {
            "Number" => 130,
            "Name" => 200,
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
    }
}
