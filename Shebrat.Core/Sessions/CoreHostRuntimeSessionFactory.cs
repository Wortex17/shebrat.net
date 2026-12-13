using System.IO.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Shebrat.Core.Sessions;

/// <summary>
/// Creates the <see cref="IHostRuntimeSession"/> with the sessions of its Profile, continuing the stored ones.
/// It locks the Profile first, so no other <see cref="IHostRuntimeSession"/> writes to it meanwhile.
/// </summary>
public class CoreHostRuntimeSessionFactory : IHostRuntimeSessionFactory
{
    /// <summary>
    /// The Profile used until Profiles can be chosen
    /// </summary>
    public const string DefaultProfileName = "default";

    /// <exception cref="ProfileLockedException">Another <see cref="IHostRuntimeSession"/> holds the Profile</exception>
    public IHostRuntimeSession CreateHostRuntimeSession(IServiceProvider services)
    {
        // Optional; without it, the Profile is not locked
        var profileLock = services.GetService<IProfileLockService>()?.Lock(DefaultProfileName);
        try
        {
            return CreateHostRuntimeSession(services, profileLock);
        }
        catch
        {
            profileLock?.Dispose();
            throw;
        }
    }

    private static CoreHostRuntimeSession CreateHostRuntimeSession(IServiceProvider services, IDisposable? profileLock)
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
        return new CoreHostRuntimeSession(hostSession, createdAt, profileLock);
    }
}