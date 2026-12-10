using Microsoft.Extensions.Hosting;

namespace Shebrat.Core.Hosting;

public interface IShebratHostModule
{
    /// <summary>
    /// Called once while the builder is set up, before the container exists, eg. to add the module's services.
    /// </summary>
    /// <remarks>Does nothing by default.</remarks>
    void ConfigureHostApplicationBuilder(IHostApplicationBuilder builder) {}

    Task StartAsync(IServiceProvider services, CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>
    /// Called once when the runtime shuts down, in reverse order, eg. to release what <see cref="StartAsync"/> took.
    /// </summary>
    /// <remarks>Does nothing by default. Services that clean up after themselves need no stop.</remarks>
    Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}