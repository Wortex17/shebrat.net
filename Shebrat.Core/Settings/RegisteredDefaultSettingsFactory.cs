using Microsoft.Extensions.DependencyInjection;
using Shebrat.Core.Settings.Defaults;

namespace Shebrat.Core.Settings;

/// <summary>
/// Sets up the defaults with the factories registered in the <see cref="IShebratDefaultSettingsFactoryService"/>.
/// Without that service, there are no defaults.
/// </summary>
/// <param name="services">The services of the setup scope</param>
public class RegisteredDefaultSettingsFactory(IServiceProvider services) : IDefaultSettingsFactory
{
    public void SetupDefaultSettings(IWritableSettingsLayer layer)
    {
        services.GetService<IShebratDefaultSettingsFactoryService>()?.SetupDefaultSettings(services, layer);
    }
}