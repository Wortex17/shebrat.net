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
}