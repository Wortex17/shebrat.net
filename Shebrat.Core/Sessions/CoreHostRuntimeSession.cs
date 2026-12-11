namespace Shebrat.Core.Sessions;

public class CoreHostRuntimeSession : IHostRuntimeSession
{
    public Guid Id { get; }
    public CoreHostRuntimeSession()
    {
        Id = Guid.NewGuid();
    }
}