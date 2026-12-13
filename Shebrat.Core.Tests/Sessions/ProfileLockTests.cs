using System.Diagnostics.CodeAnalysis;
using System.IO.Abstractions;
using System.IO.Abstractions.TestingHelpers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Shebrat.Core.Hosting;
using Shebrat.Core.Sessions;

namespace Shebrat.Core.Tests.Sessions;

/// <summary>
/// The mock file system does not enforce file sharing, so the file lock itself is tested in a temporary folder on disk
/// </summary>
public sealed class ProfileLockTests : IDisposable
{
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
            locations = CreateLocations(profileName, "hosts", hostName);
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
            return [];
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

    /// <summary>
    /// Has no place for any Profile, like a provider without an Engine name
    /// </summary>
    private sealed class NoLocationProvider : IProfileDataLocationProviderService
    {
        public bool TryGetEngineLocations(string profileName, [NotNullWhen(true)] out ProfileDataLocations? locations)
        {
            locations = null;
            return false;
        }

        public bool TryGetHostLocations(string profileName, [NotNullWhen(true)] out ProfileDataLocations? locations)
        {
            locations = null;
            return false;
        }

        public bool TryGetHostLocations(string profileName, string hostName, [NotNullWhen(true)] out ProfileDataLocations? locations)
        {
            locations = null;
            return false;
        }

        public bool TryGetLockFilePath(string profileName, [NotNullWhen(true)] out string? lockFilePath)
        {
            lockFilePath = null;
            return false;
        }

        public bool TryGetHostStateFilePath([NotNullWhen(true)] out string? filePath)
        {
            filePath = null;
            return false;
        }

        public IReadOnlyList<string> FindProfileNames()
        {
            return [];
        }

        public IReadOnlyList<string> FindHostNames(string profileName)
        {
            return [];
        }
    }

    /// <summary>
    /// Records locking and releasing; <see cref="LockedProfiles"/> are held by another Host Runtime Session
    /// </summary>
    private sealed class FakeProfileLockService : IProfileLockService
    {
        public HashSet<string> LockedProfiles { get; } = [];

        public List<string> Calls { get; } = [];

        public Action<string>? OnRelease { get; set; }

        public IDisposable? Lock(string profileName)
        {
            if (LockedProfiles.Contains(profileName))
                throw new ProfileLockedException(profileName, "profile.lock");
            Calls.Add($"Lock:{profileName}");
            return new Release(() =>
            {
                Calls.Add($"Release:{profileName}");
                OnRelease?.Invoke(profileName);
            });
        }

        public bool IsLocked(string profileName)
        {
            return LockedProfiles.Contains(profileName);
        }

        private sealed class Release(Action release) : IDisposable
        {
            public void Dispose()
            {
                release();
            }
        }
    }

    private const string HostName = "TestHost";
    private const string EngineName = "TestEngine";
    private const string ProfileName = "default";

    private readonly FileSystem _diskFileSystem = new();
    private readonly string _rootPath = Path.Combine(Path.GetTempPath(), "shebrat-lock-tests", Guid.NewGuid().ToString("N"));
    private readonly MockFileSystem _fileSystem = new();
    private readonly FakeProfileLockService _lockService = new();

    public void Dispose()
    {
        if (Directory.Exists(_rootPath))
            Directory.Delete(_rootPath, true);
    }

    private ProfileLockService CreateDiskLockService()
    {
        return new ProfileLockService(_diskFileSystem, new FolderLocationProvider(_diskFileSystem, _rootPath));
    }

    private string GetDiskLockFilePath(string profileName = ProfileName)
    {
        return Path.Combine(_rootPath, profileName, ShebratDataFolders.ProfileLockFileName);
    }

    /// <summary>
    /// The session setup on disk, with the default <see cref="ProfileLockService"/>
    /// </summary>
    private ServiceProvider BuildDiskServices()
    {
        return new ServiceCollection()
            .AddLogging()
            .AddSingleton<IFileSystem>(_diskFileSystem)
            .AddSingleton<IHostEnvironment>(new HostingEnvironment { ApplicationName = HostName })
            .AddSingleton<IProfileDataLocationProviderService>(new FolderLocationProvider(_diskFileSystem, _rootPath))
            .AddShebratSessionSetup([], new ShebratHostSettings(EngineName))
            .BuildServiceProvider();
    }

