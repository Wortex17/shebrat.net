using System.Diagnostics.CodeAnalysis;
using System.IO.Abstractions;
using Microsoft.Extensions.Hosting;
using Shebrat.Core.Settings.Defaults;

namespace Shebrat.Core.Settings.Persistence;

/// <summary>
/// Stores the default layers as <c>docs/ApplicationStructure.md</c> describes, in the data folders of the system and of the system user:
/// <list type="bullet">
/// <item><see cref="DefaultSettingLayerNames.HostPackage"/> in <c>&lt;folder of the executable&gt;/settings.json</c></item>
/// <item><see cref="DefaultSettingLayerNames.EngineSystem"/> in <c>&lt;system data&gt;/&lt;engine&gt;/settings.json</c></item>
/// <item><see cref="DefaultSettingLayerNames.EngineUser"/> in <c>&lt;user data&gt;/&lt;engine&gt;/settings.json</c></item>
/// <item><see cref="DefaultSettingLayerNames.HostSystem"/> in <c>&lt;system data&gt;/&lt;engine&gt;/hosts/&lt;host&gt;/settings.json</c></item>
/// <item><see cref="DefaultSettingLayerNames.HostUser"/> in <c>&lt;user data&gt;/&lt;engine&gt;/hosts/&lt;host&gt;/settings.json</c></item>
/// <item><see cref="DefaultSettingLayerNames.EngineProfile"/> in <c>&lt;user data&gt;/&lt;engine&gt;/profiles/&lt;profile&gt;/settings.json</c></item>
/// <item><see cref="DefaultSettingLayerNames.HostProfile"/> in <c>&lt;user data&gt;/&lt;engine&gt;/profiles/&lt;profile&gt;/hosts/&lt;host&gt;/settings.json</c></item>
/// </list>
/// The system data are <c>%ProgramData%</c> on Windows and <c>/etc</c> on Linux, the user data <see cref="Environment.SpecialFolder.ApplicationData"/>.
/// The Host is named by <see cref="IHostEnvironment.ApplicationName"/>, the names of the Engine and the Host are lowercase in paths.
/// Other layers are not stored.
/// </summary>
public class SettingsPersistenceLocatorService : ISettingsPersistenceLocatorService
{
    public const string HostsFolderName = "hosts";
    public const string ProfilesFolderName = "profiles";
    public const string SettingsFileName = "settings.json";

    /// <summary>
    /// The Profile used until Profiles can be chosen
    /// </summary>
    public const string DefaultProfileName = "default";

    /// <param name="engineName">Names the folders of the Engine. Without a usable one, only <see cref="DefaultSettingLayerNames.HostPackage"/> is stored.</param>
    public SettingsPersistenceLocatorService(IFileSystem fileSystem, IHostEnvironment hostEnvironment, string? engineName)
    {
        _fileSystem = fileSystem;
        _engineFolderName = ToFolderName(engineName);
        _hostFolderName = ToFolderName(hostEnvironment.ApplicationName);
        _packagePath = AppContext.BaseDirectory;
        _userDataPath = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        _systemDataPath = GetSystemDataPath();
    }

    public bool TryGetLayerFilePath(string layerName, [NotNullWhen(true)] out string? filePath)
    {
        ArgumentNullException.ThrowIfNull(layerName);
        filePath = layerName switch
        {
            DefaultSettingLayerNames.HostPackage => CombineIfAvailable(_packagePath),
            DefaultSettingLayerNames.EngineSystem => CombineIfAvailable(_systemDataPath, _engineFolderName),
            DefaultSettingLayerNames.EngineUser => CombineIfAvailable(_userDataPath, _engineFolderName),
            DefaultSettingLayerNames.HostSystem => CombineIfAvailable(_systemDataPath, _engineFolderName, HostsFolderName, _hostFolderName),
            DefaultSettingLayerNames.HostUser => CombineIfAvailable(_userDataPath, _engineFolderName, HostsFolderName, _hostFolderName),
            DefaultSettingLayerNames.EngineProfile => CombineIfAvailable(_userDataPath, _engineFolderName, ProfilesFolderName, DefaultProfileName),
            DefaultSettingLayerNames.HostProfile => CombineIfAvailable(_userDataPath, _engineFolderName, ProfilesFolderName, DefaultProfileName, HostsFolderName, _hostFolderName),
            _ => null,
        };
        return filePath is not null;
    }

    /// <param name="folders">The folders below <paramref name="dataPath"/>; a missing one makes the path unavailable</param>
    /// <returns><c>null</c> if the system has no such data folder, or the Engine or the Host has no usable name</returns>
    private string? CombineIfAvailable(string dataPath, params string?[] folders)
    {
        if (string.IsNullOrEmpty(dataPath) || folders.Any(folder => folder is null))
            return null;
        return _fileSystem.Path.Combine([dataPath, .. folders!, SettingsFileName]);
    }

    /// <returns>The lowercase name, or <c>null</c> if it cannot name a folder</returns>
    private string? ToFolderName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || name is "." or ".." || name.IndexOfAny(_fileSystem.Path.GetInvalidFileNameChars()) >= 0)
            return null;
        return name.ToLowerInvariant();
    }

    private static string GetSystemDataPath()
    {
        // .NET maps the common application data to /usr/share on Linux, which holds read-only data that packages install;
        // system-wide settings belong in /etc
        return OperatingSystem.IsLinux() ? "/etc" : Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
    }

    private readonly IFileSystem _fileSystem;
    private readonly string? _engineFolderName;
    private readonly string? _hostFolderName;
    private readonly string _packagePath;
    private readonly string _userDataPath;
    private readonly string _systemDataPath;
}