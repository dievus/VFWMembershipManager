namespace MembershipManager.Data;

public interface IAppPlugin
{
    string Id { get; }
    string Name { get; }
    string NavLabel { get; }
    string WebPageId { get; }
    bool DefaultEnabled { get; }
    bool CanAccess(UserAccount? user);
}

public sealed class InventoryPlugin : IAppPlugin
{
    public string Id => PluginRegistry.InventoryId;
    public string Name => "Inventory Management";
    public string NavLabel => "Inventory";
    public string WebPageId => "inventory";
    public bool DefaultEnabled => false;

    public bool CanAccess(UserAccount? user) => user?.CanManageInventory == true;
}
