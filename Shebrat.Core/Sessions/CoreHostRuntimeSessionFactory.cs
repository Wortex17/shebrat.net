using System.IO.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Shebrat.Core.Sessions;

/// <summary>
/// Creates the <see cref="IHostRuntimeSession"/> with the sessions of its Profile, continuing the stored ones
/// </summary>
public class CoreHostRuntimeSessionFactory : IHostRuntimeSessionFactory
{
    /// <summary>
    /// The Profile used until Profiles can be chosen
    /// </summary>
    public const string DefaultProfileName = "default";

    public IHostRuntimeSession CreateHostRuntimeSession(IServiceProvider services)
    {
        var fileSystem = services.GetRequiredService<IFileSystem>();
        var createdAt = (services.GetService<TimeProvider>() ?? TimeProvider.System).GetUtcNow();
        // Optional; without it, the sessions only live in memory
        var locationProvider = services.GetService<IProfileDataLocationProviderService>();
        ProfileDataLocations? engineLocations = null;
        ProfileDataLocations? hostLocations = null;
        locationProvider?.TryGetEngineLocations(DefaultProfileName, out engineLocations);
        locationProvider?.TryGetHostLocations(DefaultProfileName, out hostLocations);

        var engineSession = new CoreEngineSession(fileSystem, DefaultProfileName, engineLocations, createdAt);
        var hostSession = new CoreHostSession(fileSystem, engineSession, hostLocations, createdAt);
        var logger = services.GetService<ILogger<CoreHostRuntimeSessionFactory>>();
        foreach (var loadError in new[] { engineSession.LoadError, hostSession.LoadError }.OfType<string>())
            logger?.LogWarning("The session starts anew and is not persistable: {LoadError}", loadError);
        return new CoreHostRuntimeSession(hostSession, createdAt);
    }
}