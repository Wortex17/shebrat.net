using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;

namespace Shebrat.Core.Logging;

public static class LogUtils
{
    public static void LogListWithPrefixes(ILogger logger, string prefix, IEnumerable<string> strs)
    {
        foreach (var str in strs)
            logger.LogWarning("{Prefix}{Str}", prefix, str);
    }
    
    public static void LogHostProcessStart(ILogger logger, Assembly hostAssembly, IReadOnlyList<string> args)
    {
        var coreAssembly = typeof(LogUtils).Assembly;
        logger.LogInformation("Starting Host {HostName} {HostVersion} with Core {CoreName} {CoreVersion}",
            hostAssembly.GetName().Name, GetVersion(hostAssembly), coreAssembly.GetName(), GetVersion(coreAssembly));
        logger.LogInformation("Running on {FrameworkDescription} ({RuntimeIdentifier}), {OSDescription}",
            RuntimeInformation.FrameworkDescription, RuntimeInformation.RuntimeIdentifier, RuntimeInformation.OSDescription);
        logger.LogDebug("Process {ProcessId} in {WorkingDirectory}, started from {BaseDirectory}",
            Environment.ProcessId, Environment.CurrentDirectory, AppContext.BaseDirectory);
        logger.LogDebug("Command line arguments: {Arguments}", args);
    }

    /// <summary>
    /// The informational version, eg. <c>1.0.0+abc123</c>, or the assembly version if there is none
    /// </summary>
    public static string GetVersion(Assembly assembly)
    {
        return assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
               ?? assembly.GetName().Version?.ToString()
               ?? "unknown";
    }
}