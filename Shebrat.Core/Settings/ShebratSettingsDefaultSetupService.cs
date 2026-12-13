using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shebrat.Core.Logging;
using Shebrat.Core.Settings.Defaults;
using Shebrat.Core.Settings.Persistence;

namespace Shebrat.Core.Settings;

public class ShebratSettingsDefaultSetupService(IServiceProvider services, ILogger<ShebratSettingsDefaultSetupService> logger, IReadOnlyList<string> args) : IShebratSettingsSetupService
{
    public SettingsLayerStack CreateSettingsLayerStack(ISettingsRegistry? registry)
    {
        // Optional; without it, no layer is persistable
        var persistorService = services.GetService<ISettingsPersistorService>();
        var defaultSettingsFactory = new RegisteredDefaultSettingsFactory(services);
        var stack = DefaultSettingLayerSetup.CreateStack(args, persistorService, defaultSettingsFactory, registry, out var argumentErrors, out var persistenceErrors);
        if (argumentErrors.Count > 0)
            LogUtils.LogListWithPrefixes(logger, "Skipped a command line option: ", argumentErrors);
        if (persistenceErrors.Count > 0)
            LogUtils.LogListWithPrefixes(logger, "Could not load stored settings, the layer starts empty and is not persistable: ", persistenceErrors);
        logger.LogDebug("Persistable settings layers: {LayerNames}", string.Join(", ", stack.GetPersistableLayers().Select(layer => layer.LayerName)));
        return stack;
    }
}