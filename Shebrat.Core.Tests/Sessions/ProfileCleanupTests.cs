using System.Diagnostics.CodeAnalysis;
using System.IO.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shebrat.Core.Hosting;
using Shebrat.Core.Sessions;

namespace Shebrat.Core.Tests.Sessions;

/// <summary>
/// The mock file system does not enforce file sharing, so the removal is tested in a temporary folder on disk
/// </summary>
public sealed class ProfileCleanupTests : IDisposable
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

    /// <summary>
    /// Keeps all Profiles in <paramref name="rootPath"/>, so the tests on disk stay out of the folders of the system user
    /// </summary>
    private sealed class FolderLocationProvider(IFileSystem fileSystem, string rootPath) : IProfileDataLocationProviderService
    {
        public bool TryGetEngineLocations(string profileName, [NotNullWhen(true)] out ProfileDataLocations? locations)
        {
            locations = CreateLocations(profileName);
            return true;
        }

        public bool TryGetHostLocations(string profileName, [NotNullWhen(true)] out ProfileDataLocations? locations)
        {
            return TryGetHostLocations(profileName, "testhost", out locations);
        }

        public bool TryGetHostLocations(string profileName, string hostName, [NotNullWhen(true)] out ProfileDataLocations? locations)
        {
            locations = CreateLocations(profileName, ShebratDataFolders.HostsFolderName, hostName);
            return true;
        }

        public bool TryGetLockFilePath(string profileName, [NotNullWhen(true)] out string? lockFilePath)
        {
            lockFilePath = fileSystem.Path.Combine(rootPath, profileName, ShebratDataFolders.ProfileLockFileName);
            return true;
        }

        public bool TryGetHostStateFilePath([NotNullWhen(true)] out string? filePath)
        {
            filePath = fileSystem.Path.Combine(rootPath, ShebratDataFolders.HostStateFileName);
            return true;
        }

        public IReadOnlyList<string> FindProfileNames()
        {
            if (!fileSystem.Directory.Exists(rootPath))
                return [];
            return fileSystem.Directory.EnumerateDirectories(rootPath).Select(path => fileSystem.Path.GetFileName(path)).Order(StringComparer.Ordinal).ToList();
        }

        public IReadOnlyList<string> FindHostNames(string profileName)
        {
            return [];
        }

        private ProfileDataLocations CreateLocations(params string[] folders)
        {
            var folderPath = fileSystem.Path.Combine([rootPath, .. folders]);
            return new ProfileDataLocations(folderPath,
                fileSystem.Path.Combine(folderPath, ShebratDataFolders.SettingsFileName), fileSystem.Path.Combine(folderPath, ShebratDataFolders.SessionFileName));
        }
    }

    private const string HostName = "TestHost";
    private const string EngineName = "TestEngine";
    private const string TemporaryProfileName = ".temp-12345678";

    private readonly FileSystem _fileSystem = new();
    private readonly string _rootPath = Path.Combine(Path.GetTempPath(), "shebrat-cleanup-tests", Guid.NewGuid().ToString("N"));
    private readonly ListLogger<LaunchProfileCleanupService> _logger = new();

    public void Dispose()
    {
        if (Directory.Exists(_rootPath))
            Directory.Delete(_rootPath, true);
    }

    private FolderLocationProvider CreateLocationProvider()
    {
        return new FolderLocationProvider(_fileSystem, _rootPath);
    }

    private LaunchProfileCleanupService CreateCleanupService(params string[] args)
    {
        return new LaunchProfileCleanupService(_fileSystem, _logger, CreateLocationProvider(), args);
    }

    private ProfileLockService CreateLockService()
    {
        return new ProfileLockService(_fileSystem, CreateLocationProvider());
    }

    private string ProfilePath(string profileName)
    {
        return Path.Combine(_rootPath, profileName);
    }

    /// <summary>
    /// Creates a Profile as a run leaves it: its settings, its sessions and its released lock file
    /// </summary>
    private void CreateProfile(string profileName, bool withLockFile = true)
    {
        var hostPath = Path.Combine(ProfilePath(profileName), ShebratDataFolders.HostsFolderName, "testhost");
        Directory.CreateDirectory(hostPath);
        File.WriteAllText(Path.Combine(ProfilePath(profileName), ShebratDataFolders.SessionFileName), "{}");
        File.WriteAllText(Path.Combine(ProfilePath(profileName), ShebratDataFolders.SettingsFileName), "{}");
        File.WriteAllText(Path.Combine(hostPath, ShebratDataFolders.SessionFileName), "{}");
        if (withLockFile)
            File.WriteAllText(Path.Combine(ProfilePath(profileName), ShebratDataFolders.ProfileLockFileName), "");
    }

    private ServiceProvider BuildServices(params string[] args)
    {
        return new ServiceCollection()
            .AddLogging()
            .AddSingleton<IFileSystem>(_fileSystem)
            .AddSingleton<IHostEnvironment>(new HostingEnvironment { ApplicationName = HostName })
            .AddSingleton<IProfileDataLocationProviderService>(CreateLocationProvider())
            .AddShebratSessionSetup(args, new ShebratHostSettings(EngineName))
            .BuildServiceProvider();
    }

    [Theory]
    [InlineData]
    [InlineData("--clean-profiles=1")]
    [InlineData("--clean-profiles=true")]
    [InlineData("--clean-profiles=TRUE")]
    [InlineData("--CLEAN-PROFILES=1")]
    [InlineData("--clean-profiles=0", "--clean-profiles=1")]
    public void Option_TurnsCleanupOn(params string[] args)
    {
        Assert.True(CreateCleanupService(args).IsEnabled);
        Assert.Empty(_logger.Warnings);
    }

    [Theory]
    [InlineData("--clean-profiles=0")]
    [InlineData("--clean-profiles=false")]
    [InlineData("--clean-profiles=False")]
    [InlineData("--clean-profiles=1", "--clean-profiles=0")]
    public void Option_TurnsCleanupOff(params string[] args)
    {
        Assert.False(CreateCleanupService(args).IsEnabled);
        Assert.Empty(_logger.Warnings);
    }

    [Theory]
    [InlineData("--clean-profiles=maybe")]
    [InlineData("--clean-profiles=")]
    [InlineData("--clean-profiles=yes")]
    [InlineData("--clean-profiles= 0")]
    public void Option_WithUnknownValue_IsSkipped(string arg)
    {
        Assert.False(CreateCleanupService("--clean-profiles=0", arg).IsEnabled);

        Assert.Contains("is none of 1, 0, true or false", Assert.Single(_logger.Warnings));
    }

    [Fact]
    public void Option_WithoutValue_IsSkipped()
    {
        Assert.True(CreateCleanupService("--clean-profiles").IsEnabled);

        Assert.Contains("needs a value", Assert.Single(_logger.Warnings));
    }

    [Fact]
    public void Option_IsReadOnce()
    {
        var service = CreateCleanupService("--clean-profiles=maybe");

        _ = service.IsEnabled;
        _ = service.IsEnabled;
        service.CleanUpTemporaryProfiles();

        Assert.Single(_logger.Warnings);
    }

    [Fact]
    public void Cleanup_RemovesUnlockedTemporaryProfile()
    {
        CreateProfile(TemporaryProfileName);

        CreateCleanupService().CleanUpTemporaryProfiles();

        Assert.False(Directory.Exists(ProfilePath(TemporaryProfileName)));
        Assert.Empty(_logger.Warnings);
    }

    [Fact]
    public void Cleanup_RemovesTemporaryProfileWithoutLockFile()
    {
        CreateProfile(TemporaryProfileName, withLockFile: false);

        CreateCleanupService().CleanUpTemporaryProfiles();

        Assert.False(Directory.Exists(ProfilePath(TemporaryProfileName)));
    }

    [Fact]
    public void Cleanup_KeepsLockedTemporaryProfile()
    {
        CreateProfile(TemporaryProfileName);
        CreateProfile(".temp-87654321");
        using var profileLock = CreateLockService().Lock(TemporaryProfileName);

        CreateCleanupService().CleanUpTemporaryProfiles();

        Assert.True(File.Exists(Path.Combine(ProfilePath(TemporaryProfileName), ShebratDataFolders.SessionFileName)));
        Assert.False(Directory.Exists(ProfilePath(".temp-87654321")));
        Assert.Empty(_logger.Warnings);
    }

    [Theory]
    [InlineData("default")]
    [InlineData(".existing")]
    [InlineData(".temp")]
    [InlineData("my.temp-12345678")]
    public void Cleanup_KeepsOtherProfiles(string profileName)
    {
        CreateProfile(profileName);

        CreateCleanupService().CleanUpTemporaryProfiles();

        Assert.True(File.Exists(Path.Combine(ProfilePath(profileName), ShebratDataFolders.SessionFileName)));
    }

    [Fact]
    public void Cleanup_TurnedOff_RemovesNothing()
    {
        CreateProfile(TemporaryProfileName);

        CreateCleanupService("--clean-profiles=0").CleanUpTemporaryProfiles();

        Assert.True(Directory.Exists(ProfilePath(TemporaryProfileName)));
    }

    [Fact]
    public void Cleanup_LeavesRemovedProfileFreeToLock()
    {
        CreateProfile(TemporaryProfileName);

        CreateCleanupService().CleanUpTemporaryProfiles();

        using var profileLock = CreateLockService().Lock(TemporaryProfileName);
        Assert.NotNull(profileLock);
    }

    [Fact]
    public void Cleanup_WithoutLocationProvider_RemovesNothing()
    {
        CreateProfile(TemporaryProfileName);

        new LaunchProfileCleanupService(_fileSystem, NullLogger<LaunchProfileCleanupService>.Instance, null, []).CleanUpTemporaryProfiles();

        Assert.True(Directory.Exists(ProfilePath(TemporaryProfileName)));
    }

    [Fact]
    public void Cleanup_WithoutProfiles_DoesNothing()
    {
        CreateCleanupService().CleanUpTemporaryProfiles();

        Assert.Empty(_logger.Warnings);
    }

    [Fact]
    public async Task Manager_Start_RemovesOtherTemporaryProfiles()
    {
        CreateProfile(TemporaryProfileName);
        CreateProfile("default");
        using var services = BuildServices("--profile", "debug");
        var manager = services.GetRequiredService<IShebratSessionManager>();

        await manager.StartAsync(TestContext.Current.CancellationToken);

        Assert.False(Directory.Exists(ProfilePath(TemporaryProfileName)));
        Assert.True(Directory.Exists(ProfilePath("default")));
        await manager.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Manager_Start_KeepsTemporaryProfileOfItsRun()
    {
        CreateProfile(TemporaryProfileName);
        using var services = BuildServices("--profile", ":temp");
        var manager = services.GetRequiredService<IShebratSessionManager>();

        await manager.StartAsync(TestContext.Current.CancellationToken);

        var profileName = manager.HostRuntimeSession.EngineSession.ProfileName;
        Assert.True(LaunchProfileSelectorService.IsTemporaryProfileName(profileName));
        Assert.True(File.Exists(Path.Combine(ProfilePath(profileName), ShebratDataFolders.SessionFileName)));
        Assert.False(Directory.Exists(ProfilePath(TemporaryProfileName)));
        await manager.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Manager_Start_WithCleanupTurnedOff_KeepsTemporaryProfiles()
    {
        CreateProfile(TemporaryProfileName);
        using var services = BuildServices("--clean-profiles=0");
        var manager = services.GetRequiredService<IShebratSessionManager>();

        await manager.StartAsync(TestContext.Current.CancellationToken);

        Assert.True(Directory.Exists(ProfilePath(TemporaryProfileName)));
        await manager.StopAsync(TestContext.Current.CancellationToken);
    }
}