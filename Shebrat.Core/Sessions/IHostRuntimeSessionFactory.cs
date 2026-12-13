namespace Shebrat.Core.Sessions;

public interface IHostRuntimeSessionFactory
{
    /// <exception cref="ProfileLockedException">Another <see cref="IHostRuntimeSession"/> holds the Profile</exception>
    public IHostRuntimeSession CreateHostRuntimeSession(IServiceProvider services);
}