using System.IO.Abstractions;
using Microsoft.Extensions.Logging;
using Shebrat.Core.Hosting;
using Shebrat.Core.Logging;

namespace Shebrat.Core.Sessions;

/// <summary>
/// Chooses the Profile by the launch: the command line option <c>--profile &lt;name&gt;</c> or <c>--profile=&lt;name&gt;</c>, else the environment variable that the Host names,
/// see <see cref="ShebratHostSettings.ProfileEnvironmentVariable"/>, else the default Profile, see <see cref="ShebratHostSettings.DefaultProfileName"/>.
/// Names are lowercase, like the folders of the Profiles; a name that cannot name a folder is skipped.
/// <list type="bullet">
/// <item>A name starting with <see cref="SelectorPrefix"/> is a selector: <see cref="LastProfileSelector"/>, <see cref="DefaultProfileSelector"/>,
/// <see cref="TemporaryProfileSelector"/>, <see cref="TemporaryCopySelectorPrefix"/> or <see cref="AutoProfileSelector"/></item>
/// <item>A name starting with <see cref="ReservedPrefix"/> only chooses a Profile that exists already, as such names are reserved for Profiles of their own kind</item>
/// </list>
/// </summary>
public class LaunchProfileSelectorService : IProfileSelectorService
{
    public const string ProfileOption = "--profile";
    public const char SelectorPrefix = ':';
    public const char ReservedPrefix = '.';

    /// <summary>
    /// Chooses the Profile the Host ran in last, see <see cref="PersistedHostState.LastProfileName"/>; never a temporary one
    /// </summary>
    public const string LastProfileSelector = ":last";

    /// <summary>
    /// Chooses the default Profile, see <see cref="ShebratHostSettings.DefaultProfileName"/>, without needing its name.
    /// Unlike <see cref="AutoProfileSelector"/>, it leaves no choice to the environment variable.
    /// </summary>
    public const string DefaultProfileSelector = ":default";

    /// <summary>
    /// Chooses a new temporary Profile, named <see cref="TemporaryProfilePrefix"/> and a random part
    /// </summary>
    public const string TemporaryProfileSelector = ":temp";

    /// <summary>
    /// Chooses a new temporary Profile as a copy of a Profile, eg. <c>:temp:debug</c>.
    /// The Profile to copy may also be chosen by <see cref="LastProfileSelector"/>, <see cref="DefaultProfileSelector"/> or <see cref="AutoProfileSelector"/>,
    /// eg. <c>:temp::last</c>, but not by <see cref="TemporaryProfileSelector"/>.
    /// The copy holds everything but the lock, so its runs continue the sessions of the Profile copied, under the same ids.
    /// </summary>
    public const string TemporaryCopySelectorPrefix = ":temp:";

    public const string TemporaryProfilePrefix = ".temp-";

    /// <returns>Whether the Profile is a temporary one, as created by <see cref="TemporaryProfileSelector"/></returns>
    public static bool IsTemporaryProfileName(string profileName)
    {
        return profileName.StartsWith(TemporaryProfilePrefix, StringComparison.Ordinal);
    }

    /// <summary>
    /// Chooses as if no Profile was given here
    /// </summary>
    public const string AutoProfileSelector = ":auto";

