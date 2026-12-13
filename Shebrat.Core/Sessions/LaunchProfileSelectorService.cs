using System.IO.Abstractions;
using Microsoft.Extensions.Logging;
using Shebrat.Core.Hosting;
using Shebrat.Core.Logging;

namespace Shebrat.Core.Sessions;

/// <summary>
/// Chooses the Profile by the launch: the command line option <c>--profile &lt;name&gt;</c> or <c>--profile=&lt;name&gt;</c>, else the environment variable that the Host names,
/// see <see cref="ShebratHostSettings.ProfileEnvironmentVariable"/>, else <see cref="CoreHostRuntimeSessionFactory.DefaultProfileName"/>.
/// Names are lowercase, like the folders of the Profiles; a name that cannot name a folder is skipped.
/// </summary>
public class LaunchProfileSelectorService : IProfileSelectorService
{
    public const string ProfileOption = "--profile";

    /// <param name="environmentVariable">The environment variable that may choose the Profile; without one, none is read</param>
    /// <param name="getEnvironmentVariable">Reads an environment variable; <see cref="Environment.GetEnvironmentVariable(string)"/> by default</param>
    public LaunchProfileSelectorService(IFileSystem fileSystem, ILogger<LaunchProfileSelectorService> logger, IReadOnlyList<string> args,
        string? environmentVariable, Func<string, string?>? getEnvironmentVariable = null)
    {
        _fileSystem = fileSystem;
        _logger = logger;
        _args = args;
        _environmentVariable = string.IsNullOrWhiteSpace(environmentVariable) ? null : environmentVariable;
        _getEnvironmentVariable = getEnvironmentVariable ?? Environment.GetEnvironmentVariable;
    }

    public string SelectProfileName()
    {
        var errors = new List<string>();
        var profileName = ReadOptionProfileName(errors);
        var source = $"the command line option {ProfileOption}";
        if (profileName is null)
        {
            profileName = ReadEnvironmentProfileName(errors);
            source = $"the environment variable {_environmentVariable}";
        }
        if (errors.Count > 0)
            LogUtils.LogListWithPrefixes(_logger, "Skipped a Profile choice: ", errors);
        if (profileName is null)
            return CoreHostRuntimeSessionFactory.DefaultProfileName;
        _logger.LogDebug("Chose Profile {ProfileName} by {Source}", profileName, source);
        return profileName;
    }

    /// <returns>The last usable name given by the option, as later arguments win</returns>
    private string? ReadOptionProfileName(List<string> errors)
    {
        string? profileName = null;
        for (var index = 0; index < _args.Count; index++)
        {
            var arg = _args[index];
            string name;
            if (arg.StartsWith(ProfileOptionWithValue, StringComparison.OrdinalIgnoreCase))
            {
                name = arg[ProfileOptionWithValue.Length..];
                if (name.Length == 0)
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
                name = _args[++index];
            }
            else
            {
                continue;
            }
            profileName = ToProfileName(name, ProfileOption, errors) ?? profileName;
        }
        return profileName;
    }

    private string? ReadEnvironmentProfileName(List<string> errors)
    {
        if (_environmentVariable is null)
            return null;
        var name = _getEnvironmentVariable(_environmentVariable);
        return string.IsNullOrEmpty(name) ? null : ToProfileName(name, _environmentVariable, errors);
    }

    private string? ToProfileName(string name, string source, List<string> errors)
    {
        var profileName = ShebratDataFolders.ToFolderName(_fileSystem, name);
        if (profileName is null)
            errors.Add($"{source} '{name}' cannot name a Profile, as it cannot name a folder");
        return profileName;
    }

    private const string ProfileOptionWithValue = $"{ProfileOption}=";

    private readonly IFileSystem _fileSystem;
    private readonly ILogger<LaunchProfileSelectorService> _logger;
    private readonly IReadOnlyList<string> _args;
    private readonly string? _environmentVariable;
    private readonly Func<string, string?> _getEnvironmentVariable;
}