using Shebrat.Core.Settings.Defaults;

namespace Shebrat.Core.Settings;

/// <summary>
/// Collects the <see cref="IDefaultSettingsFactory"/> types that set up the defaults of the Host, eg. registered by its modules.
/// </summary>
public interface IShebratDefaultSettingsFactoryService
{
    /// <summary>
    /// Registers a factory to be created with the services of the setup scope when the settings are set up.
    /// </summary>
    /// <returns><c>false</c> if the factory was registered already</returns>
    /// <exception cref="InvalidOperationException">The defaults were set up already, so the factory would never be asked</exception>
    bool RegisterDefaultSettingsFactory<TFactory>() where TFactory : class, IDefaultSettingsFactory;

    /// <summary>
    /// Creates each registered factory, in the order of registration, and lets it set up the <paramref name="layer"/>.
    /// Closes the registration.
    /// </summary>
    /// <param name="services">The services of the setup scope, which the factories are created with</param>
    void SetupDefaultSettings(IServiceProvider services, IWritableSettingsLayer layer);
}