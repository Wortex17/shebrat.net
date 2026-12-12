using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Shebrat.Core.Settings;

public class ShebratSettingsService : IShebratSettingsService
{
    public ShebratSettingsService(IServiceProvider services, ILogger<ShebratSettingsService> logger)
    {
        logger.LogInformation("Performing Shebrat settings setup");
        using (var serviceScope = services.CreateScope())
        {
            var setupService = serviceScope.ServiceProvider.GetRequiredService<IShebratSettingsSetupService>();
            _settingsLayerStack = setupService.CreateSettingsLayerStack();
        }
        logger.LogInformation("Shebrat settings setup complete");
    }
    
    private SettingsLayerStack _settingsLayerStack;
}