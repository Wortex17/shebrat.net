using Microsoft.Extensions.Logging;

namespace Shebrat.Core.Hosting;

public sealed record ShebratHostSettings(
    IReadOnlyDictionary<string, string?>? LoggingDefaults = null,
    LogLevel StandardErrorThreshold = LogLevel.Error)
{
    public static ShebratHostSettings Default { get; } = new();
}
