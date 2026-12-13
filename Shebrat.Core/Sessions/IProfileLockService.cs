namespace Shebrat.Core.Sessions;

/// <summary>
/// Locks the Profiles, so only one <see cref="IHostRuntimeSession"/> writes to a Profile at a time, see <c>docs/ApplicationStructure.md</c>.
/// A lock is held until it is disposed; if the process ends, the operating system releases it.
/// </summary>
public interface IProfileLockService
{
    /// <returns>The lock, held until it is disposed; <c>null</c> if the Profile has no place to keep its data, so there is nothing to lock</returns>
    /// <exception cref="ProfileLockedException">Another <see cref="IHostRuntimeSession"/> holds the Profile</exception>
    public IDisposable? Lock(string profileName);

    /// <summary>
    /// Whether a <see cref="IHostRuntimeSession"/> holds the Profile, of this process or another one
    /// </summary>
    public bool IsLocked(string profileName);
}