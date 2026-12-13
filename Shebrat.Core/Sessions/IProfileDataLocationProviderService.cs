using System.Diagnostics.CodeAnalysis;

namespace Shebrat.Core.Sessions;

/// <summary>
/// Decides where the Profiles keep their data: their settings, their sessions and their caches
/// </summary>
public interface IProfileDataLocationProviderService
{
    /// <summary>
    /// The locations of the Profile's data for all Hosts of the Engine, where the <see cref="IEngineSession"/> lives
    /// </summary>
    /// <returns><c>false</c> if the Profile has no place to keep this data, so it only lives in memory</returns>
    public bool TryGetEngineLocations(string profileName, [NotNullWhen(true)] out ProfileDataLocations? locations);

    /// <summary>
    /// The locations of the Profile's data for the running Host, where the <see cref="IHostSession"/> lives
    /// </summary>
    /// <returns><c>false</c> if the Profile has no place to keep this data, so it only lives in memory</returns>
    public bool TryGetHostLocations(string profileName, [NotNullWhen(true)] out ProfileDataLocations? locations);

    /// <summary>
    /// The locations of the Profile's data for any Host of the Engine, eg. one found by <see cref="FindHostNames"/>
    /// </summary>
    /// <returns><c>false</c> if the Profile has no place to keep this data</returns>
    public bool TryGetHostLocations(string profileName, string hostName, [NotNullWhen(true)] out ProfileDataLocations? locations);

    /// <summary>
    /// The file that locks the whole Profile while a <see cref="IHostRuntimeSession"/> runs in it, see <see cref="IProfileLockService"/>
    /// </summary>
    /// <returns><c>false</c> if the Profile has no place to keep its data, so there is nothing to lock</returns>
    public bool TryGetLockFilePath(string profileName, [NotNullWhen(true)] out string? lockFilePath);

    /// <summary>
    /// The file of the running Host's state across its Profiles, eg. the Profile it ran in last; see <see cref="PersistedHostState"/>
    /// </summary>
    /// <returns><c>false</c> if the Host has no place to keep its data</returns>
    public bool TryGetHostStateFilePath([NotNullWhen(true)] out string? filePath);

    /// <summary>
    /// Finds the Profiles that keep data, eg. their settings or sessions
    /// </summary>
    /// <returns>The names of the Profiles, sorted</returns>
    public IReadOnlyList<string> FindProfileNames();

    /// <summary>
    /// Finds the Hosts that keep data in the Profile, eg. their settings or sessions
    /// </summary>
    /// <returns>The names of the Hosts, sorted</returns>
    public IReadOnlyList<string> FindHostNames(string profileName);
}