using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shebrat.Core.Hosting;

namespace Shebrat.ClientSample.CLI;

public class HelloWorldModule : IShebratHostModule
{
    public Task StartAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var logger = services.GetRequiredService<ILogger<HelloWorldModule>>();
        logger.LogInformation("Hello World!");
        return Task.CompletedTask;
    }
}