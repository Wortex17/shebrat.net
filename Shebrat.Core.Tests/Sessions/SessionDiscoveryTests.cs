using System.IO.Abstractions;
using System.IO.Abstractions.TestingHelpers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Logging;
using Shebrat.Core.Hosting;
using Shebrat.Core.Sessions;

namespace Shebrat.Core.Tests.Sessions;

public class SessionDiscoveryTests
{
    private const string HostName = "TestHost";
    private const string EngineName = "TestEngine";

    private static readonly DateTimeOffset FirstTime = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
    private static readonly DateTimeOffset SecondTime = new(2026, 2, 3, 4, 5, 6, TimeSpan.Zero);

    private readonly MockFileSystem _fileSystem = new();

    private ServiceProvider BuildServices(params string[] args)
    {
        return new ServiceCollection()
            .AddLogging()
            .AddSingleton<IFileSystem>(_fileSystem)
            .AddSingleton<IHostEnvironment>(new HostingEnvironment { ApplicationName = HostName })
            .AddShebratSessionSetup(args, new ShebratHostSettings(EngineName))
            .BuildServiceProvider();
    }

    private static ProfileDataLocations GetEngineLocations(IServiceProvider services, string profileName)
    {
        Assert.True(services.GetRequiredService<IProfileDataLocationProviderService>().TryGetEngineLocations(profileName, out var locations));
        return locations;
    }

    private static ProfileDataLocations GetHostLocations(IServiceProvider services, string profileName, string hostName)
    {
        Assert.True(services.GetRequiredService<IProfileDataLocationProviderService>().TryGetHostLocations(profileName, hostName, out var locations));
        return locations;
    }

    private async Task<PersistedSessionInfo> StoreSessionAsync(ProfileDataLocations locations, DateTimeOffset createdAt)
    {
        var info = new PersistedSessionInfo(Guid.NewGuid(), createdAt, SecondTime);
        await PersistedSessionFile.WriteAsync(_fileSystem, locations.SessionFilePath, info, TestContext.Current.CancellationToken);
        return info;
    }

    private void WriteFile(string filePath, string content)
    {
        _fileSystem.Directory.CreateDirectory(_fileSystem.Path.GetDirectoryName(filePath)!);
        _fileSystem.File.WriteAllText(filePath, content);
    }

    [Fact]
    public async Task SessionFile_WriteThenRead_KeepsInfo()
    {
        var filePath = _fileSystem.Path.Combine(_fileSystem.Path.GetTempPath(), "session-tests", "session.json");
        var info = new PersistedSessionInfo(Guid.NewGuid(), FirstTime, SecondTime);

        await PersistedSessionFile.WriteAsync(_fileSystem, filePath, info, TestContext.Current.CancellationToken);

        Assert.True(PersistedSessionFile.TryRead(_fileSystem, filePath, out var readInfo));
        Assert.Equal(info, readInfo);
    }

    [Fact]
    public void SessionFile_ReadsNoMissingFile()
    {
        var filePath = _fileSystem.Path.Combine(_fileSystem.Path.GetTempPath(), "session-tests", "session.json");

        Assert.False(PersistedSessionFile.TryRead(_fileSystem, filePath, out var info));
        Assert.Null(info);
    }

    [Fact]
    public async Task Discover_InCopyOfProfile_ReportsOnlyTheCopyAsCurrent()
    {
        using var services = BuildServices("--profile", ":temp:debug");
        var engineInfo = await StoreSessionAsync(GetEngineLocations(services, "debug"), FirstTime);
        var hostInfo = await StoreSessionAsync(GetHostLocations(services, "debug", HostName), FirstTime);
        var otherHostInfo = await StoreSessionAsync(GetHostLocations(services, "debug", "sample-server"), FirstTime);
        var manager = services.GetRequiredService<IShebratSessionManager>();
        var copyProfileName = manager.HostRuntimeSession.EngineSession.ProfileName;

        var sessions = manager.DiscoverSessions();

        // The copy holds the same sessions as the Profile copied, but only the copy runs; a temporary Profile sorts first
        Assert.Equal([(copyProfileName, engineInfo.Id, true), ("debug", engineInfo.Id, false)],
            sessions.EngineSessions.Select(session => (session.ProfileName, session.Info!.Id, session.IsCurrent)));
        Assert.Equal(
            [
                (copyProfileName, "sample-server", otherHostInfo.Id, false),
                (copyProfileName, "testhost", hostInfo.Id, true),
                ("debug", "sample-server", otherHostInfo.Id, false),
                ("debug", "testhost", hostInfo.Id, false),
            ],
            sessions.HostSessions.Select(session => (session.ProfileName, session.HostName, session.Info!.Id, session.IsCurrent)));
    }

    [Fact]
    public void Discover_WithoutStoredSessions_FindsNone()
    {
        using var services = BuildServices();

        var sessions = services.GetRequiredService<IShebratSessionManager>().DiscoverSessions();

        Assert.Empty(sessions.EngineSessions);
        Assert.Empty(sessions.HostSessions);
    }

    [Fact]
    public void Discover_WithoutLocationProvider_FindsNone()
    {
        using var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IFileSystem>(_fileSystem)
            .BuildServiceProvider();
        var manager = new ShebratSessionManager(services, services.GetRequiredService<ILogger<ShebratSessionManager>>(), new CoreHostRuntimeSessionFactory());

        var sessions = manager.DiscoverSessions();

        Assert.Empty(sessions.EngineSessions);
        Assert.Empty(sessions.HostSessions);
    }

