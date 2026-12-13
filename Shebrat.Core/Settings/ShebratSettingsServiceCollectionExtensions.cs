using System.IO.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Shebrat.Core.Hosting;
using Shebrat.Core.Sessions;
using Shebrat.Core.Settings.Persistence;

namespace Shebrat.Core.Settings;

public static class ShebratSettingsServiceCollectionExtensions
{
    /// <param name="settings">Names the Engine, see <see cref="ShebratHostSettings.EngineName"/>. Without them, only the settings packaged with the Host are loaded, and none are stored.</param>
    public static IHostApplicationBuilder AddShebratSettingsSetup(this IHostApplicationBuilder builder, IReadOnlyList<string> args, ShebratHostSettings? settings = null)
    {
        builder.Services.AddShebratSettingsSetup(args, settings);
        return builder;
    }
    
    /// <inheritdoc cref="AddShebratSettingsSetup(IHostApplicationBuilder, IReadOnlyList{string}, ShebratHostSettings?)"/>
    public static IServiceCollection AddShebratSettingsSetup(this IServiceCollection services, IReadOnlyList<string> args, ShebratHostSettings? settings = null)
    {
        var engineName = settings?.EngineName;
        services.TryAddSingleton<IFileSystem>(_ => new FileSystem());
        // The Profile layers are stored where the sessions of the Profile keep their data, so the sessions are created before the settings
        services.TryAddSingleton<ISettingsPersistenceLocatorService>(serviceProvider => new SettingsPersistenceLocatorService(
            serviceProvider.GetRequiredService<IFileSystem>(), serviceProvider.GetRequiredService<IHostEnvironment>(), engineName,
            serviceProvider.GetService<IShebratSessionManager>()?.HostRuntimeSession));
        services.TryAddSingleton<ISettingsPersistorService, SettingsPersistorService>();
        services.TryAddSingleton<IShebratDefaultSettingsFactoryService, ShebratDefaultSettingsFactoryService>();
        services.TryAddSingleton<IShebratSettingsRegistryFactoryService, ShebratSettingsRegistryFactoryService>();
        services.TryAddScoped<IShebratSettingsSetupService>(serviceProvider => ActivatorUtilities.CreateInstance<ShebratSettingsDefaultSetupService>(serviceProvider, [args]));
        services.TryAddSingleton<IShebratSettingsService, ShebratSettingsService>();
        return services;
    }
}