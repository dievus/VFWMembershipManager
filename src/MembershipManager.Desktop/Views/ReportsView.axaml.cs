using Avalonia.Controls;
using Avalonia.Data;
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
                    if (args.PropertyName is nameof(ReportsViewModel.Rows) or nameof(ReportsViewModel.Columns))
                    {
                        RebuildColumns(viewModel.Columns);
                    }
                };
                RebuildColumns(viewModel.Columns);
            }
        };
    }

    private void RebuildColumns(IReadOnlyList<string> columns)
    {
        ReportsGrid.Columns.Clear();
        foreach (var column in columns)
        {
            var width = ColumnWidth(column);
            var textColumn = new DataGridTextColumn
            {
                Header = column,
                Width = new DataGridLength(width),
                MinWidth = width,
                Binding = new Binding(BindingPath(column)),
                SortMemberPath = column == "Period end" ? "PeriodEnd" : column == "Date of birth" ? "DateOfBirth" : BindingPath(column)
            };
            ReportsGrid.Columns.Add(textColumn);
        }
    }

    private static string BindingPath(string column) => column switch
    {
        "Number" => "Number",
        "First name" => "FirstName",
        "Last name" => "LastName",
        "Date of birth" => "DateOfBirthLabel",
        "Type" => "Type",
        "Status" => "Status",
        "Paid" => "Paid",
        "Period end" => "PeriodEndLabel",
        "Days left" => "DaysLeft",
        "Phone" => "Phone",
        "Email" => "Email",
        "Active" => "Active",
        "Lapsed" => "Lapsed",
        "Deceased" => "Deceased",
        "Transferred" => "Transferred",
        "Total" => "Total",
        _ => column
    };

    private static double ColumnWidth(string header) => header switch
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
}
