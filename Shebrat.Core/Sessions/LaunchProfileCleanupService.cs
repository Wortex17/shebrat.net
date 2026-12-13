using System.IO.Abstractions;
using Microsoft.Extensions.Logging;

namespace Shebrat.Core.Sessions;

/// <summary>
/// Removes the temporary Profiles that are not locked, unless the launch turns it off by the command line option
/// <c>--clean-profiles=&lt;1|0|true|false&gt;</c>; it is on by default.
/// A Profile is locked while it is removed, so no <see cref="IHostRuntimeSession"/> can start in it meanwhile.
/// </summary>
public class LaunchProfileCleanupService : IProfileCleanupService
{
    public const string CleanProfilesOption = "--clean-profiles";

    /// <param name="locationProvider">Finds the Profiles and their lock files; without one, there are no Profiles to remove</param>
    public LaunchProfileCleanupService(IFileSystem fileSystem, ILogger<LaunchProfileCleanupService> logger,
        IProfileDataLocationProviderService? locationProvider, IReadOnlyList<string> args)
    {
        _fileSystem = fileSystem;
        _logger = logger;
        _locationProvider = locationProvider;
        _args = args;
        _isEnabled = new Lazy<bool>(ReadIsEnabled);
    }

    /// <summary>
    /// Whether the launch leaves the cleanup on; reading it logs the values that cannot turn it on or off
    /// </summary>
    public bool IsEnabled => _isEnabled.Value;

    public void CleanUpTemporaryProfiles()
    {
        if (!IsEnabled)
        {
            _logger.LogDebug("Skipped removing temporary Profiles, as {Option} turned it off", CleanProfilesOption);
            return;
        }
        if (_locationProvider is null)
            return;
        foreach (var profileName in _locationProvider.FindProfileNames().Where(LaunchProfileSelectorService.IsTemporaryProfileName))
            TryRemoveProfile(profileName);
    }

    private bool ReadIsEnabled()
    {
        var isEnabled = true;
        foreach (var arg in _args)
        {
            if (string.Equals(arg, CleanProfilesOption, StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("Skipped {Option}, as it needs a value, eg. {Option}=0", CleanProfilesOption, CleanProfilesOption);
                continue;
            }
            if (!arg.StartsWith(CleanProfilesOptionWithValue, StringComparison.OrdinalIgnoreCase))
                continue;
            var value = arg[CleanProfilesOptionWithValue.Length..];
            // Later arguments win, like for the other options
            if (TryParseSwitch(value, out var parsed))
                isEnabled = parsed;
            else
                _logger.LogWarning("Skipped {Option}={Value}, as it is none of 1, 0, true or false", CleanProfilesOption, value);
        }
        return isEnabled;
    }

    private static bool TryParseSwitch(string value, out bool isOn)
    {
        isOn = value is "1" || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
        return isOn || value is "0" || string.Equals(value, "false", StringComparison.OrdinalIgnoreCase);
    }

    private void TryRemoveProfile(string profileName)
    {
        if (!_locationProvider!.TryGetEngineLocations(profileName, out var locations)
            || !_locationProvider.TryGetLockFilePath(profileName, out var lockFilePath))
            return;
        Stream profileLock;
        try
        {
            // Locked like the lock service does; the lock file goes away with the lock, so no other run can lock it between the two
            profileLock = _fileSystem.FileStream.New(lockFilePath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 4096, FileOptions.DeleteOnClose);
        }
        catch (IOException)
        {
            _logger.LogDebug("Kept the temporary Profile {ProfileName}, as a Host Runtime Session runs in it", profileName);
            return;
        }
        catch (UnauthorizedAccessException exception)
        {
            _logger.LogWarning(exception, "Could not remove the temporary Profile {ProfileName} in {FolderPath}", profileName, locations.FolderPath);
            return;
        }

        try
        {
            using (profileLock)
                DeleteFolderContents(locations.FolderPath, lockFilePath);
            _fileSystem.Directory.Delete(locations.FolderPath);
            _logger.LogInformation("Removed the temporary Profile {ProfileName} from {FolderPath}", profileName, locations.FolderPath);
        }
        // What is left is tried again by the next run
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(exception, "Could not remove the temporary Profile {ProfileName} in {FolderPath}", profileName, locations.FolderPath);
        }
    }

    private void DeleteFolderContents(string folderPath, string lockFilePath)
    {
        foreach (var directoryPath in _fileSystem.Directory.EnumerateDirectories(folderPath))
            _fileSystem.Directory.Delete(directoryPath, true);
        foreach (var filePath in _fileSystem.Directory.EnumerateFiles(folderPath))
        {
            if (!string.Equals(filePath, lockFilePath, StringComparison.OrdinalIgnoreCase))
                _fileSystem.File.Delete(filePath);
        }
    }

    private const string CleanProfilesOptionWithValue = $"{CleanProfilesOption}=";

    private readonly IFileSystem _fileSystem;
    private readonly ILogger<LaunchProfileCleanupService> _logger;
    private readonly IProfileDataLocationProviderService? _locationProvider;
    private readonly IReadOnlyList<string> _args;
    private readonly Lazy<bool> _isEnabled;
}