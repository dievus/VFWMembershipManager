using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MembershipManager.Services;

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
    private Task ExportMembersCsv() => SaveExportAsync("members.csv", "CSV file", "csv", path => _services.ImportExport.ExportMembersCsv(path));

    [RelayCommand]
    private Task ExportMembersExcel() => SaveExportAsync("members.xlsx", "Excel workbook", "xlsx", path => _services.ImportExport.ExportMembersExcel(path));

    [RelayCommand]
    private Task ExportPaymentsCsv() => SaveExportAsync("payments.csv", "CSV file", "csv", path => _services.ImportExport.ExportPaymentsCsv(path));

    [RelayCommand]
    private Task ExportPaymentsExcel() => SaveExportAsync("payments.xlsx", "Excel workbook", "xlsx", path => _services.ImportExport.ExportPaymentsExcel(path));

    [RelayCommand]
    private Task MemberTemplateCsv() => SaveExportAsync("member_template.csv", "CSV file", "csv", path => _services.ImportExport.WriteMemberTemplate(path, false));

    [RelayCommand]
    private Task MemberTemplateExcel() => SaveExportAsync("member_template.xlsx", "Excel workbook", "xlsx", path => _services.ImportExport.WriteMemberTemplate(path, true));

    [RelayCommand]
    private Task PaymentTemplateCsv() => SaveExportAsync("payment_template.csv", "CSV file", "csv", path => _services.ImportExport.WritePaymentTemplate(path, false));

    [RelayCommand]
    private Task PaymentTemplateExcel() => SaveExportAsync("payment_template.xlsx", "Excel workbook", "xlsx", path => _services.ImportExport.WritePaymentTemplate(path, true));

    [RelayCommand]
    private Task ImportMembers() => ImportAsync("Import members", path => _services.ImportExport.ImportMembers(path));

    [RelayCommand]
    private Task ImportPayments() => ImportAsync("Import payments", path => _services.ImportExport.ImportPayments(path));

    [RelayCommand]
    private async Task Backup()
    {
        var path = await AppDialogs.SaveFileAsync($"membership-backup-{DateTime.Today:yyyyMMdd}.db", "SQLite database", "db");
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        try
        {
            _services.Backup.Backup(path);
            StatusMessage = $"Backup saved to {path}";
            ErrorDetails = string.Empty;
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
    }

    [RelayCommand]
    private async Task Restore()
    {
        var confirm = await AppDialogs.ConfirmAsync(
            "Restoring a backup replaces the current membership database on this computer. Continue?",
            "Restore backup");
        if (!confirm)
        {
            return;
        }

        var files = await AppDialogs.OpenFilesAsync("Restore backup", false, ("SQLite database", ["db"]), ("All files", ["*"]));
        if (files.Count == 0)
        {
            return;
        }

        try
        {
            _services.Backup.Restore(files[0]);
            StatusMessage = "Backup restored. Open Dashboard or Members to review the records.";
            ErrorDetails = string.Empty;
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
    }

    private async Task SaveExportAsync(string fileName, string filterName, string extension, Action<string> export)
    {
        var path = await AppDialogs.SaveFileAsync(fileName, filterName, extension);
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        try
        {
            export(path);
            StatusMessage = $"Saved {path}";
            ErrorDetails = string.Empty;
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
    }

    private async Task ImportAsync(string title, Func<string, ImportResult> import)
    {
        var files = await AppDialogs.OpenFilesAsync(
            title,
            false,
            ("Spreadsheet files", ["csv", "xlsx"]),
            ("CSV files", ["csv"]),
            ("Excel files", ["xlsx"]));
        if (files.Count == 0)
        {
            return;
        }

        try
        {
            var result = import(files[0]);
            StatusMessage = result.Summary;
            ErrorDetails = result.Errors.Count == 0 ? string.Empty : string.Join(Environment.NewLine, result.Errors);
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
    }
}
