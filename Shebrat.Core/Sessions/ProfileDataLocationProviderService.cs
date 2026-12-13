using System.Diagnostics.CodeAnalysis;
using System.IO.Abstractions;
using Microsoft.Extensions.Hosting;
using Shebrat.Core.Hosting;

namespace Shebrat.Core.Sessions;

/// <summary>
/// Keeps the data of the Profiles as <c>docs/ApplicationStructure.md</c> describes:
/// <list type="bullet">
/// <item>For all Hosts of the Engine in <c>&lt;user data&gt;/&lt;engine&gt;/profiles/&lt;profile&gt;/</c> and <c>&lt;user state&gt;/&lt;engine&gt;/profiles/&lt;profile&gt;/</c></item>
/// <item>For the running Host in the <c>hosts/&lt;host&gt;/</c> folders below them</item>
/// </list>
/// The settings are kept in the data folders, the sessions in the state folders; see <see cref="ShebratDataFolders"/> for both.
/// The Host is named by <see cref="IHostEnvironment.ApplicationName"/>; the names of the Engine, the Host and the Profile are lowercase in paths.
/// </summary>
public class ProfileDataLocationProviderService : IProfileDataLocationProviderService
{
    /// <param name="engineName">Names the folders of the Engine. Without a usable one, no Profile has a place to keep its data.</param>
    public ProfileDataLocationProviderService(IFileSystem fileSystem, IHostEnvironment hostEnvironment, string? engineName)
    {
        _fileSystem = fileSystem;
        _engineFolderName = ShebratDataFolders.ToFolderName(fileSystem, engineName);
        _hostFolderName = ShebratDataFolders.ToFolderName(fileSystem, hostEnvironment.ApplicationName);
        _userDataPath = ShebratDataFolders.GetUserDataPath();
        _userStatePath = ShebratDataFolders.GetUserStatePath();
    }

    public bool TryGetEngineLocations(string profileName, [NotNullWhen(true)] out ProfileDataLocations? locations)
    {
        locations = CreateLocationsIfAvailable(profileName);
        return locations is not null;
    }

    public bool TryGetHostLocations(string profileName, [NotNullWhen(true)] out ProfileDataLocations? locations)
    {
        locations = CreateLocationsIfAvailable(profileName, ShebratDataFolders.HostsFolderName, _hostFolderName);
        return locations is not null;
    }

    /// <param name="folders">The folders below the Profile's folders; a missing one makes the locations unavailable</param>
    private ProfileDataLocations? CreateLocationsIfAvailable(string profileName, params string?[] folders)
    {
        ArgumentNullException.ThrowIfNull(profileName);
        var profileFolderName = ShebratDataFolders.ToFolderName(_fileSystem, profileName);
        if (string.IsNullOrEmpty(_userDataPath) || string.IsNullOrEmpty(_userStatePath)
            || _engineFolderName is null || profileFolderName is null || folders.Any(folder => folder is null))
            return null;

        string[] profileFolders = [_engineFolderName, ShebratDataFolders.ProfilesFolderName, profileFolderName, .. folders!];
        var dataFolderPath = _fileSystem.Path.Combine([_userDataPath, .. profileFolders]);
        var stateFolderPath = _fileSystem.Path.Combine([_userStatePath, .. profileFolders]);
        return new ProfileDataLocations(
            dataFolderPath,
            stateFolderPath,
            _fileSystem.Path.Combine(dataFolderPath, ShebratDataFolders.SettingsFileName),
            _fileSystem.Path.Combine(stateFolderPath, ShebratDataFolders.SessionFileName));
    }

    private readonly IFileSystem _fileSystem;
    private readonly string? _engineFolderName;
    private readonly string? _hostFolderName;
    private readonly string _userDataPath;
    private readonly string _userStatePath;
}