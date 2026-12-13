using System.Diagnostics.CodeAnalysis;
using System.IO.Abstractions;
using Microsoft.Extensions.Hosting;
using Shebrat.Core.Hosting;
using Shebrat.Core.Sessions;
using Shebrat.Core.Settings.Defaults;

namespace Shebrat.Core.Settings.Persistence;

/// <summary>
/// Stores the default layers as <c>docs/ApplicationStructure.md</c> describes, in the data folders of the system, of the system user and of the Profile:
/// <list type="bullet">
/// <item><see cref="DefaultSettingLayerNames.HostPackage"/> in <c>&lt;folder of the executable&gt;/settings.json</c></item>
/// <item><see cref="DefaultSettingLayerNames.EngineSystem"/> in <c>&lt;system data&gt;/&lt;engine&gt;/settings.json</c></item>
/// <item><see cref="DefaultSettingLayerNames.EngineUser"/> in <c>&lt;user data&gt;/&lt;engine&gt;/settings.json</c></item>
/// <item><see cref="DefaultSettingLayerNames.HostSystem"/> in <c>&lt;system data&gt;/&lt;engine&gt;/hosts/&lt;host&gt;/settings.json</c></item>
/// <item><see cref="DefaultSettingLayerNames.HostUser"/> in <c>&lt;user data&gt;/&lt;engine&gt;/hosts/&lt;host&gt;/settings.json</c></item>
/// <item><see cref="DefaultSettingLayerNames.EngineProfile"/> in the settings file of the <see cref="IHostRuntimeSession.EngineSession"/></item>
/// <item><see cref="DefaultSettingLayerNames.HostProfile"/> in the settings file of the <see cref="IHostRuntimeSession.HostSession"/></item>
/// </list>
/// See <see cref="ShebratDataFolders"/> for the data folders of the system and of the system user.
/// The Host is named by <see cref="IHostEnvironment.ApplicationName"/>, the names of the Engine and the Host are lowercase in paths.
/// Other layers are not stored.
/// </summary>
public class SettingsPersistenceLocatorService : ISettingsPersistenceLocatorService
{
    /// <param name="engineName">Names the folders of the Engine. Without a usable one, only <see cref="DefaultSettingLayerNames.HostPackage"/> is stored.</param>
    /// <param name="hostRuntimeSession">Knows where the Profile keeps its settings. Without one, the Profile layers are not stored.</param>
    public SettingsPersistenceLocatorService(IFileSystem fileSystem, IHostEnvironment hostEnvironment, string? engineName, IHostRuntimeSession? hostRuntimeSession = null)
    {
        _fileSystem = fileSystem;
        _engineFolderName = ShebratDataFolders.ToFolderName(fileSystem, engineName);
        _hostFolderName = ShebratDataFolders.ToFolderName(fileSystem, hostEnvironment.ApplicationName);
        _packagePath = AppContext.BaseDirectory;
        _userDataPath = ShebratDataFolders.GetUserDataPath();
        _systemDataPath = ShebratDataFolders.GetSystemDataPath();
        _hostRuntimeSession = hostRuntimeSession;
    }

    public bool TryGetLayerFilePath(string layerName, [NotNullWhen(true)] out string? filePath)
    {
        ArgumentNullException.ThrowIfNull(layerName);
        filePath = layerName switch
        {
            DefaultSettingLayerNames.HostPackage => CombineIfAvailable(_packagePath),
            DefaultSettingLayerNames.EngineSystem => CombineIfAvailable(_systemDataPath, _engineFolderName),
            DefaultSettingLayerNames.EngineUser => CombineIfAvailable(_userDataPath, _engineFolderName),
            DefaultSettingLayerNames.HostSystem => CombineIfAvailable(_systemDataPath, _engineFolderName, ShebratDataFolders.HostsFolderName, _hostFolderName),
            DefaultSettingLayerNames.HostUser => CombineIfAvailable(_userDataPath, _engineFolderName, ShebratDataFolders.HostsFolderName, _hostFolderName),
            DefaultSettingLayerNames.EngineProfile => _hostRuntimeSession?.EngineSession.Locations?.SettingsFilePath,
            DefaultSettingLayerNames.HostProfile => _hostRuntimeSession?.HostSession.Locations?.SettingsFilePath,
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
        return _fileSystem.Path.Combine([dataPath, .. folders!, ShebratDataFolders.SettingsFileName]);
    }

    private readonly IFileSystem _fileSystem;
    private readonly string? _engineFolderName;
    private readonly string? _hostFolderName;
    private readonly string _packagePath;
    private readonly string _userDataPath;
    private readonly string _systemDataPath;
    private readonly IHostRuntimeSession? _hostRuntimeSession;
}