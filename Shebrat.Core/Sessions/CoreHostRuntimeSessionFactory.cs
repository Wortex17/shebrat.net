using System.IO.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shebrat.Core.Hosting;

namespace Shebrat.Core.Sessions;

/// <summary>
/// Creates the <see cref="IHostRuntimeSession"/> with the sessions of its Profile, continuing the stored ones.
/// The Profile is chosen by the <see cref="IProfileSelectorService"/>, else it is <see cref="DefaultProfileName"/>.
/// It is locked first, so no other <see cref="IHostRuntimeSession"/> writes to it meanwhile.
/// </summary>
public class CoreHostRuntimeSessionFactory : IHostRuntimeSessionFactory
{
    /// <summary>
    /// The default Profile unless the Host designates another via <see cref="ShebratHostSettings.DefaultProfileName"/>;
    /// </summary>
    public const string DefaultProfileName = "default";

    /// <exception cref="ProfileLockedException">Another <see cref="IHostRuntimeSession"/> holds the Profile</exception>
    public IHostRuntimeSession CreateHostRuntimeSession(IServiceProvider services)
    {
        var profileName = services.GetService<IProfileSelectorService>()?.SelectProfileName() ?? DefaultProfileName;
        // Optional; without it, the Profile is not locked
        var profileLock = services.GetService<IProfileLockService>()?.Lock(profileName);
        try
        {
            return CreateHostRuntimeSession(services, profileName, profileLock);
        }
        catch
        {
            profileLock?.Dispose();
            throw;
        }
    }

    private static CoreHostRuntimeSession CreateHostRuntimeSession(IServiceProvider services, string profileName, IDisposable? profileLock)
    {
        var fileSystem = services.GetRequiredService<IFileSystem>();
        var createdAt = (services.GetService<TimeProvider>() ?? TimeProvider.System).GetUtcNow();
        // Optional; without it, the sessions only live in memory
        var locationProvider = services.GetService<IProfileDataLocationProviderService>();
        ProfileDataLocations? engineLocations = null;
        ProfileDataLocations? hostLocations = null;
        locationProvider?.TryGetEngineLocations(profileName, out engineLocations);
        locationProvider?.TryGetHostLocations(profileName, out hostLocations);

        var engineSession = new CoreEngineSession(fileSystem, profileName, engineLocations, createdAt);
        var hostSession = new CoreHostSession(fileSystem, engineSession, hostLocations, createdAt);
        var logger = services.GetService<ILogger<CoreHostRuntimeSessionFactory>>();
        foreach (var loadError in new[] { engineSession.LoadError, hostSession.LoadError }.OfType<string>())
            logger?.LogWarning("The session starts anew and is not persistable: {LoadError}", loadError);
        return new CoreHostRuntimeSession(hostSession, createdAt, profileLock);
    }
}