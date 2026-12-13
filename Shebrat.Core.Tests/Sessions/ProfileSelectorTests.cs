using System.IO.Abstractions;
using System.IO.Abstractions.TestingHelpers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Logging;
using Shebrat.Core.Hosting;
using Shebrat.Core.Sessions;
using Shebrat.Core.Settings;
using Shebrat.Core.Settings.Defaults;
using Shebrat.Core.Settings.Persistence;

namespace Shebrat.Core.Tests.Sessions;

public class ProfileSelectorTests
{
    private sealed class ListLogger<T> : ILogger<T>
    {
        public List<string> Warnings { get; } = [];
        public List<string> Informations { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return true;
        }

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning)
                Warnings.Add(formatter(state, exception));
            else if (logLevel == LogLevel.Information)
                Informations.Add(formatter(state, exception));
        }
    }

    private const string HostName = "TestHost";
    private const string EngineName = "TestEngine";
    private const string EnvironmentVariable = "TEST_PROFILE";

    private readonly MockFileSystem _fileSystem = new();
    private readonly ListLogger<LaunchProfileSelectorService> _logger = new();
    private readonly Dictionary<string, string?> _environment = [];

    private string SelectProfileName(string[] args, string? environmentVariable = EnvironmentVariable)
    {
        return new LaunchProfileSelectorService(_fileSystem, _logger, null, args, environmentVariable, name => _environment.GetValueOrDefault(name))
            .SelectProfileName();
    }

    private LaunchProfileSelectorService CreateSelectorWithDefault(string? defaultProfileName, bool withLocations = false)
    {
        return new LaunchProfileSelectorService(_fileSystem, _logger, withLocations ? CreateLocationProvider() : null, [], EnvironmentVariable,
            name => _environment.GetValueOrDefault(name), defaultProfileName);
    }

    private string SelectProfileNameWithDefault(string defaultProfileName, params string[] args)
    {
        return new LaunchProfileSelectorService(_fileSystem, _logger, CreateLocationProvider(), args, EnvironmentVariable,
            name => _environment.GetValueOrDefault(name), defaultProfileName).SelectProfileName();
    }

    private ProfileDataLocationProviderService CreateLocationProvider(string hostName = HostName, string? engineName = EngineName)
    {
        return new ProfileDataLocationProviderService(_fileSystem, new HostingEnvironment { ApplicationName = hostName }, engineName);
    }

    private string SelectProfileNameWithLocations(string[] args)
    {
        return new LaunchProfileSelectorService(_fileSystem, _logger, CreateLocationProvider(), args, EnvironmentVariable,
            name => _environment.GetValueOrDefault(name)).SelectProfileName();
    }

    private string GetHostStateFilePath(string hostName = HostName)
    {
        Assert.True(CreateLocationProvider(hostName).TryGetHostStateFilePath(out var filePath));
        return filePath;
    }

    private void WriteHostStateFile(string json)
    {
        _fileSystem.AddFile(GetHostStateFilePath(), new MockFileData(json));
    }

    private void CreateProfileFolder(string profileName)
    {
        Assert.True(CreateLocationProvider().TryGetEngineLocations(profileName, out var locations));
        _fileSystem.Directory.CreateDirectory(locations.FolderPath);
    }

    private string? ReadLastProfileName(string hostName = HostName)
    {
        return PersistedHostStateFile.TryRead(_fileSystem, GetHostStateFilePath(hostName), out var state) ? state.LastProfileName : null;
    }

    private ServiceProvider BuildServices(string[] args, ShebratHostSettings settings, string hostName = HostName)
    {
        return new ServiceCollection()
            .AddLogging()
            .AddSingleton<IFileSystem>(_fileSystem)
            .AddSingleton<IHostEnvironment>(new HostingEnvironment { ApplicationName = hostName })
            .AddShebratSettingsSetup(args, settings)
            .AddShebratSessionSetup(args, settings)
            .BuildServiceProvider();
    }

    [Fact]
    public void Selector_WithoutChoice_ChoosesDefault()
    {
        Assert.Equal(CoreHostRuntimeSessionFactory.DefaultProfileName, SelectProfileName([]));
        Assert.Empty(_logger.Warnings);
    }

    [Fact]
    public void Selector_Option_ChoosesLowercaseProfile()
    {
        Assert.Equal("debug", SelectProfileName(["--profile", "Debug"]));
        Assert.Empty(_logger.Warnings);
    }

    [Fact]
    public void Selector_Option_IgnoresCase()
    {
        Assert.Equal("debug", SelectProfileName(["--PROFILE", "debug"]));
    }

    [Fact]
    public void Selector_Option_SkipsOtherArguments()
    {
        Assert.Equal("debug", SelectProfileName(["-i", "--log-level", "Debug", "--profile", "debug", "--setting:key=1"]));
        Assert.Empty(_logger.Warnings);
    }

    [Fact]
    public void Selector_OptionWithValue_ChoosesLowercaseProfile()
    {
        Assert.Equal("dev", SelectProfileName(["--profile=Dev"]));
        Assert.Empty(_logger.Warnings);
    }

    [Fact]
    public void Selector_OptionWithValue_IgnoresCase()
    {
        Assert.Equal("dev", SelectProfileName(["--PROFILE=dev"]));
    }

    [Fact]
    public void Selector_OptionWithValue_KeepsNextArgument()
    {
        Assert.Equal("dev", SelectProfileName(["--profile=dev", "--profile-other", "value"]));
        Assert.Empty(_logger.Warnings);
    }

    [Fact]
    public void Selector_RepeatedOption_ChoosesLast()
    {
        Assert.Equal("second", SelectProfileName(["--profile", "first", "--profile", "second"]));
    }

    [Theory]
    [InlineData(new[] { "--profile=first", "--profile", "second" }, "second")]
    [InlineData(new[] { "--profile", "first", "--profile=second" }, "second")]
    public void Selector_MixedOptions_ChooseLast(string[] args, string expected)
    {
        Assert.Equal(expected, SelectProfileName(args));
    }

    [Fact]
    public void Selector_OptionWithEmptyValue_IsSkipped()
    {
        Assert.Equal("first", SelectProfileName(["--profile", "first", "--profile="]));

        var warning = Assert.Single(_logger.Warnings);
        Assert.Contains("--profile needs the name of a Profile", warning);
    }

    [Fact]
    public void Selector_OptionWithUnusableValue_IsSkipped()
    {
        Assert.Equal(CoreHostRuntimeSessionFactory.DefaultProfileName, SelectProfileName(["--profile=bad/name"]));

        var warning = Assert.Single(_logger.Warnings);
        Assert.Contains("cannot name a Profile", warning);
    }

    [Fact]
    public void Selector_OptionWithValue_OverridesEnvironmentVariable()
    {
        _environment[EnvironmentVariable] = "fromenvironment";

        Assert.Equal("fromoption", SelectProfileName(["--profile=fromoption"]));
    }

    [Fact]
    public void Selector_OptionWithoutName_IsSkipped()
    {
        Assert.Equal(CoreHostRuntimeSessionFactory.DefaultProfileName, SelectProfileName(["--profile"]));

        var warning = Assert.Single(_logger.Warnings);
        Assert.Contains("--profile needs the name of a Profile", warning);
    }

    [Theory]
    [InlineData("bad/name")]
    [InlineData("..")]
    [InlineData(" ")]
    public void Selector_OptionWithUnusableName_IsSkipped(string name)
    {
        Assert.Equal("first", SelectProfileName(["--profile", "first", "--profile", name]));

        var warning = Assert.Single(_logger.Warnings);
        Assert.Contains("cannot name a Profile", warning);
    }

    [Fact]
    public void Selector_EnvironmentVariable_ChoosesLowercaseProfile()
    {
        _environment[EnvironmentVariable] = "FromEnvironment";

        Assert.Equal("fromenvironment", SelectProfileName([]));
        Assert.Empty(_logger.Warnings);
    }

    [Fact]
    public void Selector_Option_OverridesEnvironmentVariable()
    {
        _environment[EnvironmentVariable] = "fromenvironment";

        Assert.Equal("fromoption", SelectProfileName(["--profile", "fromoption"]));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Selector_WithoutEnvironmentVariableName_ReadsNoEnvironmentVariable(string? environmentVariable)
    {
        _environment[EnvironmentVariable] = "fromenvironment";
        _environment[""] = "fromenvironment";
        _environment[" "] = "fromenvironment";

        Assert.Equal(CoreHostRuntimeSessionFactory.DefaultProfileName, SelectProfileName([], environmentVariable));
    }

    [Fact]
    public void Selector_EmptyEnvironmentVariable_ChoosesDefault()
    {
        _environment[EnvironmentVariable] = "";

        Assert.Equal(CoreHostRuntimeSessionFactory.DefaultProfileName, SelectProfileName([]));
        Assert.Empty(_logger.Warnings);
    }

    [Fact]
    public void Selector_EnvironmentVariableWithUnusableName_IsSkipped()
    {
        _environment[EnvironmentVariable] = "bad/name";

        Assert.Equal(CoreHostRuntimeSessionFactory.DefaultProfileName, SelectProfileName([]));

        var warning = Assert.Single(_logger.Warnings);
        Assert.Contains(EnvironmentVariable, warning);
    }

    [Fact]
    public void Selector_Last_ChoosesRecordedProfile()
    {
        WriteHostStateFile("""{ "lastProfileName": "debug" }""");

        Assert.Equal("debug", SelectProfileNameWithLocations(["--profile", ":last"]));
        Assert.Empty(_logger.Warnings);
    }

    [Theory]
    [InlineData("--profile", ":LAST")]
    [InlineData("--profile=:last")]
    public void Selector_Last_WorksInEveryForm(params string[] args)
    {
        WriteHostStateFile("""{ "lastProfileName": "debug" }""");

        Assert.Equal("debug", SelectProfileNameWithLocations(args));
    }

    [Fact]
    public void Selector_Last_ByEnvironmentVariable()
    {
        WriteHostStateFile("""{ "lastProfileName": "debug" }""");
        _environment[EnvironmentVariable] = ":last";

        Assert.Equal("debug", SelectProfileNameWithLocations([]));
    }

    [Fact]
    public void Selector_Last_LowercasesRecordedName()
    {
        WriteHostStateFile("""{ "lastProfileName": "Debug" }""");

        Assert.Equal("debug", SelectProfileNameWithLocations(["--profile", ":last"]));
    }

    [Fact]
    public void Selector_Last_WithoutRecord_IsSkipped()
    {
        Assert.Equal("first", SelectProfileNameWithLocations(["--profile", "first", "--profile", ":last"]));

        var warning = Assert.Single(_logger.Warnings);
        Assert.Contains("has not run in one yet", warning);
    }

    [Fact]
    public void Selector_Last_WithoutRecordedName_IsSkipped()
    {
        WriteHostStateFile("{}");

        Assert.Equal(CoreHostRuntimeSessionFactory.DefaultProfileName, SelectProfileNameWithLocations(["--profile", ":last"]));

        Assert.Contains("has not run in one yet", Assert.Single(_logger.Warnings));
    }

    [Fact]
    public void Selector_Last_WithInvalidFile_IsSkipped()
    {
        WriteHostStateFile("not json");

        Assert.Equal(CoreHostRuntimeSessionFactory.DefaultProfileName, SelectProfileNameWithLocations(["--profile", ":last"]));

        Assert.Contains("cannot read the last Profile", Assert.Single(_logger.Warnings));
    }

    [Theory]
    [InlineData("bad/name")]
    [InlineData(":auto")]
    [InlineData(" ")]
    public void Selector_Last_WithUnusableRecordedName_IsSkipped(string recordedName)
    {
        WriteHostStateFile($$"""{ "lastProfileName": "{{recordedName}}" }""");

        Assert.Equal(CoreHostRuntimeSessionFactory.DefaultProfileName, SelectProfileNameWithLocations(["--profile", ":last"]));

        Assert.Contains("which cannot name a Profile", Assert.Single(_logger.Warnings));
    }

    [Fact]
    public void Selector_Last_WithRecordedTemporaryProfile_IsSkipped()
    {
        CreateProfileFolder(".temp-12345678");
        WriteHostStateFile("""{ "lastProfileName": ".temp-12345678" }""");

        Assert.Equal("first", SelectProfileNameWithLocations(["--profile", "first", "--profile", ":last"]));

        Assert.Contains("found temporary Profile '.temp-12345678', which it never chooses", Assert.Single(_logger.Warnings));
    }

    [Fact]
    public void Selector_Last_WithRecordedReservedProfileThatNoLongerExists_IsSkipped()
    {
        WriteHostStateFile("""{ "lastProfileName": ".gone" }""");

        Assert.Equal(CoreHostRuntimeSessionFactory.DefaultProfileName, SelectProfileNameWithLocations(["--profile", ":last"]));

        Assert.Contains("which no longer exists and cannot be created again", Assert.Single(_logger.Warnings));
    }

    [Fact]
    public void Selector_Last_WithRecordedReservedProfileThatExists_ChoosesIt()
    {
        CreateProfileFolder(".existing");
        WriteHostStateFile("""{ "lastProfileName": ".existing" }""");

        Assert.Equal(".existing", SelectProfileNameWithLocations(["--profile", ":last"]));
        Assert.Empty(_logger.Warnings);
    }

    [Theory]
    [InlineData(".temp-12345678", true)]
    [InlineData(".temp-", true)]
    [InlineData(".temp", false)]
    [InlineData(".temporary", false)]
    [InlineData("temp-12345678", false)]
    [InlineData("my.temp-12345678", false)]
    [InlineData("default", false)]
    public void IsTemporaryProfileName_MatchesNamesOfTemp(string profileName, bool expected)
    {
        Assert.Equal(expected, LaunchProfileSelectorService.IsTemporaryProfileName(profileName));
    }

    [Fact]
    public void Selector_Last_WithoutLocations_IsSkipped()
    {
        Assert.Equal(CoreHostRuntimeSessionFactory.DefaultProfileName, SelectProfileName(["--profile", ":last"]));

        Assert.Contains("has no place to keep it", Assert.Single(_logger.Warnings));
    }

    [Theory]
    [InlineData(":auto")]
    [InlineData(":AUTO")]
    public void Selector_Auto_ChoosesDefault(string selector)
    {
        Assert.Equal(CoreHostRuntimeSessionFactory.DefaultProfileName, SelectProfileName(["--profile", selector]));
        Assert.Empty(_logger.Warnings);
    }

    [Fact]
    public void Selector_Auto_DropsEarlierOption()
    {
        _environment[EnvironmentVariable] = "fromenvironment";

        Assert.Equal("fromenvironment", SelectProfileName(["--profile", "fromoption", "--profile=:auto"]));
        Assert.Empty(_logger.Warnings);
    }

    [Fact]
    public void Selector_Auto_IsOverriddenByLaterOption()
    {
        Assert.Equal("later", SelectProfileName(["--profile", ":auto", "--profile", "later"]));
    }

    [Fact]
    public void Selector_Auto_ByEnvironmentVariable_ChoosesDefault()
    {
        _environment[EnvironmentVariable] = ":auto";

        Assert.Equal(CoreHostRuntimeSessionFactory.DefaultProfileName, SelectProfileName([]));
        Assert.Empty(_logger.Warnings);
    }

    [Theory]
    [InlineData(":default")]
    [InlineData(":DEFAULT")]
    public void Selector_Default_ChoosesDefault(string selector)
    {
        Assert.Equal(CoreHostRuntimeSessionFactory.DefaultProfileName, SelectProfileName(["--profile", selector]));
        Assert.Empty(_logger.Warnings);
    }

    [Fact]
    public void Selector_Default_OverridesEnvironmentVariable()
    {
        _environment[EnvironmentVariable] = "fromenvironment";

        Assert.Equal(CoreHostRuntimeSessionFactory.DefaultProfileName, SelectProfileName(["--profile=:default"]));
    }

    [Fact]
    public void Selector_Default_ByEnvironmentVariable()
    {
        _environment[EnvironmentVariable] = ":default";

        Assert.Equal(CoreHostRuntimeSessionFactory.DefaultProfileName, SelectProfileName([]));
        Assert.Empty(_logger.Warnings);
    }

    [Theory]
    [InlineData(new[] { "--profile", "first", "--profile", ":default" }, CoreHostRuntimeSessionFactory.DefaultProfileName)]
    [InlineData(new[] { "--profile", ":default", "--profile", "later" }, "later")]
    public void Selector_Default_IsAChoiceLikeAName(string[] args, string expected)
    {
        Assert.Equal(expected, SelectProfileName(args));
    }

    [Fact]
    public void Selector_Default_IgnoresRecordedLastProfile()
    {
        WriteHostStateFile("""{ "lastProfileName": "debug" }""");

        Assert.Equal(CoreHostRuntimeSessionFactory.DefaultProfileName, SelectProfileNameWithLocations(["--profile", ":default"]));
    }

    private const string TemporaryProfileNamePattern = @"^\.temp-[0-9a-f]{8}$";

    [Theory]
    [InlineData("--profile", ":temp")]
    [InlineData("--profile", ":TEMP")]
    [InlineData("--profile=:temp")]
    public void Selector_Temp_ChoosesNewTemporaryProfile(params string[] args)
    {
        var profileName = SelectProfileNameWithLocations(args);

        Assert.Matches(TemporaryProfileNamePattern, profileName);
        Assert.StartsWith(LaunchProfileSelectorService.TemporaryProfilePrefix, profileName);
        Assert.Empty(_logger.Warnings);
    }

    [Fact]
    public void Selector_Temp_ByEnvironmentVariable()
    {
        _environment[EnvironmentVariable] = ":temp";

        Assert.Matches(TemporaryProfileNamePattern, SelectProfileNameWithLocations([]));
        Assert.Empty(_logger.Warnings);
    }

    [Fact]
    public void Selector_Temp_WithoutLocations_ChoosesTemporaryProfile()
    {
        Assert.Matches(TemporaryProfileNamePattern, SelectProfileName(["--profile", ":temp"]));
        Assert.Empty(_logger.Warnings);
    }

    [Fact]
    public void Selector_Temp_ChoosesAnotherProfileEachTime()
    {
        var profileNames = Enumerable.Range(0, 20).Select(_ => SelectProfileNameWithLocations(["--profile", ":temp"])).ToList();

        Assert.Equal(profileNames.Count, profileNames.Distinct().Count());
    }

    [Fact]
    public void Selector_Temp_OverridesEnvironmentVariable()
    {
        _environment[EnvironmentVariable] = "fromenvironment";

        Assert.Matches(TemporaryProfileNamePattern, SelectProfileNameWithLocations(["--profile", ":temp"]));
    }

    [Fact]
    public void Selector_Temp_IsOverriddenByLaterOption()
    {
        Assert.Equal("later", SelectProfileNameWithLocations(["--profile", ":temp", "--profile", "later"]));
    }

    [Fact]
    public void Selector_Temp_LogsGeneratedName()
    {
        var profileName = SelectProfileNameWithLocations(["--profile", ":temp"]);

        Assert.Equal($"Chose Profile {profileName} by the command line option --profile :temp", Assert.Single(_logger.Informations));
    }

    [Fact]
    public void Selector_TemporaryProfile_CanBeChosenAgainByName()
    {
        var profileName = SelectProfileNameWithLocations(["--profile", ":temp"]);
        CreateProfileFolder(profileName);

        Assert.Equal(profileName, SelectProfileNameWithLocations(["--profile", profileName]));
        Assert.Empty(_logger.Warnings);
    }

    [Fact]
    public void Selector_TemporaryProfileName_CannotBeGivenForNewProfile()
    {
        Assert.Equal(CoreHostRuntimeSessionFactory.DefaultProfileName, SelectProfileNameWithLocations(["--profile", ".temp-12345678"]));

        Assert.Contains("cannot name a new Profile", Assert.Single(_logger.Warnings));
    }

    [Fact]
    public void Setup_Temp_RunsInNewTemporaryProfile()
    {
        using var services = BuildServices(["--profile", ":temp"], new ShebratHostSettings(EngineName));

        var engineSession = services.GetRequiredService<IShebratSessionManager>().HostRuntimeSession.EngineSession;

        Assert.Matches(TemporaryProfileNamePattern, engineSession.ProfileName);
        Assert.Equal(engineSession.ProfileName, _fileSystem.Path.GetFileName(engineSession.Locations!.FolderPath));
        Assert.True(engineSession.IsPersistable);
    }

    [Fact]
    public void Selector_WithoutDefaultProfileName_UsesBuiltInDefault()
    {
        Assert.Equal(CoreHostRuntimeSessionFactory.DefaultProfileName, CreateSelectorWithDefault(null).DefaultProfileName);
    }

    [Fact]
    public void Selector_DefaultProfileName_IsLowercase()
    {
        Assert.Equal("main", CreateSelectorWithDefault("Main").DefaultProfileName);
    }

    [Fact]
    public void Selector_DefaultProfileName_IsFallback()
    {
        Assert.Equal("main", SelectProfileNameWithDefault("main"));

        Assert.Equal("Chose Profile main by default, as no other was chosen", Assert.Single(_logger.Informations));
    }

    [Theory]
    [InlineData(":default")]
    [InlineData(":DEFAULT")]
    public void Selector_DefaultProfileName_IsChosenByDefaultSelector(string selector)
    {
        _environment[EnvironmentVariable] = "fromenvironment";

        Assert.Equal("main", SelectProfileNameWithDefault("main", "--profile", selector));
    }

    [Theory]
    [InlineData("--profile", ":auto")]
    [InlineData("--profile", ":bogus")]
    [InlineData("--profile", ":last")]
    [InlineData("--profile", ".new")]
    public void Selector_DefaultProfileName_IsFallbackOfSkippedChoices(params string[] args)
    {
        Assert.Equal("main", SelectProfileNameWithDefault("main", args));
    }

    [Fact]
    public void Selector_DefaultProfileName_LeavesEnvironmentVariableFirst()
    {
        _environment[EnvironmentVariable] = "fromenvironment";

        Assert.Equal("fromenvironment", SelectProfileNameWithDefault("main"));
    }

    [Fact]
    public void Selector_DefaultProfileName_LeavesBuiltInDefaultAnOrdinaryProfile()
    {
        Assert.Equal(CoreHostRuntimeSessionFactory.DefaultProfileName,
            SelectProfileNameWithDefault("main", "--profile", CoreHostRuntimeSessionFactory.DefaultProfileName));
        Assert.Empty(_logger.Warnings);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("bad/name")]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData(".hidden")]
    [InlineData(".temp-12345678")]
    [InlineData(":default")]
    [InlineData(":main")]
    public void Selector_UnusableDefaultProfileName_IsRefused(string defaultProfileName)
    {
        var exception = Assert.Throws<ArgumentException>(() => CreateSelectorWithDefault(defaultProfileName));

        Assert.Equal("defaultProfileName", exception.ParamName);
        Assert.Contains($"'{defaultProfileName}' cannot name the default Profile", exception.Message);
    }

    [Fact]
    public void Setup_RunsInDefaultProfileNamedByHostSettings()
    {
        using var services = BuildServices([], new ShebratHostSettings(EngineName, DefaultProfileName: "Main"));

        var engineSession = services.GetRequiredService<IShebratSessionManager>().HostRuntimeSession.EngineSession;

        Assert.Equal("main", engineSession.ProfileName);
        Assert.Equal("main", _fileSystem.Path.GetFileName(engineSession.Locations!.FolderPath));
    }

    [Fact]
    public void Setup_WithUnusableDefaultProfileName_FailsToCreateSessions()
    {
        using var services = BuildServices([], new ShebratHostSettings(EngineName, DefaultProfileName: ":main"));
        var manager = services.GetRequiredService<IShebratSessionManager>();

        Assert.Throws<ArgumentException>(() => manager.HostRuntimeSession);
    }

    private static readonly string[] CopiedFiles = ["settings.json", "session.json", Path.Combine("hosts", "testhost", "settings.json"),
        Path.Combine("hosts", "testhost", "session.json"), Path.Combine("cache", "data.bin")];
    private static readonly string[] LeftOutFiles = ["profile.lock"];

    private string GetProfileFolderPath(string profileName)
    {
        Assert.True(CreateLocationProvider().TryGetEngineLocations(profileName, out var locations));
        return locations.FolderPath;
    }

    /// <summary>
    /// Creates a Profile with the files a run leaves; each file holds its own path within the Profile
    /// </summary>
    private void CreateProfileWithData(string profileName)
    {
        var folderPath = GetProfileFolderPath(profileName);
        foreach (var filePath in CopiedFiles.Concat(LeftOutFiles))
            _fileSystem.AddFile(Path.Combine(folderPath, filePath), new MockFileData(filePath));
    }

    private void AssertIsCopyOf(string sourceProfileName, string profileName)
    {
        Assert.Matches(TemporaryProfileNamePattern, profileName);
        var folderPath = GetProfileFolderPath(profileName);
        foreach (var filePath in CopiedFiles)
            Assert.Equal(filePath, _fileSystem.File.ReadAllText(Path.Combine(folderPath, filePath)));
        foreach (var filePath in LeftOutFiles)
            Assert.False(_fileSystem.File.Exists(Path.Combine(folderPath, filePath)), filePath);
        // The Profile copied is left as it was
        var sourceFolderPath = GetProfileFolderPath(sourceProfileName);
        foreach (var filePath in CopiedFiles.Concat(LeftOutFiles))
            Assert.True(_fileSystem.File.Exists(Path.Combine(sourceFolderPath, filePath)), filePath);
    }

    private IEnumerable<string> FindTemporaryProfileFolders()
    {
        return CreateLocationProvider().FindProfileNames().Where(LaunchProfileSelectorService.IsTemporaryProfileName);
    }

    [Theory]
    [InlineData("--profile", ":temp:debug")]
    [InlineData("--profile", ":TEMP:Debug")]
    [InlineData("--profile=:temp:debug")]
    public void Selector_TempCopy_CopiesProfileWithoutLock(params string[] args)
    {
        CreateProfileWithData("debug");

        var profileName = SelectProfileNameWithLocations(args);

        AssertIsCopyOf("debug", profileName);
        Assert.Empty(_logger.Warnings);
    }

    [Fact]
    public void Selector_TempCopy_ByEnvironmentVariable()
    {
        CreateProfileWithData("debug");
        _environment[EnvironmentVariable] = ":temp:debug";

        AssertIsCopyOf("debug", SelectProfileNameWithLocations([]));
    }

    [Fact]
    public void Selector_TempCopy_LogsCopyAndChoice()
    {
        CreateProfileWithData("debug");

        var profileName = SelectProfileNameWithLocations(["--profile", ":temp:debug"]);

        Assert.Equal([$"Copied the Profile debug into the temporary Profile {profileName}",
            $"Chose Profile {profileName} by the command line option --profile :temp:debug"], _logger.Informations);
    }

    [Fact]
    public void Selector_TempCopy_CopiesTemporaryProfileByName()
    {
        CreateProfileWithData(".temp-12345678");

        var profileName = SelectProfileNameWithLocations(["--profile", ":temp:.temp-12345678"]);

        Assert.NotEqual(".temp-12345678", profileName);
        AssertIsCopyOf(".temp-12345678", profileName);
    }

    [Fact]
    public void Selector_TempCopy_Last_CopiesRecordedProfile()
    {
        CreateProfileWithData("debug");
        WriteHostStateFile("""{ "lastProfileName": "debug" }""");

        AssertIsCopyOf("debug", SelectProfileNameWithLocations(["--profile", ":temp::last"]));
    }

    [Fact]
    public void Selector_TempCopy_Last_WithoutRecord_IsSkipped()
    {
        CreateProfileWithData("debug");

        Assert.Equal(CoreHostRuntimeSessionFactory.DefaultProfileName, SelectProfileNameWithLocations(["--profile", ":temp::last"]));

        Assert.Contains("finds no last Profile", Assert.Single(_logger.Warnings));
        Assert.Empty(FindTemporaryProfileFolders());
    }

    [Theory]
    [InlineData(":temp::default")]
    [InlineData(":temp::DEFAULT")]
    public void Selector_TempCopy_Default_CopiesDefaultProfile(string selector)
    {
        CreateProfileWithData(CoreHostRuntimeSessionFactory.DefaultProfileName);
        _environment[EnvironmentVariable] = "fromenvironment";

        AssertIsCopyOf(CoreHostRuntimeSessionFactory.DefaultProfileName, SelectProfileNameWithLocations(["--profile", selector]));
    }

    [Fact]
    public void Selector_TempCopy_Default_CopiesDefaultProfileNamedByHost()
    {
        CreateProfileWithData("main");

        AssertIsCopyOf("main", SelectProfileNameWithDefault("main", "--profile", ":temp::default"));
    }

    [Fact]
    public void Selector_TempCopy_Auto_CopiesProfileOfEnvironmentVariable()
    {
        CreateProfileWithData("fromenvironment");
        CreateProfileWithData(CoreHostRuntimeSessionFactory.DefaultProfileName);
        _environment[EnvironmentVariable] = "fromenvironment";

        AssertIsCopyOf("fromenvironment", SelectProfileNameWithLocations(["--profile", ":temp::auto"]));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(":auto")]
    [InlineData(":bogus")]
    public void Selector_TempCopy_Auto_WithoutProfileOfEnvironmentVariable_CopiesDefaultProfile(string? environmentValue)
    {
        CreateProfileWithData(CoreHostRuntimeSessionFactory.DefaultProfileName);
        _environment[EnvironmentVariable] = environmentValue;

        AssertIsCopyOf(CoreHostRuntimeSessionFactory.DefaultProfileName, SelectProfileNameWithLocations(["--profile", ":temp::auto"]));
    }

    [Theory]
    [InlineData(":temp")]
    [InlineData(":temp:debug")]
    public void Selector_TempCopy_Auto_WithTemporaryProfileOfEnvironmentVariable_IsSkipped(string environmentValue)
    {
        CreateProfileWithData("debug");
        _environment[EnvironmentVariable] = environmentValue;

        Assert.Equal("first", SelectProfileNameWithLocations(["--profile", "first", "--profile", ":temp::auto"]));

        Assert.Contains("chooses a temporary Profile that is only being created", Assert.Single(_logger.Warnings));
        Assert.Empty(FindTemporaryProfileFolders());
    }

    [Theory]
    [InlineData(":temp::temp")]
    [InlineData(":temp::TEMP")]
    [InlineData(":temp::temp:debug")]
    public void Selector_TempCopy_OfTemporarySelector_IsSkipped(string selector)
    {
        CreateProfileWithData("debug");

        Assert.Equal("first", SelectProfileNameWithLocations(["--profile", "first", "--profile", selector]));

        Assert.Contains("cannot copy a temporary Profile that is only being created", Assert.Single(_logger.Warnings));
        Assert.Empty(FindTemporaryProfileFolders());
    }

    [Theory]
    [InlineData(":temp:", "needs the Profile to copy")]
    [InlineData(":temp::bogus", "the selectors to copy by are :last, :default and :auto")]
    [InlineData(":temp:nothere", "finds no Profile 'nothere' to copy")]
    [InlineData(":temp:bad/name", "cannot copy 'bad/name', as it cannot name a folder")]
    public void Selector_TempCopy_WithoutProfileToCopy_IsSkipped(string selector, string expectedWarning)
    {
        Assert.Equal(CoreHostRuntimeSessionFactory.DefaultProfileName, SelectProfileNameWithLocations(["--profile", selector]));

        Assert.Contains(expectedWarning, Assert.Single(_logger.Warnings));
        Assert.Empty(FindTemporaryProfileFolders());
    }

    [Fact]
    public void Selector_TempCopy_WithoutLocations_IsSkipped()
    {
        Assert.Equal(CoreHostRuntimeSessionFactory.DefaultProfileName, SelectProfileName(["--profile", ":temp:default"]));

        Assert.Contains("finds no Profile 'default' to copy", Assert.Single(_logger.Warnings));
    }

    [Fact]
    public void Selector_TempCopy_OverriddenByLaterChoice_CopiesNothing()
    {
        CreateProfileWithData("debug");

        Assert.Equal("other", SelectProfileNameWithLocations(["--profile", ":temp:debug", "--profile", "other"]));

        Assert.Empty(FindTemporaryProfileFolders());
    }

    [Fact]
    public void Selector_TempCopy_OverriddenByLaterCopy_CopiesOnlyThatOne()
    {
        CreateProfileWithData("debug");
        CreateProfileWithData("other");

        var profileName = SelectProfileNameWithLocations(["--profile", ":temp:debug", "--profile", ":temp:other"]);

        AssertIsCopyOf("other", profileName);
        Assert.Equal([profileName], FindTemporaryProfileFolders());
    }

    [Fact]
    public async Task Setup_TempCopy_ContinuesSessionsOfProfileCopied()
    {
        Assert.True(CreateLocationProvider().TryGetEngineLocations("debug", out var debugLocations));
        var debugSession = new PersistedSessionInfo(Guid.NewGuid(), DateTimeOffset.UtcNow, null);
        await PersistedSessionFile.WriteAsync(_fileSystem, debugLocations.SessionFilePath, debugSession, TestContext.Current.CancellationToken);
        _fileSystem.AddFile(debugLocations.SettingsFilePath, new MockFileData("{}"));
        using var services = BuildServices(["--profile", ":temp:debug"], new ShebratHostSettings(EngineName));

        var engineSession = services.GetRequiredService<IShebratSessionManager>().HostRuntimeSession.EngineSession;

        Assert.Matches(TemporaryProfileNamePattern, engineSession.ProfileName);
        Assert.Equal(debugSession.Id, engineSession.Id);
        Assert.Equal(debugSession.CreatedAt, engineSession.CreatedAt);
        Assert.True(_fileSystem.File.Exists(engineSession.Locations!.SettingsFilePath));
    }

    [Fact]
    public void Selector_UnknownSelector_NamesKnownSelectors()
    {
        SelectProfileName(["--profile", ":bogus"]);

        Assert.Contains(":last, :default, :temp, :temp:<profile> and :auto", Assert.Single(_logger.Warnings));
    }

    [Fact]
    public void Selector_LogsChoiceByOption()
    {
        SelectProfileName(["--profile", "Debug"]);

        Assert.Equal("Chose Profile debug by the command line option --profile Debug", Assert.Single(_logger.Informations));
    }

    [Fact]
    public void Selector_LogsChoiceBySelector()
    {
        SelectProfileName(["--profile=:default"]);

        Assert.Equal("Chose Profile default by the command line option --profile :default", Assert.Single(_logger.Informations));
    }

    [Fact]
    public void Selector_LogsChoiceByEnvironmentVariable()
    {
        _environment[EnvironmentVariable] = "FromEnvironment";

        SelectProfileName([]);

        Assert.Equal($"Chose Profile fromenvironment by the environment variable {EnvironmentVariable}=FromEnvironment", Assert.Single(_logger.Informations));
    }

    [Theory]
    [InlineData]
    [InlineData("--profile", ":auto")]
    [InlineData("--profile", ":bogus")]
    public void Selector_LogsFallbackToDefault(params string[] args)
    {
        SelectProfileName(args);

        Assert.Equal("Chose Profile default by default, as no other was chosen", Assert.Single(_logger.Informations));
    }

    [Theory]
    [InlineData(":bogus")]
    [InlineData(":")]
    [InlineData("::last")]
    public void Selector_UnknownSelector_IsSkipped(string selector)
    {
        Assert.Equal("first", SelectProfileName(["--profile", "first", "--profile", selector]));

        Assert.Contains("is no known selector", Assert.Single(_logger.Warnings));
    }

    [Fact]
    public void Selector_UnknownSelectorInEnvironmentVariable_IsSkipped()
    {
        _environment[EnvironmentVariable] = ":bogus";

        Assert.Equal(CoreHostRuntimeSessionFactory.DefaultProfileName, SelectProfileName([]));

        var warning = Assert.Single(_logger.Warnings);
        Assert.Contains(EnvironmentVariable, warning);
        Assert.Contains("is no known selector", warning);
    }

    [Fact]
    public void Selector_ReservedNameOfNewProfile_IsSkipped()
    {
        Assert.Equal("first", SelectProfileNameWithLocations(["--profile", "first", "--profile", ".new"]));

        Assert.Contains("cannot name a new Profile", Assert.Single(_logger.Warnings));
    }

    [Fact]
    public void Selector_ReservedNameWithoutLocations_IsSkipped()
    {
        Assert.Equal(CoreHostRuntimeSessionFactory.DefaultProfileName, SelectProfileName(["--profile", ".new"]));

        Assert.Contains("cannot name a new Profile", Assert.Single(_logger.Warnings));
    }

    [Fact]
    public void Selector_ReservedNameInEnvironmentVariable_IsSkipped()
    {
        _environment[EnvironmentVariable] = ".new";

        Assert.Equal(CoreHostRuntimeSessionFactory.DefaultProfileName, SelectProfileNameWithLocations([]));

        Assert.Contains("cannot name a new Profile", Assert.Single(_logger.Warnings));
    }

    [Theory]
    [InlineData(".existing")]
    [InlineData(".Existing")]
    public void Selector_ReservedNameOfExistingProfile_ChoosesIt(string name)
    {
        CreateProfileFolder(".existing");

        Assert.Equal(".existing", SelectProfileNameWithLocations(["--profile", name]));
        Assert.Empty(_logger.Warnings);
    }

    [Fact]
    public void Selector_NameWithReservedCharacterInside_IsChosen()
    {
        Assert.Equal("my.profile", SelectProfileNameWithLocations(["--profile", "my.profile"]));
        Assert.Empty(_logger.Warnings);
    }

    [Fact]
    public async Task Setup_RecordsProfileAsLastOnStart()
    {
        using var services = BuildServices(["--profile", "debug"], new ShebratHostSettings(EngineName));
        var manager = services.GetRequiredService<IShebratSessionManager>();

        Assert.Null(ReadLastProfileName());
        await manager.StartAsync(TestContext.Current.CancellationToken);

        Assert.Equal("debug", ReadLastProfileName());
        await manager.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Setup_LastContinuesProfileOfEarlierRun()
    {
        using (var earlierServices = BuildServices(["--profile", "debug"], new ShebratHostSettings(EngineName)))
        {
            var earlierManager = earlierServices.GetRequiredService<IShebratSessionManager>();
            await earlierManager.StartAsync(TestContext.Current.CancellationToken);
            await earlierManager.StopAsync(TestContext.Current.CancellationToken);
        }

        using var services = BuildServices(["--profile", ":last"], new ShebratHostSettings(EngineName));

        Assert.Equal("debug", services.GetRequiredService<IShebratSessionManager>().HostRuntimeSession.EngineSession.ProfileName);
    }

    [Fact]
    public async Task Setup_RecordsLastProfilePerHost()
    {
        using (var services = BuildServices(["--profile", "first"], new ShebratHostSettings(EngineName), "FirstHost"))
            await services.GetRequiredService<IShebratSessionManager>().StartAsync(TestContext.Current.CancellationToken);
        using (var services = BuildServices(["--profile", "second"], new ShebratHostSettings(EngineName), "SecondHost"))
            await services.GetRequiredService<IShebratSessionManager>().StartAsync(TestContext.Current.CancellationToken);

        Assert.Equal("first", ReadLastProfileName("FirstHost"));
        Assert.Equal("second", ReadLastProfileName("SecondHost"));
    }

    private async Task RunAsync(params string[] args)
    {
        using var services = BuildServices(args, new ShebratHostSettings(EngineName));
        var manager = services.GetRequiredService<IShebratSessionManager>();
        await manager.StartAsync(TestContext.Current.CancellationToken);
        await manager.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Setup_Temp_KeepsLastProfile()
    {
        await RunAsync("--profile", "debug");

        await RunAsync("--profile", ":temp");

        Assert.Equal("debug", ReadLastProfileName());
    }

    [Fact]
    public async Task Setup_Temp_WithoutEarlierRun_RecordsNothing()
    {
        await RunAsync("--profile", ":temp");

        Assert.False(_fileSystem.File.Exists(GetHostStateFilePath()));
    }

    [Fact]
    public async Task Setup_LastAfterTemp_ContinuesProfileBefore()
    {
        await RunAsync("--profile", "debug");
        await RunAsync("--profile", ":temp");

        using var services = BuildServices(["--profile", ":last"], new ShebratHostSettings(EngineName));

        Assert.Equal("debug", services.GetRequiredService<IShebratSessionManager>().HostRuntimeSession.EngineSession.ProfileName);
    }

    [Fact]
    public async Task Setup_WithoutUsableEngineName_RecordsNothing()
    {
        using var services = BuildServices(["--profile", "debug"], new ShebratHostSettings("bad/name"));

        await services.GetRequiredService<IShebratSessionManager>().StartAsync(TestContext.Current.CancellationToken);

        Assert.DoesNotContain(_fileSystem.AllFiles, filePath => filePath.EndsWith(ShebratDataFolders.HostStateFileName));
    }

    [Fact]
    public void Setup_RunsInChosenProfile()
    {
        using var services = BuildServices(["--profile", "debug"], new ShebratHostSettings(EngineName));
        Assert.True(services.GetRequiredService<IProfileDataLocationProviderService>().TryGetEngineLocations("debug", out var debugLocations));

        var session = services.GetRequiredService<IShebratSessionManager>().HostRuntimeSession;

        Assert.Equal("debug", session.EngineSession.ProfileName);
        Assert.Equal(debugLocations, session.EngineSession.Locations);
        Assert.Contains($"{Path.DirectorySeparatorChar}debug{Path.DirectorySeparatorChar}", session.HostSession.Locations!.SessionFilePath);
    }

    [Fact]
    public void Setup_StoresProfileSettingsInChosenProfile()
    {
        using var services = BuildServices(["--profile", "debug"], new ShebratHostSettings(EngineName));
        var session = services.GetRequiredService<IShebratSessionManager>().HostRuntimeSession;

        Assert.True(services.GetRequiredService<ISettingsPersistenceLocatorService>().TryGetLayerFilePath(DefaultSettingLayerNames.EngineProfile, out var filePath));

        Assert.Equal(session.EngineSession.Locations!.SettingsFilePath, filePath);
        Assert.Contains($"{Path.DirectorySeparatorChar}debug{Path.DirectorySeparatorChar}", filePath);
    }

    [Fact]
    public void Setup_ReadsEnvironmentVariableNamedByHostSettings()
    {
        // A name of its own keeps the variable apart from other tests, as the setup reads the environment of the process
        var environmentVariable = $"SHEBRAT_TEST_PROFILE_{Guid.NewGuid():N}";
        Environment.SetEnvironmentVariable(environmentVariable, "fromenvironment");
        try
        {
            using var services = BuildServices([], new ShebratHostSettings(EngineName, ProfileEnvironmentVariable: environmentVariable));

            Assert.Equal("fromenvironment", services.GetRequiredService<IShebratSessionManager>().HostRuntimeSession.EngineSession.ProfileName);
        }
        finally
        {
            Environment.SetEnvironmentVariable(environmentVariable, null);
        }
    }

    [Fact]
    public void Setup_WithoutSelector_RunsInDefaultProfile()
    {
        using var services = new ServiceCollection()
            .AddSingleton<IFileSystem>(_fileSystem)
            .BuildServiceProvider();

        var session = new CoreHostRuntimeSessionFactory().CreateHostRuntimeSession(services);

        Assert.Equal(CoreHostRuntimeSessionFactory.DefaultProfileName, session.EngineSession.ProfileName);
    }
}