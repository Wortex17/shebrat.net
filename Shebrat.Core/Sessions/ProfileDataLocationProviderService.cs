using System.Diagnostics.CodeAnalysis;
using System.IO.Abstractions;
using Microsoft.Extensions.Hosting;
using Shebrat.Core.Hosting;

namespace Shebrat.Core.Sessions;

/// <summary>
/// Keeps the data of the Profiles as <c>docs/ApplicationStructure.md</c> describes:
/// <list type="bullet">
/// <item>For all Hosts of the Engine in <c>&lt;user data&gt;/&lt;engine&gt;/profiles/&lt;profile&gt;/</c></item>
/// <item>For the running Host in the <c>hosts/&lt;host&gt;/</c> folder below it</item>
/// </list>
/// Each folder keeps the settings and the session together; the lock of the Profile is in its folder for all Hosts.
/// The state of the Host across its Profiles is kept in <c>&lt;user data&gt;/&lt;engine&gt;/hosts/&lt;host&gt;/</c>.
/// See <see cref="ShebratDataFolders"/> for the folders and files.
/// The Host is named by <see cref="IHostEnvironment.ApplicationName"/>; the names of the Engine, the Host and the Profile are lowercase in paths,
/// so the names that are found are the lowercase ones.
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

    public bool TryGetHostLocations(string profileName, string hostName, [NotNullWhen(true)] out ProfileDataLocations? locations)
    {
        ArgumentNullException.ThrowIfNull(hostName);
        locations = CreateLocationsIfAvailable(profileName, ShebratDataFolders.HostsFolderName, ShebratDataFolders.ToFolderName(_fileSystem, hostName));
        return locations is not null;
    }

    public bool TryGetLockFilePath(string profileName, [NotNullWhen(true)] out string? lockFilePath)
    {
        lockFilePath = TryGetEngineLocations(profileName, out var locations)
            ? _fileSystem.Path.Combine(locations.FolderPath, ShebratDataFolders.ProfileLockFileName)
            : null;
        return lockFilePath is not null;
    }

    public bool TryGetHostStateFilePath([NotNullWhen(true)] out string? filePath)
    {
        // Beside the settings of the HostUser layer, as it belongs to the Host and not to one of its Profiles
        filePath = string.IsNullOrEmpty(_userDataPath) || _engineFolderName is null || _hostFolderName is null
            ? null
            : _fileSystem.Path.Combine(_userDataPath, _engineFolderName, ShebratDataFolders.HostsFolderName, _hostFolderName, ShebratDataFolders.HostStateFileName);
        return filePath is not null;
    }

    public IReadOnlyList<string> FindProfileNames()
    {
        if (string.IsNullOrEmpty(_userDataPath) || _engineFolderName is null)
            return [];
        return FindFolderNames(_fileSystem.Path.Combine(_userDataPath, _engineFolderName, ShebratDataFolders.ProfilesFolderName));
    }

    public IReadOnlyList<string> FindHostNames(string profileName)
    {
        if (!TryGetEngineLocations(profileName, out var locations))
            return [];
        return FindFolderNames(_fileSystem.Path.Combine(locations.FolderPath, ShebratDataFolders.HostsFolderName));
    }

    /// <returns>The sorted names of the folders in <paramref name="parentPath"/> that are written as this service names folders</returns>
    private List<string> FindFolderNames(string parentPath)
    {
        try
        {
            if (!_fileSystem.Directory.Exists(parentPath))
                return [];
            return _fileSystem.Directory.EnumerateDirectories(parentPath)
                .Select(path => _fileSystem.Path.GetFileName(path))
                // Folders named otherwise, eg. in uppercase by hand, were not created here and would not be found again by their name on every system
                .Where(name => ShebratDataFolders.ToFolderName(_fileSystem, name) == name)
                .Order(StringComparer.Ordinal)
                .ToList();
        }
        // Folders that cannot be listed hold no data to find
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <param name="folders">The folders below the Profile's folders; a missing one makes the locations unavailable</param>
    private ProfileDataLocations? CreateLocationsIfAvailable(string profileName, params string?[] folders)
    {
        ArgumentNullException.ThrowIfNull(profileName);
        var profileFolderName = ShebratDataFolders.ToFolderName(_fileSystem, profileName);
        if (string.IsNullOrEmpty(_userDataPath) || _engineFolderName is null || profileFolderName is null || folders.Any(folder => folder is null))
            return null;

        var folderPath = _fileSystem.Path.Combine([_userDataPath, _engineFolderName, ShebratDataFolders.ProfilesFolderName, profileFolderName, .. folders!]);
        return new ProfileDataLocations(
            folderPath,
            _fileSystem.Path.Combine(folderPath, ShebratDataFolders.SettingsFileName),
            _fileSystem.Path.Combine(folderPath, ShebratDataFolders.SessionFileName));
    }

    private readonly IFileSystem _fileSystem;
    private readonly string? _engineFolderName;
    private readonly string? _hostFolderName;
    private readonly string _userDataPath;
}