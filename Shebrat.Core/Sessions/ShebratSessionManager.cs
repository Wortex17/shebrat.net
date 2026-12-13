using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Shebrat.Core.Sessions;

/// <summary>
/// Creates the sessions and stores the persistable ones when the host starts and stops
/// </summary>
public class ShebratSessionManager : IShebratSessionManager
{
    public IHostRuntimeSession HostRuntimeSession => _hostRuntimeSession.Value;

    public ShebratSessionManager(IServiceProvider services, ILogger<ShebratSessionManager> logger, IHostRuntimeSessionFactory hostRuntimeSessionFactory)
    {
        _logger = logger;
        _timeProvider = services.GetService<TimeProvider>() ?? TimeProvider.System;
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
    private readonly Lazy<IHostRuntimeSession> _hostRuntimeSession;
}