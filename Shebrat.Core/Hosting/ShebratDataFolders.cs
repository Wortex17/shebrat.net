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
    public const string HostStateFileName = "host-state.json";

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
    /// The data of the system user, their settings as well as their sessions, kept on the machine:
    /// <c>%LOCALAPPDATA%</c> on Windows, <c>$XDG_DATA_HOME</c> on Linux (default <c>~/.local/share</c>)
    /// </summary>
    public static string GetUserDataPath()
    {
        // Settings and session state are kept together, as the line between them is blurry, eg. for the size of a window.
        // Roaming would copy only the settings to other machines, without the sessions they belong with.
        // By default, .NET returns an empty path if the folder does not exist yet, as ~/.local/share on a fresh Linux account.
        return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);
    }
}