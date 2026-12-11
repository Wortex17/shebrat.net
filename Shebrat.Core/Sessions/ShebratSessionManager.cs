using Microsoft.Extensions.Logging;

namespace Shebrat.Core.Sessions;

public class ShebratSessionManager(IServiceProvider services, ILogger<ShebratSessionManager> logger, IHostRuntimeSessionFactory hostRuntimeSessionFactory) : IShebratSessionManager
{
    public IHostRuntimeSession HostRuntimeSession =>
        _hostRuntimeSession ?? throw new InvalidOperationException("There is no host runtime session before the session manager has started.");
    
    public Task StartAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("Starting Shebrat Session Manager");
        // Make sure we have a session
        _hostRuntimeSession = hostRuntimeSessionFactory.CreateHostRuntimeSession(services);
        logger.LogInformation("Created Host Runtime Session {SessionId}", HostRuntimeSession.Id);
        
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("Shutting down Shebrat Session Manager");
        return Task.CompletedTask;
    }

    private IHostRuntimeSession? _hostRuntimeSession;
}