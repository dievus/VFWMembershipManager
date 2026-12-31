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
        Activity = new ActivityLogService(databasePath);
        Plugins = new PluginRegistry(databasePath);
        Inventory = new InventoryService(databasePath);
        InventoryFiles = new InventoryFileService(Inventory);
        Updates = new UpdateService();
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
    public ActivityLogService Activity { get; }
    public PluginRegistry Plugins { get; }
    public InventoryService Inventory { get; }
    public InventoryFileService InventoryFiles { get; }
    public UpdateService Updates { get; }
    public WebServerHost Web { get; }

    private UserAccount? _currentUser;
    public UserAccount? CurrentUser
    {
        get => _currentUser;
        set
        {
            _currentUser = value;
            ActivityActor.DesktopUser = value;
        }
    }

    public MembershipDbContext CreateContext() => new(DatabasePath);
}
