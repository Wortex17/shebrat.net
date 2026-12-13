using Shebrat.Core.Hosting;
using Shebrat.Core.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Shebrat.SampleClient.CLI;
using Shebrat.Core.Sessions;
using Shebrat.Core.Settings;
using Shebrat.LP;

const string hostName = "Shebrat.SampleClient.CLI";
const string hostProgramName = $"{hostName}.Program";

var buildSettings = new ShebratHostSettings("shebrat-sample",
    new Dictionary<string, string?> { ["LogLevel:Default"] = nameof(LogLevel.Debug) },
    ProfileEnvironmentVariable: "SHEBRAT_PROFILE");
using var host = ShebratLaunchpad.CreateCommonBuilder(args, buildSettings)
    .AddHostModule<HelloWorldModule>()
    .Build();
var logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger(hostProgramName);
LogUtils.LogHostProcessStart(logger, typeof(Program).Assembly, args);
if (!host.TryCreateShebratSessions())
    return 1;
// A line of its own, so scripts running the CLI can find the Profile it runs in
Console.WriteLine($"Profile: {host.Services.GetRequiredService<IShebratSessionManager>().HostRuntimeSession.EngineSession.ProfileName}");

await host.StartAsync();
var appSettings = host.Services.GetRequiredService<IShebratSettingsService>();
if (InteractiveShell.IsRequested(args))
    await new InteractiveShell(typeof(Program).Assembly, appSettings, host.Services.GetRequiredService<IShebratSessionManager>()).RunAsync(host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping);
else
    Console.WriteLine($"{hostName} is not implemented yet. Run it with {InteractiveShell.LongOption} or {InteractiveShell.ShortOption} for the interactive mode.");
await host.StopAsync();

logger.LogInformation("Exiting with code {ExitCode}", 0);
return 0;