    /// <param name="locationProvider">Finds the Profiles that exist and the Profile the Host ran in last; without one, neither is found</param>
    /// <param name="environmentVariable">The environment variable that may choose the Profile; without one, none is read</param>
    /// <param name="getEnvironmentVariable">Reads an environment variable; <see cref="Environment.GetEnvironmentVariable(string)"/> by default</param>
    /// <param name="defaultProfileName">The default Profile, see <see cref="ShebratHostSettings.DefaultProfileName"/></param>
    /// <exception cref="ArgumentException"><paramref name="defaultProfileName"/> cannot name a Profile</exception>
    public LaunchProfileSelectorService(IFileSystem fileSystem, ILogger<LaunchProfileSelectorService> logger,
        IProfileDataLocationProviderService? locationProvider, IReadOnlyList<string> args,
        string? environmentVariable, Func<string, string?>? getEnvironmentVariable = null, string? defaultProfileName = null)
    {
        DefaultProfileName = ToDefaultProfileName(fileSystem, defaultProfileName ?? CoreHostRuntimeSessionFactory.DefaultProfileName, nameof(defaultProfileName));
        _fileSystem = fileSystem;
        _logger = logger;
        _locationProvider = locationProvider;
        _args = args;
        _environmentVariable = string.IsNullOrWhiteSpace(environmentVariable) ? null : environmentVariable;
        _getEnvironmentVariable = getEnvironmentVariable ?? Environment.GetEnvironmentVariable;
    }

    /// <summary>
    /// The Profile chosen when no other is, and by <see cref="DefaultProfileSelector"/>
    /// </summary>
    public string DefaultProfileName { get; }

    /// <remarks>Choosing a copy by <see cref="TemporaryCopySelectorPrefix"/> creates the copy</remarks>
    public string SelectProfileName()
    {
        var errors = new List<string>();
        var choice = ReadOptionChoice(errors);
        if (choice.ProfileName is null)
            choice = ReadEnvironmentChoice(errors);
        if (errors.Count > 0)
            LogUtils.LogListWithPrefixes(_logger, "Skipped a Profile choice: ", errors);
        // Only the final choice is copied, so choices overridden by later ones leave no copies behind
        if (choice.ProfileName is not null && choice.CopySourceName is not null && !TryCopyProfile(choice.CopySourceName, choice.ProfileName))
            choice = default;
        var (profileName, source, _) = choice;
        if (profileName is null)
            (profileName, source) = (DefaultProfileName, "default, as no other was chosen");
        _logger.LogInformation("Chose Profile {ProfileName} by {Source}", profileName, source);
        return profileName;
    }

    /// <returns>The Profile of the last usable choice given by the option, as later arguments win; none after <see cref="AutoProfileSelector"/></returns>
    private Choice ReadOptionChoice(List<string> errors)
    {
        Choice choice = default;
        for (var index = 0; index < _args.Count; index++)
        {
            var arg = _args[index];
            string value;
            if (arg.StartsWith(ProfileOptionWithValue, StringComparison.OrdinalIgnoreCase))
            {
                value = arg[ProfileOptionWithValue.Length..];
                if (value.Length == 0)
                {
                    errors.Add($"{ProfileOption} needs the name of a Profile, eg. {ProfileOptionWithValue}default");
                    continue;
                }
            }
            else if (string.Equals(arg, ProfileOption, StringComparison.OrdinalIgnoreCase))
            {
                if (index + 1 >= _args.Count)
                {
                    errors.Add($"{ProfileOption} needs the name of a Profile, eg. {ProfileOption} default");
                    continue;
                }
                value = _args[++index];
            }
            else
            {
                continue;
            }
            switch (ResolveChoice(value, ProfileOption, errors, out var profileName, out var copySourceName))
            {
                case ChoiceKind.Profile:
                    choice = new Choice(profileName, $"the command line option {ProfileOption} {value}", copySourceName);
                    break;
                case ChoiceKind.Auto:
                    choice = default;
                    break;
            }
        }
        return choice;
    }

    private Choice ReadEnvironmentChoice(List<string> errors)
    {
        if (_environmentVariable is null)
            return default;
        var value = _getEnvironmentVariable(_environmentVariable);
        if (string.IsNullOrEmpty(value) || ResolveChoice(value, _environmentVariable, errors, out var profileName, out var copySourceName) != ChoiceKind.Profile)
            return default;
        return new Choice(profileName, $"the environment variable {_environmentVariable}={value}", copySourceName);
    }

