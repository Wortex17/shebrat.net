namespace Shebrat.Core.Sessions;

/// <summary>
/// Another <see cref="IHostRuntimeSession"/> holds the Profile, see <see cref="IProfileLockService"/>
/// </summary>
public class ProfileLockedException(string profileName, string lockFilePath, Exception? innerException = null)
    : InvalidOperationException($"The Profile '{profileName}' is used by another Host Runtime Session, which holds its lock file '{lockFilePath}'", innerException)
{
    public string ProfileName { get; } = profileName;

    public string LockFilePath { get; } = lockFilePath;
}