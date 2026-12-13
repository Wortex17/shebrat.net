using System.IO.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shebrat.Core.Sessions;
using Shebrat.Core.Settings;

namespace Shebrat.Core.Hosting;

/// <summary>
/// Adds the Shebrat features to any .NET host, eg. a <c>WebApplicationBuilder</c>.
/// <see cref="ShebratHostBuilder"/> is already built on these.
/// </summary>
public static class ShebratHostingExtensions
{
    /// <summary>
    /// Adds the Core services and the runner that starts and stops the modules with the host.
    /// </summary>
    /// <remarks>Safe to call repeatedly. Services that were added before are kept, eg. another <see cref="IFileSystem"/>.</remarks>
    public static IServiceCollection AddShebratCore(this IServiceCollection services)
    {
        GetOrAddShebratHostModuleSet(services);
        return services;
    }

    /// <summary>
    /// Adds a module and lets it configure the <paramref name="builder"/> right away. Adds the Core services if needed.
    /// </summary>
    /// <remarks>Does nothing if there is a module of this type already.</remarks>
    public static IHostApplicationBuilder AddShebratHostModule<TModule>(this IHostApplicationBuilder builder) where TModule : IShebratHostModule, new()
    {
        var modules = GetOrAddShebratHostModuleSet(builder.Services);
        if (modules.AddModule<TModule>(out var module))
            module.ConfigureHostApplicationBuilder(builder);
        return builder;
    }

    /// <inheritdoc cref="AddShebratHostModule{TModule}"/>
    /// <remarks>Does nothing if this instance was added already.</remarks>
    public static IHostApplicationBuilder AddShebratHostModule(this IHostApplicationBuilder builder, IShebratHostModule moduleInstance)
    {
        var modules = GetOrAddShebratHostModuleSet(builder.Services);
        if (modules.AddModuleInstance(moduleInstance))
            moduleInstance.ConfigureHostApplicationBuilder(builder);
        return builder;
    }
    
    public static IHostApplicationBuilder AddShebratHostModuleRunner(this IHostApplicationBuilder builder)
    {
        builder.Services.TryAddSingleton<IShebratHostModuleRunner>(provider =>
        {
            var moduleSet = provider.GetRequiredService<IShebratHostModuleSet>();
            var logger = provider.GetRequiredService<ILogger<ShebratHostModuleRunner>>();
            // The runner copies the modules, so later ones would never start
            moduleSet.Lock("HostModuleRunner is created");
            return new ShebratHostModuleRunner(moduleSet.Modules, provider, logger);
        });
        builder.Services.AddHostedService(provider => provider.GetRequiredService<IShebratHostModuleRunner>());
        return builder;
    }

    /// <summary>
    /// The module set is registered as an instance, so all extension methods find the same one before the container exists
    /// </summary>
    public static IShebratHostModuleSet GetOrAddShebratHostModuleSet(this IServiceCollection services)
    {
        var descriptor = services.FirstOrDefault(descriptor => !descriptor.IsKeyedService && descriptor.ServiceType == typeof(IShebratHostModuleSet));
        if (descriptor?.ImplementationInstance is IShebratHostModuleSet existingModuleSet)
            return existingModuleSet;

        var moduleSet = new ShebratHostModuleSet();
        services.AddSingleton<IShebratHostModuleSet>(moduleSet);
        return moduleSet;
    }

    public static IHostApplicationBuilder AddShebratHostModuleSetup(this IHostApplicationBuilder builder, out IShebratHostModuleSet moduleSet)
    {
        moduleSet = builder.Services.GetOrAddShebratHostModuleSet();
        builder.AddShebratHostModuleRunner();
        return builder;
    }
    
    /// <param name="args">May choose the Profile, see <see cref="LaunchProfileSelectorService"/>, and turn off the cleanup of temporary Profiles,
    /// see <see cref="LaunchProfileCleanupService"/></param>
    /// <param name="settings">Names the Engine, see <see cref="ShebratHostSettings.EngineName"/>, and the environment variable that may choose the Profile.
    /// Without them, the sessions only live in memory.</param>
    public static IHostApplicationBuilder AddShebratSessionSetup(this IHostApplicationBuilder builder, IReadOnlyList<string> args, ShebratHostSettings? settings = null)
    {
        builder.Services.AddShebratSessionSetup(args, settings);
        return builder;
    }

    /// <inheritdoc cref="AddShebratSessionSetup(IHostApplicationBuilder, IReadOnlyList{string}, ShebratHostSettings?)"/>
    public static IServiceCollection AddShebratSessionSetup(this IServiceCollection services, IReadOnlyList<string> args, ShebratHostSettings? settings = null)
    {
        var engineName = settings?.EngineName;
        services.TryAddSingleton<IFileSystem>(_ => new FileSystem());
        services.TryAddSingleton<IProfileSelectorService>(serviceProvider => new LaunchProfileSelectorService(
            serviceProvider.GetRequiredService<IFileSystem>(),
            serviceProvider.GetService<ILogger<LaunchProfileSelectorService>>() ?? NullLogger<LaunchProfileSelectorService>.Instance,
            serviceProvider.GetService<IProfileDataLocationProviderService>(), args,
            settings?.ProfileEnvironmentVariable, defaultProfileName: settings?.DefaultProfileName));
        services.TryAddSingleton<IProfileDataLocationProviderService>(serviceProvider => new ProfileDataLocationProviderService(
            serviceProvider.GetRequiredService<IFileSystem>(), serviceProvider.GetRequiredService<IHostEnvironment>(), engineName));
        services.TryAddSingleton<IProfileLockService>(serviceProvider => new ProfileLockService(
            serviceProvider.GetRequiredService<IFileSystem>(), serviceProvider.GetRequiredService<IProfileDataLocationProviderService>()));
        services.TryAddSingleton<IProfileCleanupService>(serviceProvider => new LaunchProfileCleanupService(
            serviceProvider.GetRequiredService<IFileSystem>(),
            serviceProvider.GetService<ILogger<LaunchProfileCleanupService>>() ?? NullLogger<LaunchProfileCleanupService>.Instance,
            serviceProvider.GetService<IProfileDataLocationProviderService>(), args));
        services.TryAddSingleton<IHostRuntimeSessionFactory, CoreHostRuntimeSessionFactory>();
        services.TryAddSingleton<IShebratSessionManager, ShebratSessionManager>();
        services.AddHostedService(provider => provider.GetRequiredService<IShebratSessionManager>());
        return services;
    }
    
    /// <summary>
    /// Creates the sessions before the host starts, which locks the Profile.
    /// A locked Profile is refused with one logged message then, instead of failing the start of the host.
    /// </summary>
    /// <returns><c>false</c> if another Host Runtime Session holds the Profile, so the Host should end without starting</returns>
    public static bool TryCreateShebratSessions(this IHost host)
    {
        var sessionManager = host.Services.GetService<IShebratSessionManager>();
        if (sessionManager is null)
            return true;
        try
        {
            _ = sessionManager.HostRuntimeSession;
            return true;
        }
        // The session manager has logged it already
        catch (ProfileLockedException)
        {
            return false;
        }
    }

    public static IHostApplicationBuilder AddShebratCommonSetup(this IHostApplicationBuilder builder, IReadOnlyList<string> args, ShebratHostSettings settings, out IShebratHostModuleSet moduleSet)
    {
        builder.AddShebratSettingsSetup(args, settings);
        builder.AddShebratSessionSetup(args, settings);
        builder.AddShebratHostModuleSetup(out moduleSet);
        builder.Services.TryAddSingleton<IFileSystem>(_ => new FileSystem());
        return builder;
    }
}
