namespace Shebrat.Core.Sessions;

public class CoreHostRuntimeSessionFactory : IHostRuntimeSessionFactory
{
    public IHostRuntimeSession CreateHostRuntimeSession(IServiceProvider services)
    {
        return new CoreHostRuntimeSession();
    }
}