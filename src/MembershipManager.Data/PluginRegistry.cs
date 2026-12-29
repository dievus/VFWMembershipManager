using Microsoft.EntityFrameworkCore;

namespace MembershipManager.Data;

public sealed class PluginInfo
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string NavLabel { get; init; } = string.Empty;
    public string WebPageId { get; init; } = string.Empty;
    public bool Enabled { get; init; }
}

public sealed class PluginRegistry
{
    public const string InventoryId = "Inventory";

    private static readonly IAppPlugin[] Installed =
    [
        new InventoryPlugin()
    ];

    private readonly string _databasePath;

    public PluginRegistry(string databasePath)
    {
        _databasePath = databasePath;
    }

    public static string SettingKey(string pluginId) => $"Plugin.{pluginId}.Enabled";

    public IReadOnlyList<IAppPlugin> InstalledPlugins => Installed;

    public IReadOnlyList<PluginInfo> List() =>
        Installed.Select(plugin => new PluginInfo
        {
            Id = plugin.Id,
            Name = plugin.Name,
            NavLabel = plugin.NavLabel,
            WebPageId = plugin.WebPageId,
            Enabled = IsEnabled(plugin.Id)
        }).ToList();

    public IReadOnlyList<PluginInfo> ListFor(UserAccount? user) =>
        Installed
            .Where(plugin => plugin.CanAccess(user) && IsEnabled(plugin.Id))
            .Select(plugin => new PluginInfo
            {
                Id = plugin.Id,
                Name = plugin.Name,
                NavLabel = plugin.NavLabel,
                WebPageId = plugin.WebPageId,
                Enabled = true
            })
            .ToList();

    public bool IsEnabled(string pluginId)
    {
        var plugin = Find(pluginId);
        if (plugin is null)
        {
            return false;
        }

        using var db = new MembershipDbContext(_databasePath);
        var value = db.AppSettings.AsNoTracking()
            .Where(s => s.Key == SettingKey(plugin.Id))
            .Select(s => s.Value)
            .FirstOrDefault();
        return value is null
            ? plugin.DefaultEnabled
            : string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
    }

    public void SetEnabled(string pluginId, bool enabled)
    {
        var plugin = Find(pluginId) ?? throw new InvalidOperationException("That plugin was not found.");
        using var db = new MembershipDbContext(_databasePath);
        var key = SettingKey(plugin.Id);
        var setting = db.AppSettings.FirstOrDefault(s => s.Key == key);
        if (setting is null)
        {
            db.AppSettings.Add(new AppSetting { Key = key, Value = enabled ? "true" : "false" });
        }
        else
        {
            setting.Value = enabled ? "true" : "false";
        }

        db.SaveChanges();
    }

    public static IAppPlugin? Find(string pluginId) =>
        Installed.FirstOrDefault(plugin => string.Equals(plugin.Id, pluginId, StringComparison.OrdinalIgnoreCase));
}
