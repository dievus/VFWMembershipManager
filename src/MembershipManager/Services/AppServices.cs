using MembershipManager.Data;
using MembershipManager.Web;

namespace MembershipManager.Services;

public sealed class AppServices
{
    public AppServices(string databasePath)
    {
        DatabasePath = databasePath;
        Auth = new AuthService(databasePath);
        Settings = new SettingsService(databasePath);
        Members = new MemberService(databasePath);
        Applications = new ApplicationDocumentService(databasePath);
        Payments = new PaymentService(databasePath);
        Reports = new ReportService(databasePath);
        ImportExport = new ImportExportService(databasePath);
        Backup = new BackupService(databasePath);
        Web = new WebServerHost(this);
    }

    public string DatabasePath { get; }
    public AuthService Auth { get; }
    public SettingsService Settings { get; }
    public MemberService Members { get; }
    public ApplicationDocumentService Applications { get; }
    public PaymentService Payments { get; }
    public ReportService Reports { get; }
    public ImportExportService ImportExport { get; }
    public BackupService Backup { get; }
    public WebServerHost Web { get; }
    public UserAccount? CurrentUser { get; set; }

    public MembershipDbContext CreateContext() => new(DatabasePath);
}