    [Fact]
    public async Task Discover_FindsSessionsOfAllProfilesAndHosts()
    {
        using var services = BuildServices();
        var defaultEngine = await StoreSessionAsync(GetEngineLocations(services, "default"), FirstTime);
        var debugEngine = await StoreSessionAsync(GetEngineLocations(services, "debug"), SecondTime);
        var serverHost = await StoreSessionAsync(GetHostLocations(services, "default", "sample-server"), FirstTime);
        var cliHost = await StoreSessionAsync(GetHostLocations(services, "default", "sample-cli"), SecondTime);
        var debugHost = await StoreSessionAsync(GetHostLocations(services, "debug", "sample-cli"), FirstTime);

        var sessions = services.GetRequiredService<IShebratSessionManager>().DiscoverSessions();

        Assert.Equal(["debug", "default"], sessions.EngineSessions.Select(session => session.ProfileName));
        Assert.Equal([debugEngine, defaultEngine], sessions.EngineSessions.Select(session => session.Info));
        Assert.Equal([("debug", "sample-cli"), ("default", "sample-cli"), ("default", "sample-server")],
            sessions.HostSessions.Select(session => (session.ProfileName, session.HostName)));
        Assert.Equal([debugHost, cliHost, serverHost], sessions.HostSessions.Select(session => session.Info));
        Assert.Equal(GetEngineLocations(services, "default"), sessions.EngineSessions[1].Locations);
        Assert.Equal(GetHostLocations(services, "default", "sample-server"), sessions.HostSessions[2].Locations);
        Assert.All(sessions.EngineSessions.Concat<DiscoveredSessionBase>(sessions.HostSessions), session =>
        {
            Assert.Null(session.ReadError);
            Assert.False(session.IsCurrent);
        });
    }

    [Fact]
    public async Task Discover_GetHostSessions_ReturnsHostSessionsOfTheProfile()
    {
        using var services = BuildServices();
        await StoreSessionAsync(GetEngineLocations(services, "default"), FirstTime);
        await StoreSessionAsync(GetEngineLocations(services, "debug"), FirstTime);
        await StoreSessionAsync(GetHostLocations(services, "default", "sample-server"), FirstTime);
        await StoreSessionAsync(GetHostLocations(services, "default", "sample-cli"), FirstTime);
        await StoreSessionAsync(GetHostLocations(services, "debug", "sample-cli"), FirstTime);

        var sessions = services.GetRequiredService<IShebratSessionManager>().DiscoverSessions();
        var debugEngine = sessions.EngineSessions.Single(session => session.ProfileName == "debug");
        var defaultEngine = sessions.EngineSessions.Single(session => session.ProfileName == "default");

        Assert.Equal(["sample-cli"], sessions.GetHostSessions(debugEngine).Select(session => session.HostName));
        Assert.Equal(["sample-cli", "sample-server"], sessions.GetHostSessions(defaultEngine).Select(session => session.HostName));
        Assert.All(sessions.GetHostSessions(defaultEngine), session => Assert.Equal("default", session.ProfileName));
    }

    [Fact]
    public async Task Discover_MarksSessionsOfThisRunCurrent()
    {
        using var services = BuildServices();
        await StoreSessionAsync(GetHostLocations(services, "default", "sample-server"), FirstTime);
        var manager = services.GetRequiredService<IShebratSessionManager>();
        await manager.StartAsync(TestContext.Current.CancellationToken);

        var sessions = manager.DiscoverSessions();

        var engineSession = Assert.Single(sessions.EngineSessions);
        Assert.True(engineSession.IsCurrent);
        Assert.Equal(manager.HostRuntimeSession.EngineSession.Id, engineSession.Info!.Id);
        Assert.Equal([("sample-server", false), ("testhost", true)], sessions.HostSessions.Select(session => (session.HostName, session.IsCurrent)));
    }

    [Fact]
    public async Task Discover_BeforeSessionsAreCreated_MarksNoneCurrent()
    {
        using var services = BuildServices();
        await StoreSessionAsync(GetEngineLocations(services, "default"), FirstTime);
        await StoreSessionAsync(GetHostLocations(services, "default", HostName), FirstTime);

        var sessions = services.GetRequiredService<IShebratSessionManager>().DiscoverSessions();

        Assert.False(Assert.Single(sessions.EngineSessions).IsCurrent);
        Assert.False(Assert.Single(sessions.HostSessions).IsCurrent);
    }

    [Fact]
    public void Discover_WithInvalidSessionFile_ReportsReadError()
    {
        using var services = BuildServices();
        var locations = GetEngineLocations(services, "default");
        WriteFile(locations.SessionFilePath, "not json");

        var sessions = services.GetRequiredService<IShebratSessionManager>().DiscoverSessions();

        var engineSession = Assert.Single(sessions.EngineSessions);
        Assert.Null(engineSession.Info);
        Assert.Contains(locations.SessionFilePath, engineSession.ReadError);
        Assert.False(engineSession.IsCurrent);
        Assert.Equal("not json", _fileSystem.File.ReadAllText(locations.SessionFilePath));
    }

    [Fact]
    public void Discover_FolderWithoutSessionFile_FindsSessionWithoutInfo()
    {
        using var services = BuildServices();
        _fileSystem.Directory.CreateDirectory(GetHostLocations(services, "default", "sample-server").FolderPath);

        var sessions = services.GetRequiredService<IShebratSessionManager>().DiscoverSessions();

        var engineSession = Assert.Single(sessions.EngineSessions);
        Assert.Null(engineSession.Info);
        Assert.Null(engineSession.ReadError);
        var hostSession = Assert.Single(sessions.HostSessions);
        Assert.Null(hostSession.Info);
        Assert.Null(hostSession.ReadError);
    }
}