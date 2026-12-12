using Microsoft.Extensions.Logging;
using Shebrat.Core.Logging;
using Shebrat.Core.Settings.Defaults;

namespace Shebrat.Core.Settings;

public class ShebratSettingsDefaultSetupService(IServiceProvider services, ILogger<ShebratSettingsDefaultSetupService> logger, IReadOnlyList<string> args, bool includeSystem) : IShebratSettingsSetupService
{
    public SettingsLayerStack CreateSettingsLayerStack()
    {
        var stack = DefaultSettingLayerSetup.CreateStack(args, includeSystem, out var argumentErrors);
        if (argumentErrors.Count > 0)
            LogUtils.LogListWithPrefixes(logger, "Skipped a command line option: ", argumentErrors);
        return stack;
    }
}