using System.IO.Abstractions;

namespace Shebrat.Core.Sessions;

/// <summary>
/// Locks a Profile by keeping its lock file open without sharing it, see <see cref="IProfileDataLocationProviderService.TryGetLockFilePath"/>
/// </summary>
public class ProfileLockService(IFileSystem fileSystem, IProfileDataLocationProviderService locationProvider) : IProfileLockService
{
    public IDisposable? Lock(string profileName)
    {
        if (!locationProvider.TryGetLockFilePath(profileName, out var lockFilePath))
            return null;
        fileSystem.Directory.CreateDirectory(fileSystem.Path.GetDirectoryName(lockFilePath)!);
        try
        {
            // The file is kept after the lock is released: deleting it could remove the file another process has just locked
            return fileSystem.FileStream.New(lockFilePath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException exception)
        {
            throw new ProfileLockedException(profileName, lockFilePath, exception);
        }
    }

    public bool IsLocked(string profileName)
    {
        if (!locationProvider.TryGetLockFilePath(profileName, out var lockFilePath))
            return false;
        try
        {
            // Opening the file the way a lock does only fails while another lock holds it; it is closed again right away
            using var _ = fileSystem.FileStream.New(lockFilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            return false;
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return false;
        }
        catch (IOException)
        {
            return true;
        }
        // A lock file that cannot be written cannot be locked by anyone else either
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}