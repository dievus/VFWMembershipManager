using MembershipManager.Data;
using MembershipManager.Services;
using MembershipManager.ViewModels;

namespace MembershipManager.Plugins;

public interface IDesktopPlugin
{
    IAppPlugin Definition { get; }
    object CreatePage(AppServices services);
}

public sealed class InventoryDesktopPlugin : IDesktopPlugin
{
    public IAppPlugin Definition { get; } = new InventoryPlugin();

    public object CreatePage(AppServices services) => new InventoryViewModel(services);
}

public static class PluginCatalog
{
    public static IReadOnlyList<IDesktopPlugin> All { get; } = [new InventoryDesktopPlugin()];

    public static IDesktopPlugin? Find(string pluginId) =>
        All.FirstOrDefault(plugin => string.Equals(plugin.Definition.Id, pluginId, StringComparison.OrdinalIgnoreCase));
}