    /// <param name="copySourceName">The Profile to copy into the chosen one, for <see cref="TemporaryCopySelectorPrefix"/></param>
    private ChoiceKind ResolveChoice(string value, string source, List<string> errors, out string? profileName, out string? copySourceName)
    {
        profileName = null;
        copySourceName = null;
        if (value.StartsWith(TemporaryCopySelectorPrefix, StringComparison.OrdinalIgnoreCase))
        {
            copySourceName = ResolveCopySourceName(value, value[TemporaryCopySelectorPrefix.Length..], source, errors);
            if (copySourceName is null)
                return ChoiceKind.Skipped;
            profileName = CreateTemporaryProfileName();
            return ChoiceKind.Profile;
        }
        if (value.StartsWith(SelectorPrefix))
        {
            if (string.Equals(value, AutoProfileSelector, StringComparison.OrdinalIgnoreCase))
                return ChoiceKind.Auto;
            if (string.Equals(value, DefaultProfileSelector, StringComparison.OrdinalIgnoreCase))
            {
                profileName = DefaultProfileName;
                return ChoiceKind.Profile;
            }
            if (string.Equals(value, TemporaryProfileSelector, StringComparison.OrdinalIgnoreCase))
            {
                profileName = CreateTemporaryProfileName();
                return ChoiceKind.Profile;
            }
            if (string.Equals(value, LastProfileSelector, StringComparison.OrdinalIgnoreCase))
            {
                profileName = ReadLastProfileName(source, errors);
                return profileName is null ? ChoiceKind.Skipped : ChoiceKind.Profile;
            }
            errors.Add($"{source} '{value}' is no known selector; the known ones are {LastProfileSelector}, {DefaultProfileSelector}, {TemporaryProfileSelector}, " +
                $"{TemporaryCopySelectorPrefix}<profile> and {AutoProfileSelector}");
            return ChoiceKind.Skipped;
        }

        profileName = ShebratDataFolders.ToFolderName(_fileSystem, value);
        if (profileName is null)
        {
            errors.Add($"{source} '{value}' cannot name a Profile, as it cannot name a folder");
            return ChoiceKind.Skipped;
        }
        if (IsReservedForNewProfile(profileName))
        {
            errors.Add($"{source} '{value}' cannot name a new Profile, as names starting with '{ReservedPrefix}' are reserved");
            profileName = null;
            return ChoiceKind.Skipped;
        }
        return ChoiceKind.Profile;
    }

    /// <param name="value">The whole choice, eg. <c>:temp::last</c>, to name it in errors</param>
    /// <param name="sourceValue">The part naming the Profile to copy, eg. <c>:last</c></param>
    /// <returns>The existing Profile to copy, or <c>null</c> if there is none</returns>
    private string? ResolveCopySourceName(string value, string sourceValue, string source, List<string> errors)
    {
        string? profileName;
        if (sourceValue.Length == 0)
        {
            errors.Add($"{source} '{value}' needs the Profile to copy, eg. {TemporaryCopySelectorPrefix}default or {TemporaryCopySelectorPrefix}{LastProfileSelector}");
            return null;
        }
        if (IsTemporarySelector(sourceValue))
        {
            errors.Add($"{source} '{value}' cannot copy a temporary Profile that is only being created");
            return null;
        }
        if (string.Equals(sourceValue, LastProfileSelector, StringComparison.OrdinalIgnoreCase))
            profileName = ReadLastProfileName(source, errors);
        else if (string.Equals(sourceValue, DefaultProfileSelector, StringComparison.OrdinalIgnoreCase))
            profileName = DefaultProfileName;
        else if (string.Equals(sourceValue, AutoProfileSelector, StringComparison.OrdinalIgnoreCase))
            profileName = ResolveAutoProfileName(value, errors);
        else if (sourceValue.StartsWith(SelectorPrefix))
        {
            errors.Add($"{source} '{value}' cannot copy the Profile of '{sourceValue}'; the selectors to copy by are " +
                $"{LastProfileSelector}, {DefaultProfileSelector} and {AutoProfileSelector}");
            return null;
        }
        else
        {
            profileName = ShebratDataFolders.ToFolderName(_fileSystem, sourceValue);
            if (profileName is null)
                errors.Add($"{source} '{value}' cannot copy '{sourceValue}', as it cannot name a folder");
        }
        if (profileName is null)
            return null;
        if (!ProfileExists(profileName))
        {
            errors.Add($"{source} '{value}' finds no Profile '{profileName}' to copy");
            return null;
        }
        return profileName;
    }

