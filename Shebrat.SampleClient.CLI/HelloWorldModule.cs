using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shebrat.Core.Hosting;
using Shebrat.Core.Settings;

namespace Shebrat.SampleClient.CLI;

public class HelloWorldModule : IShebratHostModule
{
    public const string FooSettingKey = "samplecli.foo";

    public Task StartAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var logger = services.GetRequiredService<ILogger<HelloWorldModule>>();
        logger.LogInformation("Hello World!");
        services.GetRequiredService<IShebratSettingsService>().Registry
            .TryDeclare(FooSettingKey, "An example setting of the samples: declared, but not set by default");
        return Task.CompletedTask;
    }
}