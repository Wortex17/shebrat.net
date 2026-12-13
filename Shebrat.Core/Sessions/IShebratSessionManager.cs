using Microsoft.Extensions.Hosting;

namespace Shebrat.Core.Sessions;

public interface IShebratSessionManager : IHostedService
{
    /// <summary>
    /// The run of the Host, created with the sessions of its Profile when first asked for
    /// </summary>
    public IHostRuntimeSession HostRuntimeSession { get; }

    /// <summary>
    /// Finds the persisted sessions of all Profiles where the <see cref="IProfileDataLocationProviderService"/> keeps them,
    /// reading only what their session files store
    /// </summary>
    /// <returns>No sessions without a location provider</returns>
    public DiscoveredSessions DiscoverSessions();
}