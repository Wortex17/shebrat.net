using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;

namespace Shebrat.Core.Logging;

public static class LoggingCliUtils
{
    /// <summary>
    /// Reads the logging options from <paramref name="args"/>. Arguments it does not know are skipped, as they belong to the client.
    /// </summary>
    /// <param name="defaultValues">Keys of the section the client sets unless <paramref name="args"/> do, eg. <c>LogLevel:Avalonia</c> to keep a chatty library quiet</param>
    /// <param name="errors">One message per invalid option; the option is skipped</param>
    /// <returns>The <c>Logging</c> section, with keys relative to it, eg. <c>LogLevel:Default</c></returns>
    public static IConfiguration ReadConfiguration(IReadOnlyList<string> args, IReadOnlyDictionary<string, string?>? defaultValues, out List<string> errors)
    {
        errors = [];
        var values = new Dictionary<string, string?>(BaseValues, StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in defaultValues ?? new Dictionary<string, string?>())
            values[key] = value;
        for (var index = 0; index < args.Count; index++)
        {
            var arg = args[index];
            if (arg == LogLevelOption)
            {
                if (index + 1 < args.Count)
                    AddValue(values, DefaultLevelKey, args[++index], LogLevelOption, errors);
                else
                    errors.Add($"{LogLevelOption} needs a value: {string.Join(", ", Enum.GetNames<LogLevel>())}");
                continue;
            }
            if (!arg.StartsWith(SectionPrefix, StringComparison.OrdinalIgnoreCase))
                continue;

            var separatorIndex = arg.IndexOf('=');
            if (separatorIndex >= 0)
                AddValue(values, arg[SectionPrefix.Length..separatorIndex], arg[(separatorIndex + 1)..], arg, errors);
            else if (index + 1 < args.Count)
                AddValue(values, arg[SectionPrefix.Length..], args[++index], arg, errors);
            else
                errors.Add($"{arg} needs a value, eg. {arg}=Debug");
        }
        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }
    
    private const string LogLevelOption = "--log-level";
    private const string SectionPrefix = "--Logging:";
    private const string DefaultLevelKey = "LogLevel:Default";

    // EMulates the Logging section of an appsettings.json
    private static readonly Dictionary<string, string?> BaseValues = new()
    {
        [DefaultLevelKey] = nameof(LogLevel.Information),
        ["Console:FormatterName"] = ConsoleFormatterNames.Simple,
        ["Console:FormatterOptions:SingleLine"] = "true",
        ["Console:FormatterOptions:TimestampFormat"] = "HH:mm:ss.fff ",
    };

    private static void AddValue(Dictionary<string, string?> values, string key, string value, string option, List<string> errors)
    {
        if (key.Length == 0 || key.EndsWith(':'))
        {
            errors.Add($"{option} needs a key after {SectionPrefix}, eg. {SectionPrefix}LogLevel:Default=Debug");
            return;
        }
        // Levels are checked here, as the logger factory would throw on the first message of the category instead
        var isLevel = key.StartsWith("LogLevel:", StringComparison.OrdinalIgnoreCase) || key.Contains(":LogLevel:", StringComparison.OrdinalIgnoreCase);
        if (isLevel && !(Enum.TryParse<LogLevel>(value, ignoreCase: true, out var level) && Enum.IsDefined(level) && !int.TryParse(value, out _)))
        {
            errors.Add($"{option}: '{value}' is no log level. Use one of {string.Join(", ", Enum.GetNames<LogLevel>())}.");
            return;
        }
        values[key] = value;
    }
}