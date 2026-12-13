using Microsoft.Extensions.Logging;

namespace Shebrat.Core.Hosting;

/// <param name="EngineName">The name of the Engine the Host belongs to; names the folders of its stored settings.
/// Without one, only the settings packaged with the Host are loaded, and none are stored.</param>
public sealed record ShebratHostSettings(
    IReadOnlyDictionary<string, string?>? LoggingDefaults = null,
    LogLevel StandardErrorThreshold = LogLevel.Error,
    string? EngineName = null)
{
    public static ShebratHostSettings Default { get; } = new();
}
