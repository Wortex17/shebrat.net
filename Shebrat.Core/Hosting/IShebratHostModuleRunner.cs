using Microsoft.Extensions.Hosting;

namespace Shebrat.Core.Hosting;

public interface IShebratHostModuleRunner : IHostedService
{
    public IReadOnlyList<IShebratHostModule> Modules { get; }
}