using System.IO.Abstractions;

namespace Shebrat.Core.Hosting;

/// <summary>
/// Names the folders and files that the stored settings and the sessions share, as <c>docs/ApplicationStructure.md</c> describes
/// </summary>
public static class ShebratDataFolders
{
    public const string HostsFolderName = "hosts";
    public const string ProfilesFolderName = "profiles";
    public const string SettingsFileName = "settings.json";
    public const string SessionFileName = "session.json";
    public const string ProfileLockFileName = "profile.lock";

    /// <returns>The lowercase name, or <c>null</c> if it cannot name a folder</returns>
    public static string? ToFolderName(IFileSystem fileSystem, string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || name is "." or ".." || name.IndexOfAny(fileSystem.Path.GetInvalidFileNameChars()) >= 0)
            return null;
        return name.ToLowerInvariant();
    }

    /// <summary>
    /// The machine-wide data: <c>%ProgramData%</c> on Windows, <c>/etc</c> on Linux
    /// </summary>
    public static string GetSystemDataPath()
    {
        // .NET maps the common application data to /usr/share on Linux, which holds read-only data that packages install;
        // system-wide settings belong in /etc
        return OperatingSystem.IsLinux() ? "/etc" : Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
    }

    /// <summary>
    /// The data of the system user, eg. their settings: <c>%APPDATA%</c> on Windows, <c>$XDG_CONFIG_HOME</c> on Linux
    /// </summary>
    public static string GetUserDataPath()
    {
        return Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    }

    /// <summary>
    /// The state of the system user that stays on the machine, eg. their sessions: <c>%LOCALAPPDATA%</c> on Windows, <c>$XDG_STATE_HOME</c> on Linux
    /// </summary>
    public static string GetUserStatePath()
    {
        if (!OperatingSystem.IsLinux())
            return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        // The XDG specification ignores relative paths, as does .NET for the other XDG folders
        var stateHome = Environment.GetEnvironmentVariable("XDG_STATE_HOME");
        if (!string.IsNullOrEmpty(stateHome) && Path.IsPathRooted(stateHome))
            return stateHome;
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return string.IsNullOrEmpty(home) ? string.Empty : Path.Combine(home, ".local", "state");
    }
}