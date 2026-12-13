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
        return new LaunchProfileSelectorService(_fileSystem, _logger, args, environmentVariable, name => _environment.GetValueOrDefault(name))
            .SelectProfileName();
    }

    private ServiceProvider BuildServices(string[] args, ShebratHostSettings settings)
    {
        return new ServiceCollection()
            .AddLogging()
            .AddSingleton<IFileSystem>(_fileSystem)
            .AddSingleton<IHostEnvironment>(new HostingEnvironment { ApplicationName = HostName })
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