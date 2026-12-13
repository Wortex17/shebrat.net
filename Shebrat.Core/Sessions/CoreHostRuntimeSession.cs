namespace Shebrat.Core.Sessions;

public class CoreHostRuntimeSession : CoreSessionBase, IHostRuntimeSession
{
    public IEngineSession EngineSession { get; }

    public IHostSession HostSession { get; }

    /// <param name="profileLock">The lock of the Profile, released when the session is disposed</param>
    public CoreHostRuntimeSession(IHostSession hostSession, DateTimeOffset createdAt, IDisposable? profileLock = null)
        : base(createdAt)
    {
        ArgumentNullException.ThrowIfNull(hostSession);
        HostSession = hostSession;
        EngineSession = hostSession.EngineSession;
        _profileLock = profileLock;
    }

    public void Dispose()
    {
        _profileLock?.Dispose();
        GC.SuppressFinalize(this);
    }

    private readonly IDisposable? _profileLock;
}