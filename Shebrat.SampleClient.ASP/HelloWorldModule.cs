using Shebrat.Core.Hosting;
using Shebrat.Core.Settings;

namespace Shebrat.SampleClient.ASP;

public class HelloWorldModule : IShebratHostModule
{
    public const string FooSettingKey = "sampleasp.foo";

    public Task StartAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var logger = services.GetRequiredService<ILogger<HelloWorldModule>>();
        logger.LogInformation("Hello World!");
        services.GetRequiredService<IShebratSettingsService>().Registry
            .TryDeclare(FooSettingKey, "An example setting of the samples: declared, but not set by default");
        return Task.CompletedTask;
    }
}
