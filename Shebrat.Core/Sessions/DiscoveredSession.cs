namespace Shebrat.Core.Sessions;

/// <summary>
/// A persisted session found in the places of a Profile, read without continuing it
/// </summary>
/// <param name="ProfileName">The name of the Profile</param>
/// <param name="Locations">Where the Profile keeps the data of the session</param>
/// <param name="Info">What the session file stores; <c>null</c> if there is no session file, or it could not be read</param>
/// <param name="ReadError">Why the session file could not be read</param>
/// <param name="IsCurrent">Whether the <see cref="IHostRuntimeSession"/> of this process continues the session.</param>
/// <remarks>Whether another process uses the session shows only for the whole Profile, see <see cref="DiscoveredEngineSession.IsLocked"/>.</remarks>
public abstract record DiscoveredSessionBase(string ProfileName, ProfileDataLocations Locations, PersistedSessionInfo? Info, string? ReadError, bool IsCurrent);

/// <summary>
/// The <see cref="IEngineSession"/> of a Profile
/// </summary>
/// <param name="IsLocked">Whether a <see cref="IHostRuntimeSession"/> holds the Profile, of this process or another one, see <see cref="IProfileLockService"/></param>
public sealed record DiscoveredEngineSession(string ProfileName, ProfileDataLocations Locations, PersistedSessionInfo? Info, string? ReadError, bool IsCurrent, bool IsLocked)
    : DiscoveredSessionBase(ProfileName, Locations, Info, ReadError, IsCurrent);

/// <summary>
/// The <see cref="IHostSession"/> of a Host in a Profile
/// </summary>
/// <param name="HostName">The name of the Host, as found in its folders</param>
public sealed record DiscoveredHostSession(string ProfileName, string HostName, ProfileDataLocations Locations, PersistedSessionInfo? Info, string? ReadError, bool IsCurrent)
    : DiscoveredSessionBase(ProfileName, Locations, Info, ReadError, IsCurrent);

/// <summary>
/// The persisted sessions found by <see cref="IShebratSessionManager.DiscoverSessions"/>.
/// A Host session belongs to the Engine session of the same <see cref="DiscoveredSessionBase.ProfileName"/>.
/// </summary>
/// <param name="EngineSessions">One per Profile that keeps state, sorted by Profile</param>
/// <param name="HostSessions">One per Host that keeps state in a Profile, sorted by Profile and Host</param>
public sealed record DiscoveredSessions(IReadOnlyList<DiscoveredEngineSession> EngineSessions, IReadOnlyList<DiscoveredHostSession> HostSessions)
{
    /// <returns>The Host sessions in the Profile of <paramref name="engineSession"/>, sorted by Host</returns>
    public IEnumerable<DiscoveredHostSession> GetHostSessions(DiscoveredEngineSession engineSession)
    {
        ArgumentNullException.ThrowIfNull(engineSession);
        return HostSessions.Where(hostSession => hostSession.ProfileName == engineSession.ProfileName);
    }
}