namespace Shebrat.Core.Sessions;

public class CoreHostRuntimeSession : CoreSessionBase, IHostRuntimeSession
{
    public IEngineSession EngineSession { get; }

    public IHostSession HostSession { get; }

    public CoreHostRuntimeSession(IHostSession hostSession, DateTimeOffset createdAt)
        : base(createdAt)
    {
        ArgumentNullException.ThrowIfNull(hostSession);
        HostSession = hostSession;
        EngineSession = hostSession.EngineSession;
    }
}