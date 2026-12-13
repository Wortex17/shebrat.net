using Microsoft.Extensions.Hosting;

namespace Shebrat.Core.Sessions;

public interface IShebratSessionManager : IHostedService
{
    /// <summary>
    /// The run of the Host, created with the sessions of its Profile when first asked for.
    /// It holds the lock of the Profile until the host stops.
    /// </summary>
    /// <exception cref="ProfileLockedException">Another <see cref="IHostRuntimeSession"/> holds the Profile, so the Host cannot run in it</exception>
    public IHostRuntimeSession HostRuntimeSession { get; }

    /// <summary>
    /// Finds the persisted sessions of all Profiles where the <see cref="IProfileDataLocationProviderService"/> keeps them,
    /// reading only what their session files store
    /// </summary>
    /// <returns>No sessions without a location provider</returns>
    public DiscoveredSessions DiscoverSessions();
}