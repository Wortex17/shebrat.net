namespace Shebrat.Core.Settings;

public class ShebratSettingsRegistryFactoryService : IShebratSettingsRegistryFactoryService
{
    public ISettingsRegistry CreateRegistry()
    {
        return new SettingsRegistry();
    }
}