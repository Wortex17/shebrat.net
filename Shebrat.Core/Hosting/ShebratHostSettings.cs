using Microsoft.Extensions.Logging;

namespace Shebrat.Core.Hosting;

/// <param name="EngineName">The name of the Engine the Host belongs to; names the folders of its stored settings and sessions.
/// If it cannot name a folder, only the settings packaged with the Host are loaded, and neither settings nor sessions are stored.</param>
/// <param name="ProfileEnvironmentVariable">The environment variable that may choose the Profile, eg. <c>SAMPLE_PROFILE</c>;
/// the command line option <c>--profile</c> overrides it. Without one, no environment variable chooses the Profile.</param>
public sealed record ShebratHostSettings(
    string EngineName,
    IReadOnlyDictionary<string, string?>? LoggingDefaults = null,
    LogLevel StandardErrorThreshold = LogLevel.Error,
    string? ProfileEnvironmentVariable = null);
