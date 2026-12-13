using System.IO.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Shebrat.Core.Settings.Persistence;

namespace Shebrat.Core.Settings;

public static class ShebratSettingsServiceCollectionExtensions
{
    public static IHostApplicationBuilder AddShebratSettingsSetup(this IHostApplicationBuilder builder, IReadOnlyList<string> args)
    {
        builder.Services.AddShebratSettingsSetup(args);
        return builder;
    }
    
    public static IServiceCollection AddShebratSettingsSetup(this IServiceCollection services, IReadOnlyList<string> args)
    {
        services.TryAddSingleton<IFileSystem>(_ => new FileSystem());
        services.TryAddSingleton<ISettingsPersistenceLocatorService, SettingsPersistenceLocatorService>();
        services.TryAddSingleton<ISettingsPersistorService, SettingsPersistorService>();
        services.TryAddScoped<IShebratSettingsSetupService>(serviceProvider => ActivatorUtilities.CreateInstance<ShebratSettingsDefaultSetupService>(serviceProvider, [args]));
        services.TryAddSingleton<IShebratSettingsService, ShebratSettingsService>();
        return services;
    }
}