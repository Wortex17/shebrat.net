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
/// <see cref="TemporaryProfileSelector"/> or <see cref="AutoProfileSelector"/></item>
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

    public string SelectProfileName()
    {
        var errors = new List<string>();
        var (profileName, source) = ReadOptionChoice(errors);
        if (profileName is null)
            (profileName, source) = ReadEnvironmentChoice(errors);
        if (errors.Count > 0)
            LogUtils.LogListWithPrefixes(_logger, "Skipped a Profile choice: ", errors);
        if (profileName is null)
            (profileName, source) = (DefaultProfileName, "default, as no other was chosen");
        _logger.LogInformation("Chose Profile {ProfileName} by {Source}", profileName, source);
        return profileName;
    }

    /// <returns>The Profile of the last usable choice given by the option, as later arguments win; none after <see cref="AutoProfileSelector"/></returns>
    private (string? ProfileName, string? Source) ReadOptionChoice(List<string> errors)
    {
        (string? ProfileName, string? Source) choice = (null, null);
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
            switch (ResolveChoice(value, ProfileOption, errors, out var profileName))
            {
                case ChoiceKind.Profile:
                    choice = (profileName, $"the command line option {ProfileOption} {value}");
                    break;
                case ChoiceKind.Auto:
                    choice = (null, null);
                    break;
            }
        }
        return choice;
    }

    private (string? ProfileName, string? Source) ReadEnvironmentChoice(List<string> errors)
    {
        if (_environmentVariable is null)
            return (null, null);
        var value = _getEnvironmentVariable(_environmentVariable);
        if (string.IsNullOrEmpty(value) || ResolveChoice(value, _environmentVariable, errors, out var profileName) != ChoiceKind.Profile)
            return (null, null);
        return (profileName, $"the environment variable {_environmentVariable}={value}");
    }

    private ChoiceKind ResolveChoice(string value, string source, List<string> errors, out string? profileName)
    {
        profileName = null;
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
            errors.Add($"{source} '{value}' is no known selector; the known ones are {LastProfileSelector}, {DefaultProfileSelector}, {TemporaryProfileSelector} and {AutoProfileSelector}");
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

    private const string ProfileOptionWithValue = $"{ProfileOption}=";


    private readonly IFileSystem _fileSystem;
    private readonly ILogger<LaunchProfileSelectorService> _logger;
    private readonly IProfileDataLocationProviderService? _locationProvider;
    private readonly IReadOnlyList<string> _args;
    private readonly string? _environmentVariable;
    private readonly Func<string, string?> _getEnvironmentVariable;
}