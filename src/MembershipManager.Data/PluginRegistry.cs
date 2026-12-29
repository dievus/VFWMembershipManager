using Microsoft.EntityFrameworkCore;

namespace MembershipManager.Data;

public sealed class PluginInfo
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string NavLabel { get; init; } = string.Empty;
    public bool Enabled { get; init; }
}

public sealed class PluginRegistry
{
    public const string InventoryId = "Inventory";
    public const string InventoryEnabledKey = "Plugin.Inventory.Enabled";

    private readonly string _databasePath;

    public PluginRegistry(string databasePath)
    {
        _databasePath = databasePath;
    }

    public IReadOnlyList<PluginInfo> List() =>
    [
        new PluginInfo
        {
            Id = InventoryId,
            Name = "Inventory Management",
            NavLabel = "Inventory",
            Enabled = IsEnabled(InventoryId)
        }
    ];

    public bool IsEnabled(string pluginId)
    {
        if (!string.Equals(pluginId, InventoryId, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        using var db = new MembershipDbContext(_databasePath);
        var value = db.AppSettings.AsNoTracking()
            .Where(s => s.Key == InventoryEnabledKey)
            .Select(s => s.Value)
            .FirstOrDefault();
        return value is null || !string.Equals(value, "false", StringComparison.OrdinalIgnoreCase);
    }

    public void SetEnabled(string pluginId, bool enabled)
    {
        if (!string.Equals(pluginId, InventoryId, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("That plugin was not found.");
        }

        using var db = new MembershipDbContext(_databasePath);
        var setting = db.AppSettings.FirstOrDefault(s => s.Key == InventoryEnabledKey);
        if (setting is null)
        {
            db.AppSettings.Add(new AppSetting { Key = InventoryEnabledKey, Value = enabled ? "true" : "false" });
        }
        else
        {
            setting.Value = enabled ? "true" : "false";
        }

        db.SaveChanges();
    }
}
