using System.IO.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Shebrat.Core.Sessions;

/// <summary>
/// Creates the sessions and stores the persistable ones when the host starts and stops, and finds the stored sessions of all Profiles.
/// On start, it records the Profile as the last one of the Host, unless it is temporary, and removes the temporary Profiles no one runs in.
/// The Profile stays locked until the host stops or the manager is disposed.
/// </summary>
public class ShebratSessionManager : IShebratSessionManager, IDisposable
{
    public IHostRuntimeSession HostRuntimeSession => _hostRuntimeSession.Value;

    public ShebratSessionManager(IServiceProvider services, ILogger<ShebratSessionManager> logger, IHostRuntimeSessionFactory hostRuntimeSessionFactory)
    {
        _logger = logger;
        _timeProvider = services.GetService<TimeProvider>() ?? TimeProvider.System;
        _fileSystem = services.GetRequiredService<IFileSystem>();
        // Optional; without them, no sessions are stored to find, and no Profile is found locked
        _locationProvider = services.GetService<IProfileDataLocationProviderService>();
        _profileLockService = services.GetService<IProfileLockService>();
        // Optional; without it, no Profiles are removed
        _profileCleanupService = services.GetService<IProfileCleanupService>();
        // Settings and modules need the sessions before the hosted services start, so they are created when first asked for
        // A Profile that is locked keeps the Host from running at all; the failure is kept, so every later access throws it again
        _hostRuntimeSession = new Lazy<IHostRuntimeSession>(() =>
        {
            IHostRuntimeSession session;
            try
            {
                session = hostRuntimeSessionFactory.CreateHostRuntimeSession(services);
            }
            catch (ProfileLockedException exception)
            {
                // The reason is all there is to tell, so it is logged without the stack trace
                logger.LogCritical("The Profile {ProfileName} is used by another Host Runtime Session, which holds its lock file {LockFilePath}",
                    exception.ProfileName, exception.LockFilePath);
                throw;
            }
            logger.LogInformation("Created Host Runtime Session {SessionId} in Profile {ProfileName}, continuing Engine Session {EngineSessionId} and Host Session {HostSessionId}",
                session.Id, session.EngineSession.ProfileName, session.EngineSession.Id, session.HostSession.Id);
            LogSessionStorage(logger, "Engine Session", session.EngineSession);
            LogSessionStorage(logger, "Host Session", session.HostSession);
            return session;
        });
    }

    private static void LogSessionStorage(ILogger logger, string sessionKind, IPersistedSession session)
    {
        if (session.IsPersistable)
            logger.LogInformation("{SessionKind} {SessionId} is stored in {SessionFilePath}", sessionKind, session.Id, session.Locations!.SessionFilePath);
        else
            logger.LogInformation("{SessionKind} {SessionId} only lives in memory", sessionKind, session.Id);
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Starting Shebrat Session Manager");
        var session = HostRuntimeSession;
        var startedAt = _timeProvider.GetUtcNow();
        session.EngineSession.MarkStarted(startedAt);
        session.HostSession.MarkStarted(startedAt);
        await SaveSessionsAsync(cancellationToken);
        await SaveLastProfileAsync(cancellationToken);
        // The Profile of this run is locked by now, so it is kept even if it is temporary
        _profileCleanupService?.CleanUpTemporaryProfiles();
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Shutting down Shebrat Session Manager");
        // A host that never started has no sessions to store
        if (!_hostRuntimeSession.IsValueCreated)
            return;
        await SaveSessionsAsync(cancellationToken);
        // The run ends with the host, so the Profile is free for the next one
        _hostRuntimeSession.Value.Dispose();
    }

    public void Dispose()
    {
        if (_hostRuntimeSession.IsValueCreated)
            _hostRuntimeSession.Value.Dispose();
        GC.SuppressFinalize(this);
    }

    public DiscoveredSessions DiscoverSessions()
    {
        if (_locationProvider is null)
            return new DiscoveredSessions([], []);
        // Asking for the current sessions would create them, so sessions that do not exist yet cannot be current.
        // A copy of a Profile holds the same sessions, eg. by the selector :temp:<profile>, so the Profile tells them apart.
        HashSet<(string ProfileName, Guid Id)> currentSessions = [];
        if (_hostRuntimeSession.IsValueCreated)
        {
            var currentProfileName = _hostRuntimeSession.Value.EngineSession.ProfileName;
            currentSessions = [(currentProfileName, _hostRuntimeSession.Value.EngineSession.Id), (currentProfileName, _hostRuntimeSession.Value.HostSession.Id)];
        }

        var engineSessions = new List<DiscoveredEngineSession>();
        var hostSessions = new List<DiscoveredHostSession>();
        foreach (var profileName in _locationProvider.FindProfileNames())
        {
            if (!_locationProvider.TryGetEngineLocations(profileName, out var engineLocations))
                continue;
            var (engineInfo, engineReadError) = ReadSessionFile(engineLocations);
            var isLocked = _profileLockService?.IsLocked(profileName) ?? false;
            engineSessions.Add(new DiscoveredEngineSession(profileName, engineLocations, engineInfo, engineReadError, IsCurrent(profileName, engineInfo), isLocked));
            foreach (var hostName in _locationProvider.FindHostNames(profileName))
            {
                if (!_locationProvider.TryGetHostLocations(profileName, hostName, out var hostLocations))
                    continue;
                var (hostInfo, hostReadError) = ReadSessionFile(hostLocations);
                hostSessions.Add(new DiscoveredHostSession(profileName, hostName, hostLocations, hostInfo, hostReadError, IsCurrent(profileName, hostInfo)));
            }
        }
        return new DiscoveredSessions(engineSessions, hostSessions);

        bool IsCurrent(string profileName, PersistedSessionInfo? info)
        {
            return info is not null && currentSessions.Contains((profileName, info.Id));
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

    /// <summary>
    /// Records the Profile as the last one of the Host, so <see cref="LaunchProfileSelectorService.LastProfileSelector"/> can choose it again
    /// </summary>
    private async Task SaveLastProfileAsync(CancellationToken cancellationToken)
    {
        var engineSession = HostRuntimeSession.EngineSession;
        // A Profile that keeps no data could not be continued, so it is not recorded
        if (!engineSession.IsPersistable || _locationProvider is null || !_locationProvider.TryGetHostStateFilePath(out var filePath))
            return;
        // A temporary Profile is not meant to be continued, so the Profile recorded before stays the last one
        if (LaunchProfileSelectorService.IsTemporaryProfileName(engineSession.ProfileName))
        {
            _logger.LogDebug("Kept the last Profile of the Host, as {ProfileName} is temporary", engineSession.ProfileName);
            return;
        }
        try
        {
            await PersistedHostStateFile.WriteAsync(_fileSystem, filePath, new PersistedHostState(engineSession.ProfileName), cancellationToken);
        }
        // The run goes on; the next one just finds the Profile recorded before
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(exception, "Could not record the Profile {ProfileName} as the last one of the Host in {FilePath}", engineSession.ProfileName, filePath);
        }
    }

    private readonly ILogger<ShebratSessionManager> _logger;
    private readonly TimeProvider _timeProvider;
    private readonly IFileSystem _fileSystem;
    private readonly IProfileDataLocationProviderService? _locationProvider;
    private readonly IProfileLockService? _profileLockService;
    private readonly IProfileCleanupService? _profileCleanupService;
    private readonly Lazy<IHostRuntimeSession> _hostRuntimeSession;
}