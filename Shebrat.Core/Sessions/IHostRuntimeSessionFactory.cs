namespace Shebrat.Core.Sessions;

public interface IHostRuntimeSessionFactory
{
    public IHostRuntimeSession CreateHostRuntimeSession(IServiceProvider services);
}