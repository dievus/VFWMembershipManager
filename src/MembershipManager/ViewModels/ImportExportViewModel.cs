using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MembershipManager.Services;
using Microsoft.Win32;

namespace MembershipManager.ViewModels;

public partial class ImportExportViewModel : ObservableObject
{
    private readonly AppServices _services;

    public ImportExportViewModel(AppServices services)
    {
        _services = services;
        DatabasePath = services.DatabasePath;
    }

    [ObservableProperty] private string databasePath = string.Empty;
    [ObservableProperty] private string statusMessage = "Import the workbook once. The Members sheet is loaded first, then the Payments sheet if it is present. Active members stay paid until the period ends, unless DuesPaid is No or the status is Lapsed, Deceased, or Transferred. Social members marked Grandfathered do not need a sponsor. Grandfathered status is removed after June 30 if the member has not renewed for that calendar year.";
    [ObservableProperty] private string errorDetails = string.Empty;

    [RelayCommand]
    private void ExportMembersCsv() => SaveExport("members.csv", "CSV file (*.csv)|*.csv", path => _services.ImportExport.ExportMembersCsv(path));

    [RelayCommand]
    private void ExportMembersExcel() => SaveExport("members.xlsx", "Excel workbook (*.xlsx)|*.xlsx", path => _services.ImportExport.ExportMembersExcel(path));

    [RelayCommand]
    private void ExportPaymentsCsv() => SaveExport("payments.csv", "CSV file (*.csv)|*.csv", path => _services.ImportExport.ExportPaymentsCsv(path));

    [RelayCommand]
    private void ExportPaymentsExcel() => SaveExport("payments.xlsx", "Excel workbook (*.xlsx)|*.xlsx", path => _services.ImportExport.ExportPaymentsExcel(path));

    [RelayCommand]
    private void MemberTemplateCsv() => SaveExport("member_template.csv", "CSV file (*.csv)|*.csv", path => _services.ImportExport.WriteMemberTemplate(path, false));

    [RelayCommand]
    private void MemberTemplateExcel() => SaveExport("member_template.xlsx", "Excel workbook (*.xlsx)|*.xlsx", path => _services.ImportExport.WriteMemberTemplate(path, true));

    [RelayCommand]
    private void PaymentTemplateCsv() => SaveExport("payment_template.csv", "CSV file (*.csv)|*.csv", path => _services.ImportExport.WritePaymentTemplate(path, false));

    [RelayCommand]
    private void PaymentTemplateExcel() => SaveExport("payment_template.xlsx", "Excel workbook (*.xlsx)|*.xlsx", path => _services.ImportExport.WritePaymentTemplate(path, true));

    [RelayCommand]
    private void ImportMembers() => Import("Import members", path => _services.ImportExport.ImportMembers(path));

    [RelayCommand]
    private void ImportPayments() => Import("Import payments", path => _services.ImportExport.ImportPayments(path));

    [RelayCommand]
    private void Backup()
    {
        var dialog = new SaveFileDialog
        {
            Filter = "SQLite database (*.db)|*.db",
            FileName = $"membership-backup-{DateTime.Today:yyyyMMdd}.db"
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            _services.Backup.Backup(dialog.FileName);
            StatusMessage = $"Backup saved to {dialog.FileName}";
            ErrorDetails = string.Empty;
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
    }

    [RelayCommand]
    private void Restore()
    {
        var confirm = System.Windows.MessageBox.Show(
            "Restoring a backup replaces the current membership database on this computer. Continue?",
            "Restore backup",
            System.Windows.MessageBoxButton.YesNo,
            System.Windows.MessageBoxImage.Warning);
        if (confirm != System.Windows.MessageBoxResult.Yes)
        {
            return;
        }

        var dialog = new OpenFileDialog { Filter = "SQLite database (*.db)|*.db|All files (*.*)|*.*" };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            _services.Backup.Restore(dialog.FileName);
            StatusMessage = "Backup restored. Open Dashboard or Members to review the records.";
            ErrorDetails = string.Empty;
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
    }

    private void SaveExport(string fileName, string filter, Action<string> export)
    {
        var dialog = new SaveFileDialog { FileName = fileName, Filter = filter };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            export(dialog.FileName);
            StatusMessage = $"Saved {dialog.FileName}";
            ErrorDetails = string.Empty;
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
    }

    private void Import(string title, Func<string, ImportResult> import)
    {
        var dialog = new OpenFileDialog
        {
            Title = title,
            Filter = "Spreadsheet files (*.csv;*.xlsx)|*.csv;*.xlsx|CSV files (*.csv)|*.csv|Excel files (*.xlsx)|*.xlsx"
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            var result = import(dialog.FileName);
            StatusMessage = result.Summary;
            ErrorDetails = result.Errors.Count == 0 ? string.Empty : string.Join(Environment.NewLine, result.Errors);
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
    }
}
