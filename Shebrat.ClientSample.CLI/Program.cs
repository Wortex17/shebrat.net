using Shebrat.Core.Hosting;
using Shebrat.Core.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shebrat.ClientSample.CLI;
using Shebrat.LP;

const string hostName = "Shebrat.ClientSample.CLI";
const string hostProgramName = $"{hostName}.Program";

var settings = new ShebratHostSettings(
    new Dictionary<string, string?> { ["LogLevel:Default"] = nameof(LogLevel.Debug) });
using var host = ShebratLaunchpad.CreateCommonBuilder(args, settings)
    .AddHostModule<HelloWorldModule>()
    .Build();
var logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger(hostProgramName);
LogUtils.LogHostProcessStart(logger, typeof(Program).Assembly, args);

await host.StartAsync();
Console.WriteLine($"{hostName} is not implemented yet.");
await host.StopAsync();

logger.LogInformation("Exiting with code {ExitCode}", 0);