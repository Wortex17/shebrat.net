using System.Diagnostics.CodeAnalysis;
using System.IO.Abstractions;
using Microsoft.Extensions.Hosting;
using Shebrat.Core.Settings.Defaults;

namespace Shebrat.Core.Settings.Persistence;

/// <summary>
/// Stores the default layers in the data folders of the system user (<see cref="Environment.SpecialFolder.ApplicationData"/>)
/// and of the system (<see cref="Environment.SpecialFolder.CommonApplicationData"/>):
/// <list type="bullet">
/// <item><see cref="DefaultSettingLayerNames.SystemProfile"/> in <c>&lt;user data&gt;/shebrat/settings.json</c></item>
/// <item><see cref="DefaultSettingLayerNames.HostUser"/> in <c>&lt;user data&gt;/shebrat/hosts/&lt;host&gt;/settings.json</c></item>
/// <item><see cref="DefaultSettingLayerNames.HostGlobal"/> in <c>&lt;system data&gt;/shebrat/hosts/&lt;host&gt;/settings.json</c></item>
/// </list>
/// The host is named by <see cref="IHostEnvironment.ApplicationName"/>. Other layers are not stored.
/// </summary>
public class SettingsPersistenceLocatorService : ISettingsPersistenceLocatorService
{
    public const string RootFolderName = "shebrat";
    public const string HostsFolderName = "hosts";
    public const string SettingsFileName = "settings.json";

    public SettingsPersistenceLocatorService(IFileSystem fileSystem, IHostEnvironment hostEnvironment)
    {
        _fileSystem = fileSystem;
        _hostName = hostEnvironment.ApplicationName;
        _userDataPath = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        _systemDataPath = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
    }

    public bool TryGetLayerFilePath(string layerName, [NotNullWhen(true)] out string? filePath)
    {
        ArgumentNullException.ThrowIfNull(layerName);
        filePath = layerName switch
        {
            DefaultSettingLayerNames.SystemProfile => CombineIfAvailable(_userDataPath, null),
            DefaultSettingLayerNames.HostUser => CombineIfAvailable(_userDataPath, _hostName),
            DefaultSettingLayerNames.HostGlobal => CombineIfAvailable(_systemDataPath, _hostName),
            _ => null,
        };
        return filePath is not null;
    }

    /// <param name="hostName">The host whose own folder to use, or <c>null</c> for the folder shared by all hosts</param>
    /// <returns><c>null</c> if the system has no such data folder or the host has no usable name</returns>
    private string? CombineIfAvailable(string dataPath, string? hostName)
    {
        if (string.IsNullOrEmpty(dataPath))
            return null;
        if (hostName is null)
            return _fileSystem.Path.Combine(dataPath, RootFolderName, SettingsFileName);
        if (string.IsNullOrWhiteSpace(hostName) || hostName.IndexOfAny(_fileSystem.Path.GetInvalidFileNameChars()) >= 0)
            return null;
        return _fileSystem.Path.Combine(dataPath, RootFolderName, HostsFolderName, hostName, SettingsFileName);
    }

    private readonly IFileSystem _fileSystem;
    private readonly string _hostName;
    private readonly string _userDataPath;
    private readonly string _systemDataPath;
}