using Shebrat.Core.Settings.Defaults;

namespace Shebrat.Core.Settings;

public class ShebratSettingsDefaultSetupService(IServiceProvider services, string[] args, bool includeSystem) : IShebratSettingsSetupService
{
    public SettingsLayerStack CreateSettingsLayerStack()
    {
        return DefaultSettingLayerSetup.CreateStack(args, includeSystem);
    }
}