    /// <summary>
    /// The session setup in the mock file system, with <see cref="_lockService"/>
    /// </summary>
    private ServiceProvider BuildServices()
    {
        return new ServiceCollection()
            .AddLogging()
            .AddSingleton<IFileSystem>(_fileSystem)
            .AddSingleton<IHostEnvironment>(new HostingEnvironment { ApplicationName = HostName })
            .AddSingleton<IProfileLockService>(_lockService)
            .AddShebratSessionSetup([], new ShebratHostSettings(EngineName))
            .BuildServiceProvider();
    }

    [Fact]
    public void LockService_Lock_CreatesLockFileAndHoldsIt()
    {
        var lockService = CreateDiskLockService();

        using var profileLock = lockService.Lock(ProfileName);

        Assert.NotNull(profileLock);
        Assert.True(File.Exists(GetDiskLockFilePath()));
        Assert.True(lockService.IsLocked(ProfileName));
    }

    [Fact]
    public void LockService_LockWhileLocked_Throws()
    {
        var lockService = CreateDiskLockService();
        using var profileLock = lockService.Lock(ProfileName);

        var exception = Assert.Throws<ProfileLockedException>(() => CreateDiskLockService().Lock(ProfileName));

        Assert.Equal(ProfileName, exception.ProfileName);
        Assert.Equal(GetDiskLockFilePath(), exception.LockFilePath);
        Assert.IsAssignableFrom<IOException>(exception.InnerException);
    }

    [Fact]
    public void LockService_AfterRelease_IsFreeAndKeepsTheLockFile()
    {
        var lockService = CreateDiskLockService();
        lockService.Lock(ProfileName)!.Dispose();

        Assert.False(lockService.IsLocked(ProfileName));
        Assert.True(File.Exists(GetDiskLockFilePath()));
        using var profileLock = lockService.Lock(ProfileName);
        Assert.True(lockService.IsLocked(ProfileName));
    }

    [Fact]
    public void LockService_LocksProfilesApart()
    {
        var lockService = CreateDiskLockService();
        using var defaultLock = lockService.Lock(ProfileName);

        using var debugLock = lockService.Lock("debug");

        Assert.NotNull(debugLock);
        Assert.True(lockService.IsLocked("debug"));
    }

    [Fact]
    public void LockService_IsLocked_WithoutLockFile_IsFalseAndCreatesNone()
    {
        var lockService = CreateDiskLockService();

        Assert.False(lockService.IsLocked(ProfileName));
        Assert.False(File.Exists(GetDiskLockFilePath()));
    }

    [Fact]
    public void LockService_WithoutLockFileLocation_LocksNothing()
    {
        var lockService = new ProfileLockService(_fileSystem, new NoLocationProvider());

        Assert.Null(lockService.Lock(ProfileName));
        Assert.False(lockService.IsLocked(ProfileName));
        Assert.Empty(_fileSystem.AllFiles);
    }

    [Fact]
    public void LocationProvider_KeepsLockFileInStateFolderOfProfile()
    {
        var provider = new ProfileDataLocationProviderService(_fileSystem, new HostingEnvironment { ApplicationName = HostName }, EngineName);

        Assert.True(provider.TryGetLockFilePath(ProfileName, out var lockFilePath));
        Assert.True(provider.TryGetEngineLocations(ProfileName, out var locations));

        Assert.Equal(Path.Combine(locations.FolderPath, "profile.lock"), lockFilePath);
        Assert.False(new ProfileDataLocationProviderService(_fileSystem, new HostingEnvironment { ApplicationName = HostName }, null)
            .TryGetLockFilePath(ProfileName, out _));
    }

    [Fact]
    public void Factory_LocksProfileAndSessionReleasesIt()
    {
        using var services = BuildServices();

        var session = new CoreHostRuntimeSessionFactory().CreateHostRuntimeSession(services);

        Assert.Equal([$"Lock:{ProfileName}"], _lockService.Calls);
        session.Dispose();
        Assert.Equal([$"Lock:{ProfileName}", $"Release:{ProfileName}"], _lockService.Calls);
    }

    [Fact]
    public void Factory_WithLockedProfile_ThrowsBeforeLoadingSessions()
    {
        using var services = BuildServices();
        _lockService.LockedProfiles.Add(ProfileName);
        Assert.True(services.GetRequiredService<IProfileDataLocationProviderService>().TryGetEngineLocations(ProfileName, out var locations));
        _fileSystem.AddFile(locations.SessionFilePath, new MockFileData("not json"));

        var exception = Assert.Throws<ProfileLockedException>(() => new CoreHostRuntimeSessionFactory().CreateHostRuntimeSession(services));

        Assert.Equal(ProfileName, exception.ProfileName);
        Assert.Empty(_lockService.Calls);
    }

