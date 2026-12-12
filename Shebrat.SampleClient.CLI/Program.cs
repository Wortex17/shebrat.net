using Shebrat.Core.Hosting;
using Shebrat.Core.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shebrat.SampleClient.CLI;
using Shebrat.Core.Settings;
using Shebrat.Core.Settings.Defaults;
using Shebrat.LP;

const string hostName = "Shebrat.SampleClient.CLI";
const string hostProgramName = $"{hostName}.Program";

var buildSettings = new ShebratHostSettings(
    new Dictionary<string, string?> { ["LogLevel:Default"] = nameof(LogLevel.Debug) });
using var host = ShebratLaunchpad.CreateCommonBuilder(args, buildSettings)
    .AddHostModule<HelloWorldModule>()
    .Build();
var logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger(hostProgramName);
LogUtils.LogHostProcessStart(logger, typeof(Program).Assembly, args);

await host.StartAsync();
var appSettings = host.Services.GetRequiredService<IShebratSettingsService>();
var appSettingsStack = appSettings.GetSettingsLayerStack();
appSettingsStack.SetSettingValueOnLayer(DefaultSettingLayerNames.HostDefault, "xx.sample", "dw9djh9");
if (appSettings.TryGetSettingValue<string>("xx.sample", out var value))
{
    Console.WriteLine($"xx.sample i: {value}");
}
Console.WriteLine($"{hostName} is not implemented yet.");
await host.StopAsync();

logger.LogInformation("Exiting with code {ExitCode}", 0);