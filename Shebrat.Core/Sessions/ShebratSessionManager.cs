using System.IO.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Shebrat.Core.Sessions;

/// <summary>
/// Creates the sessions and stores the persistable ones when the host starts and stops, and finds the stored sessions of all Profiles
/// </summary>
public class ShebratSessionManager : IShebratSessionManager
{
    public IHostRuntimeSession HostRuntimeSession => _hostRuntimeSession.Value;

    public ShebratSessionManager(IServiceProvider services, ILogger<ShebratSessionManager> logger, IHostRuntimeSessionFactory hostRuntimeSessionFactory)
    {
        _logger = logger;
        _timeProvider = services.GetService<TimeProvider>() ?? TimeProvider.System;
        _fileSystem = services.GetRequiredService<IFileSystem>();
        // Optional; without it, no sessions are stored to find
        _locationProvider = services.GetService<IProfileDataLocationProviderService>();
        // Settings and modules need the sessions before the hosted services start, so they are created when first asked for
        _hostRuntimeSession = new Lazy<IHostRuntimeSession>(() =>
        {
            var session = hostRuntimeSessionFactory.CreateHostRuntimeSession(services);
            logger.LogInformation("Created Host Runtime Session {SessionId} in Profile {ProfileName}, continuing Engine Session {EngineSessionId} and Host Session {HostSessionId}",
                session.Id, session.EngineSession.ProfileName, session.EngineSession.Id, session.HostSession.Id);
            return session;
        });
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Starting Shebrat Session Manager");
        var session = HostRuntimeSession;
        var startedAt = _timeProvider.GetUtcNow();
        session.EngineSession.MarkStarted(startedAt);
        session.HostSession.MarkStarted(startedAt);
        await SaveSessionsAsync(cancellationToken);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Shutting down Shebrat Session Manager");
        // A host that never started has no sessions to store
        if (_hostRuntimeSession.IsValueCreated)
            await SaveSessionsAsync(cancellationToken);
    }

    public DiscoveredSessions DiscoverSessions()
    {
        if (_locationProvider is null)
            return new DiscoveredSessions([], []);
        // Asking for the current sessions would create them, so sessions that do not exist yet cannot be current
        HashSet<Guid> currentSessionIds = _hostRuntimeSession.IsValueCreated
            ? [_hostRuntimeSession.Value.EngineSession.Id, _hostRuntimeSession.Value.HostSession.Id]
            : [];

        var engineSessions = new List<DiscoveredEngineSession>();
        var hostSessions = new List<DiscoveredHostSession>();
        foreach (var profileName in _locationProvider.FindProfileNames())
        {
            if (!_locationProvider.TryGetEngineLocations(profileName, out var engineLocations))
                continue;
            var (engineInfo, engineReadError) = ReadSessionFile(engineLocations);
            engineSessions.Add(new DiscoveredEngineSession(profileName, engineLocations, engineInfo, engineReadError, IsCurrent(engineInfo)));
            foreach (var hostName in _locationProvider.FindHostNames(profileName))
            {
                if (!_locationProvider.TryGetHostLocations(profileName, hostName, out var hostLocations))
                    continue;
                var (hostInfo, hostReadError) = ReadSessionFile(hostLocations);
                hostSessions.Add(new DiscoveredHostSession(profileName, hostName, hostLocations, hostInfo, hostReadError, IsCurrent(hostInfo)));
            }
        }
        return new DiscoveredSessions(engineSessions, hostSessions);

        bool IsCurrent(PersistedSessionInfo? info)
        {
            return info is not null && currentSessionIds.Contains(info.Id);
        }
    }

    /// <returns>No info and no error if there is no session file</returns>
    private (PersistedSessionInfo? Info, string? ReadError) ReadSessionFile(ProfileDataLocations locations)
    {
        try
        {
            return PersistedSessionFile.TryRead(_fileSystem, locations.SessionFilePath, out var info) ? (info, null) : (null, null);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return (null, exception.Message);
        }
    }

    private async Task SaveSessionsAsync(CancellationToken cancellationToken)
    {
        IPersistedSession[] sessions = [HostRuntimeSession.EngineSession, HostRuntimeSession.HostSession];
        foreach (var session in sessions.Where(session => session.IsPersistable))
        {
            try
            {
                await session.SaveAsync(cancellationToken);
            }
            // The run goes on without storing the session; it stays in memory and is saved again on stop
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                _logger.LogWarning(exception, "Could not store the session {SessionId} in {SessionFilePath}", session.Id, session.Locations?.SessionFilePath);
            }
        }
    }

    private readonly ILogger<ShebratSessionManager> _logger;
    private readonly TimeProvider _timeProvider;
    private readonly IFileSystem _fileSystem;
    private readonly IProfileDataLocationProviderService? _locationProvider;
    private readonly Lazy<IHostRuntimeSession> _hostRuntimeSession;
}