    [Fact]
    public void Factory_WhenCreatingSessionsFails_ReleasesLock()
    {
        using var services = new ServiceCollection()
            .AddSingleton<IProfileLockService>(_lockService)
            .BuildServiceProvider();

        Assert.Throws<InvalidOperationException>(() => new CoreHostRuntimeSessionFactory().CreateHostRuntimeSession(services));

        Assert.Equal([$"Lock:{ProfileName}", $"Release:{ProfileName}"], _lockService.Calls);
    }

    [Fact]
    public async Task Manager_WithLockedProfile_ThrowsOnStartAndEveryAccess()
    {
        using var services = BuildServices();
        _lockService.LockedProfiles.Add(ProfileName);
        var manager = services.GetRequiredService<IShebratSessionManager>();

        await Assert.ThrowsAsync<ProfileLockedException>(() => manager.StartAsync(TestContext.Current.CancellationToken));

        Assert.Throws<ProfileLockedException>(() => manager.HostRuntimeSession);
        await manager.StopAsync(TestContext.Current.CancellationToken);
        Assert.Empty(_lockService.Calls);
        Assert.Empty(_fileSystem.AllFiles);
    }

    [Fact]
    public async Task Manager_Stop_SavesSessionsBeforeReleasingLock()
    {
        using var services = BuildServices();
        var manager = services.GetRequiredService<IShebratSessionManager>();
        await manager.StartAsync(TestContext.Current.CancellationToken);
        var sessionFilePath = manager.HostRuntimeSession.HostSession.Locations!.SessionFilePath;
        _fileSystem.File.Delete(sessionFilePath);
        var isSavedOnRelease = false;
        _lockService.OnRelease = _ => isSavedOnRelease = _fileSystem.File.Exists(sessionFilePath);

        await manager.StopAsync(TestContext.Current.CancellationToken);

        Assert.True(isSavedOnRelease);
        Assert.Equal([$"Lock:{ProfileName}", $"Release:{ProfileName}"], _lockService.Calls);
    }

    [Fact]
    public void Manager_Dispose_ReleasesLock()
    {
        var services = BuildServices();
        _ = services.GetRequiredService<IShebratSessionManager>().HostRuntimeSession;

        services.Dispose();

        Assert.Equal([$"Lock:{ProfileName}", $"Release:{ProfileName}"], _lockService.Calls);
    }

    [Fact]
    public async Task Manager_WithoutSessions_LocksNothing()
    {
        var services = BuildServices();
        var manager = services.GetRequiredService<IShebratSessionManager>();

        await manager.StopAsync(TestContext.Current.CancellationToken);
        services.Dispose();

        Assert.Empty(_lockService.Calls);
    }

    [Fact]
    public async Task Discover_ReportsLockedProfiles()
    {
        using var services = BuildServices();
        var locationProvider = services.GetRequiredService<IProfileDataLocationProviderService>();
        foreach (var profileName in new[] { "debug", ProfileName })
        {
            Assert.True(locationProvider.TryGetEngineLocations(profileName, out var locations));
            await PersistedSessionFile.WriteAsync(_fileSystem, locations.SessionFilePath, new PersistedSessionInfo(Guid.NewGuid(), DateTimeOffset.UtcNow, null),
                TestContext.Current.CancellationToken);
        }
        _lockService.LockedProfiles.Add("debug");

        var sessions = services.GetRequiredService<IShebratSessionManager>().DiscoverSessions();

        Assert.Equal([("debug", true), (ProfileName, false)], sessions.EngineSessions.Select(session => (session.ProfileName, session.IsLocked)));
    }

    [Fact]
    public async Task OnDisk_SecondHostRuntimeSessionInLockedProfile_IsRefusedUntilTheFirstStops()
    {
        using var firstServices = BuildDiskServices();
        var firstManager = firstServices.GetRequiredService<IShebratSessionManager>();
        await firstManager.StartAsync(TestContext.Current.CancellationToken);

        using (var secondServices = BuildDiskServices())
        {
            var secondManager = secondServices.GetRequiredService<IShebratSessionManager>();
            await Assert.ThrowsAsync<ProfileLockedException>(() => secondManager.StartAsync(TestContext.Current.CancellationToken));
        }
        await firstManager.StopAsync(TestContext.Current.CancellationToken);

        using var laterServices = BuildDiskServices();
        var laterManager = laterServices.GetRequiredService<IShebratSessionManager>();
        await laterManager.StartAsync(TestContext.Current.CancellationToken);
        Assert.Equal(firstManager.HostRuntimeSession.EngineSession.Id, laterManager.HostRuntimeSession.EngineSession.Id);
        await laterManager.StopAsync(TestContext.Current.CancellationToken);
    }
}