    /// <returns>The Profile chosen as if no command line option was given: by the environment variable, else the default Profile</returns>
    private string? ResolveAutoProfileName(string value, List<string> errors)
    {
        var environmentValue = _environmentVariable is null ? null : _getEnvironmentVariable(_environmentVariable);
        if (string.IsNullOrEmpty(environmentValue))
            return DefaultProfileName;
        // The environment variable may itself ask for a temporary Profile, which there is nothing yet to copy of
        if (IsTemporarySelector(environmentValue))
        {
            errors.Add($"{_environmentVariable} '{environmentValue}' leaves no Profile for '{value}' to copy, as it chooses a temporary Profile that is only being created");
            return null;
        }
        return ResolveChoice(environmentValue, _environmentVariable!, errors, out var profileName, out _) == ChoiceKind.Profile ? profileName : DefaultProfileName;
    }

    /// <returns>Whether the value chooses a new temporary Profile, by <see cref="TemporaryProfileSelector"/> or <see cref="TemporaryCopySelectorPrefix"/></returns>
    private static bool IsTemporarySelector(string value)
    {
        return string.Equals(value, TemporaryProfileSelector, StringComparison.OrdinalIgnoreCase)
            || value.StartsWith(TemporaryCopySelectorPrefix, StringComparison.OrdinalIgnoreCase);
    }

    /// <returns><c>false</c> if the copy failed; what was copied is removed again</returns>
    private bool TryCopyProfile(string sourceProfileName, string profileName)
    {
        if (_locationProvider is null || !_locationProvider.TryGetEngineLocations(sourceProfileName, out var sourceLocations)
            || !_locationProvider.TryGetEngineLocations(profileName, out var locations))
            return false;
        try
        {
            CopyFolder(sourceLocations.FolderPath, locations.FolderPath);
            _logger.LogInformation("Copied the Profile {SourceProfileName} into the temporary Profile {ProfileName}", sourceProfileName, profileName);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(exception, "Could not copy the Profile {SourceProfileName} into the temporary Profile {ProfileName}, so the default Profile is chosen",
                sourceProfileName, profileName);
            TryDeleteFolder(locations.FolderPath);
            return false;
        }
    }

    private void CopyFolder(string sourcePath, string targetPath)
    {
        _fileSystem.Directory.CreateDirectory(targetPath);
        foreach (var filePath in _fileSystem.Directory.EnumerateFiles(sourcePath))
        {
            var fileName = _fileSystem.Path.GetFileName(filePath);
            // The lock belongs to the Profile copied; it is held open while a run uses that Profile, so it could not be copied anyway
            if (fileName is ShebratDataFolders.ProfileLockFileName)
                continue;
            _fileSystem.File.Copy(filePath, _fileSystem.Path.Combine(targetPath, fileName));
        }
        foreach (var directoryPath in _fileSystem.Directory.EnumerateDirectories(sourcePath))
            CopyFolder(directoryPath, _fileSystem.Path.Combine(targetPath, _fileSystem.Path.GetFileName(directoryPath)));
    }

