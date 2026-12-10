using System.IO.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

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

    /// <summary>
    /// The module set is registered as an instance, so all extension methods find the same one before the container exists
    /// </summary>
    internal static IShebratHostModuleSet GetOrAddShebratHostModuleSet(IServiceCollection services)
    {
        var descriptor = services.FirstOrDefault(descriptor => !descriptor.IsKeyedService && descriptor.ServiceType == typeof(IShebratHostModuleSet));
        if (descriptor?.ImplementationInstance is IShebratHostModuleSet existingModules)
            return existingModules;

        var modules = new ShebratHostModuleSet();
        services.AddSingleton<IShebratHostModuleSet>(modules);
        services.TryAddSingleton<IFileSystem>(_ => new FileSystem());
        services.TryAddSingleton<IShebratHostModuleRunner>(provider =>
        {
            // The runner copies the modules, so later ones would never start
            modules.Lock("Module runner is created");
            return new ShebratHostModuleRunner(modules.Modules, provider, provider.GetRequiredService<ILogger<ShebratHostModuleRunner>>());
        });
        services.AddHostedService(provider => provider.GetRequiredService<IShebratHostModuleRunner>());
        return modules;
    }
}
