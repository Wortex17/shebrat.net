using Microsoft.Extensions.Hosting;

namespace Shebrat.Core.Sessions;

public interface IShebratSessionManager : IHostedService
{
    public IHostRuntimeSession HostRuntimeSession { get; }
}