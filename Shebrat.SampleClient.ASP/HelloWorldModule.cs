using Shebrat.Core.Hosting;

namespace Shebrat.SampleClient.ASP;

public class HelloWorldModule : IShebratHostModule
{
    public Task StartAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var logger = services.GetRequiredService<ILogger<HelloWorldModule>>();
        logger.LogInformation("Hello World!");
        return Task.CompletedTask;
    }
}
