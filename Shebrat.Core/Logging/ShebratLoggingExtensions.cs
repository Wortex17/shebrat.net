using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Memory;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Shebrat.Core.Hosting;

namespace Shebrat.Core.Logging;

public static class ShebratLoggingExtensions
{
    /// <summary>
    /// Logs to the console and debugger in the Shebrat format, and reads the logging options from <paramref name="args"/>, eg. <c>--log-level Debug</c>.
    /// </summary>
    /// <remarks>
    /// The <paramref name="settings"/> are defaults only: the host's own <c>Logging</c> section, eg. of an appsettings.json, overrides them,
    /// and <paramref name="args"/> override both.
    /// </remarks>
    public static IHostApplicationBuilder AddShebratLogging(this IHostApplicationBuilder builder, IReadOnlyList<string> args, ShebratHostSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var defaultValues = LoggingCliUtils.CreateDefaultValues(settings);
        var argumentValues = LoggingCliUtils.ReadValues(args, defaultValues, out var errors);

        // Later sources win
        builder.Configuration.Sources.Insert(0, new MemoryConfigurationSource { InitialData = InLoggingSection(defaultValues) });
        builder.Configuration.AddInMemoryCollection(InLoggingSection(argumentValues));
        ConfigureLogging(builder.Logging);

        if (errors.Count > 0)
        {
            // There is no host to log yet. Disposing the factory writes out all messages
            using var bootstrapLoggerFactory = LoggerFactory.Create(ConfigureLogging);
            LogUtils.LogListWithPrefixes(bootstrapLoggerFactory.CreateLogger(typeof(ShebratLoggingExtensions)), "Skipped a command line option: ", errors);
        }
        return builder;

        void ConfigureLogging(ILoggingBuilder logging)
        {
            logging.AddConfiguration(builder.Configuration.GetSection(LoggingSection)).AddConsole().AddDebug();
        }
    }

    private const string LoggingSection = "Logging";

    private static Dictionary<string, string?> InLoggingSection(Dictionary<string, string?> values)
    {
        return values.ToDictionary(pair => ConfigurationPath.Combine(LoggingSection, pair.Key), pair => pair.Value);
    }
}