    private void TryDeleteFolder(string folderPath)
    {
        try
        {
            if (_fileSystem.Directory.Exists(folderPath))
                _fileSystem.Directory.Delete(folderPath, true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // What is left is a temporary Profile, which the cleanup of temporary Profiles removes later
        }
    }

    private static string ToDefaultProfileName(IFileSystem fileSystem, string name, string paramName)
    {
        var profileName = ShebratDataFolders.ToFolderName(fileSystem, name);
        // A selector or a reserved name would make the default Profile depend on the Profiles found, or refuse to create it
        if (profileName is null || profileName.StartsWith(SelectorPrefix) || profileName.StartsWith(ReservedPrefix))
            throw new ArgumentException($"'{name}' cannot name the default Profile, as it cannot name a folder or starts with '{SelectorPrefix}' or '{ReservedPrefix}'",
                paramName);
        return profileName;
    }

    /// <returns>Whether the name is reserved and its Profile does not exist, so choosing it would create a Profile by a reserved name</returns>
    private bool IsReservedForNewProfile(string profileName)
    {
        return profileName.StartsWith(ReservedPrefix) && !ProfileExists(profileName);
    }

    /// <returns>The name of a Profile that does not exist yet</returns>
    private string CreateTemporaryProfileName()
    {
        while (true)
        {
            // Short enough to type, and a clash with an existing Profile is just tried again
            var profileName = $"{TemporaryProfilePrefix}{Guid.NewGuid():N}"[..(TemporaryProfilePrefix.Length + 8)];
            if (!ProfileExists(profileName))
                return profileName;
        }
    }

    private bool ProfileExists(string profileName)
    {
        return _locationProvider is not null
            && _locationProvider.TryGetEngineLocations(profileName, out var locations)
            && _fileSystem.Directory.Exists(locations.FolderPath);
    }

    private string? ReadLastProfileName(string source, List<string> errors)
    {
        if (_locationProvider is null || !_locationProvider.TryGetHostStateFilePath(out var filePath))
        {
            errors.Add($"{source} {LastProfileSelector} finds no last Profile, as the Host has no place to keep it");
            return null;
        }
        PersistedHostState? state;
        try
        {
            PersistedHostStateFile.TryRead(_fileSystem, filePath, out state);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            errors.Add($"{source} {LastProfileSelector} cannot read the last Profile: {exception.Message}");
            return null;
        }
        if (state?.LastProfileName is null)
        {
            errors.Add($"{source} {LastProfileSelector} finds no last Profile, as the Host has not run in one yet");
            return null;
        }
        // The file may have been edited by hand, so the name gets the checks of a name that was given
        var profileName = ShebratDataFolders.ToFolderName(_fileSystem, state.LastProfileName);
        if (profileName is null || profileName.StartsWith(SelectorPrefix))
        {
            errors.Add($"{source} {LastProfileSelector} found profile name '{state.LastProfileName}' in '{filePath}', which cannot name a Profile");
            return null;
        }
        // Temporary Profiles are not recorded, so one found here was written by hand or by an older version
        if (IsTemporaryProfileName(profileName))
        {
            errors.Add($"{source} {LastProfileSelector} found temporary Profile '{profileName}', which it never chooses");
            return null;
        }
        // A reserved Profile that was removed since is gone for good; choosing it would create it again by its reserved name
        if (IsReservedForNewProfile(profileName))
        {
            errors.Add($"{source} {LastProfileSelector} found profile '{profileName}', which no longer exists and cannot be created again, " +
                $"as names starting with '{ReservedPrefix}' are reserved");
            return null;
        }
        return profileName;
    }

    private enum ChoiceKind
    {
        Skipped,
        Auto,
        Profile,
    }

    /// <param name="CopySourceName">The Profile to copy into the chosen one, for <see cref="TemporaryCopySelectorPrefix"/></param>
    private readonly record struct Choice(string? ProfileName, string? Source, string? CopySourceName);

    private const string ProfileOptionWithValue = $"{ProfileOption}=";


    private readonly IFileSystem _fileSystem;
    private readonly ILogger<LaunchProfileSelectorService> _logger;
    private readonly IProfileDataLocationProviderService? _locationProvider;
    private readonly IReadOnlyList<string> _args;
    private readonly string? _environmentVariable;
    private readonly Func<string, string?> _getEnvironmentVariable;
}