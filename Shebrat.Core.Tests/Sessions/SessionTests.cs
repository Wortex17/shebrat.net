using System.IO.Abstractions;
using System.IO.Abstractions.TestingHelpers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Shebrat.Core.Hosting;
using Shebrat.Core.Sessions;
using Shebrat.Core.Settings;
using Shebrat.Core.Settings.Defaults;
using Shebrat.Core.Settings.Persistence;

namespace Shebrat.Core.Tests.Sessions;

public class SessionTests
{
    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow()
        {
            return Now;
        }
    }

    private const string HostName = "TestHost";
    private const string EngineName = "TestEngine";

    private static readonly DateTimeOffset FirstTime = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
    private static readonly DateTimeOffset SecondTime = new(2026, 2, 3, 4, 5, 6, TimeSpan.Zero);

    private readonly MockFileSystem _fileSystem = new();
    private readonly FixedTimeProvider _timeProvider = new(FirstTime);

    private ProfileDataLocations CreateLocations(string folderName = "engine")
    {
        var folder = _fileSystem.Path.Combine(_fileSystem.Path.GetTempPath(), "session-tests", folderName);
        return new ProfileDataLocations(folder, folder,
            _fileSystem.Path.Combine(folder, ShebratDataFolders.SettingsFileName), _fileSystem.Path.Combine(folder, ShebratDataFolders.SessionFileName));
    }

    private void WriteFile(string filePath, string content)
    {
        _fileSystem.Directory.CreateDirectory(_fileSystem.Path.GetDirectoryName(filePath)!);
        _fileSystem.File.WriteAllText(filePath, content);
    }

    private ServiceProvider BuildServices(ShebratHostSettings? settings)
    {
        return new ServiceCollection()
            .AddLogging()
            .AddSingleton<IFileSystem>(_fileSystem)
            .AddSingleton<TimeProvider>(_timeProvider)
            .AddSingleton<IHostEnvironment>(new HostingEnvironment { ApplicationName = HostName })
            .AddShebratSessionSetup([], settings)
            .BuildServiceProvider();
    }

    private ServiceProvider BuildServices()
    {
        return BuildServices(new ShebratHostSettings(EngineName));
    }

    [Fact]
    public void EngineSession_WithoutStoredSession_StartsNew()
    {
        var session = new CoreEngineSession(_fileSystem, "default", CreateLocations(), FirstTime);

        Assert.NotEqual(Guid.Empty, session.Id);
        Assert.Equal("default", session.ProfileName);
        Assert.Equal(FirstTime, session.CreatedAt);
        Assert.Null(session.LastStartedAt);
        Assert.True(session.IsPersistable);
        Assert.Null(session.LoadError);
        Assert.False(_fileSystem.File.Exists(session.Locations!.SessionFilePath));
    }

    [Fact]
    public async Task Session_WithoutLocations_IsNotPersistable()
    {
        var session = new CoreEngineSession(_fileSystem, "default", null, FirstTime);

        Assert.False(session.IsPersistable);
        Assert.Null(session.LoadError);
        await Assert.ThrowsAsync<InvalidOperationException>(() => session.SaveAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Session_Save_ThenLoad_ContinuesSession()
    {
        var locations = CreateLocations();
        var session = new CoreEngineSession(_fileSystem, "default", locations, FirstTime);
        session.MarkStarted(SecondTime);
        await session.SaveAsync(TestContext.Current.CancellationToken);

        var continued = new CoreEngineSession(_fileSystem, "default", locations, SecondTime);

        Assert.Equal(session.Id, continued.Id);
        Assert.Equal(FirstTime, continued.CreatedAt);
        Assert.Equal(SecondTime, continued.LastStartedAt);
        Assert.True(continued.IsPersistable);
    }

    [Fact]
    public async Task Session_Save_CreatesFolderAndLeavesNoTemporaryFile()
    {
        var locations = CreateLocations();
        var session = new CoreEngineSession(_fileSystem, "default", locations, FirstTime);

        await session.SaveAsync(TestContext.Current.CancellationToken);

        Assert.Equal([locations.SessionFilePath], _fileSystem.Directory.GetFiles(locations.StateFolderPath));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{ "id": "not a guid" }""")]
    public async Task Session_WithInvalidStoredSession_StartsAnewAndKeepsTheFile(string content)
    {
        var locations = CreateLocations();
        WriteFile(locations.SessionFilePath, content);

        var session = new CoreEngineSession(_fileSystem, "default", locations, FirstTime);

        Assert.False(session.IsPersistable);
        Assert.Contains(locations.SessionFilePath, session.LoadError);
        Assert.Equal(FirstTime, session.CreatedAt);
        await Assert.ThrowsAsync<InvalidOperationException>(() => session.SaveAsync(TestContext.Current.CancellationToken));
        Assert.Equal(content, _fileSystem.File.ReadAllText(locations.SessionFilePath));
    }

    [Fact]
    public void Session_LoadsHandEditedFile()
    {
        var locations = CreateLocations();
        var id = Guid.NewGuid();
        WriteFile(locations.SessionFilePath, $$"""
            {
              // Edited by hand
              "id": "{{id}}",
              "createdAt": "2026-01-02T03:04:05+00:00",
            }
            """);

        var session = new CoreEngineSession(_fileSystem, "default", locations, SecondTime);

        Assert.True(session.IsPersistable);
        Assert.Equal(id, session.Id);
        Assert.Equal(FirstTime, session.CreatedAt);
        Assert.Null(session.LastStartedAt);
    }

    [Fact]
    public void HostRuntimeSession_ContinuesSessionsOfItsHostSession()
    {
        var engineSession = new CoreEngineSession(_fileSystem, "default", CreateLocations(), FirstTime);
        var hostSession = new CoreHostSession(_fileSystem, engineSession, CreateLocations("host"), FirstTime);

        var runtimeSession = new CoreHostRuntimeSession(hostSession, SecondTime);

        Assert.Same(engineSession, hostSession.EngineSession);
        Assert.Same(hostSession, runtimeSession.HostSession);
        Assert.Same(engineSession, runtimeSession.EngineSession);
        Assert.Equal(SecondTime, runtimeSession.CreatedAt);
        Assert.NotEqual(hostSession.Id, runtimeSession.Id);
        Assert.NotEqual(engineSession.Id, hostSession.Id);
    }

    [Fact]
    public void Factory_CreatesSessionsOfDefaultProfile()
    {
        using var services = BuildServices();
        var locationProvider = services.GetRequiredService<IProfileDataLocationProviderService>();
        Assert.True(locationProvider.TryGetEngineLocations(CoreHostRuntimeSessionFactory.DefaultProfileName, out var engineLocations));
        Assert.True(locationProvider.TryGetHostLocations(CoreHostRuntimeSessionFactory.DefaultProfileName, out var hostLocations));

        var session = new CoreHostRuntimeSessionFactory().CreateHostRuntimeSession(services);

        Assert.Equal("default", session.EngineSession.ProfileName);
        Assert.Equal(engineLocations, session.EngineSession.Locations);
        Assert.Equal(hostLocations, session.HostSession.Locations);
        Assert.True(session.EngineSession.IsPersistable);
        Assert.True(session.HostSession.IsPersistable);
        Assert.Equal(FirstTime, session.CreatedAt);
        Assert.Equal(FirstTime, session.EngineSession.CreatedAt);
        Assert.Equal(FirstTime, session.HostSession.CreatedAt);
    }

    [Fact]
    public void Factory_WithoutEngineName_CreatesSessionsInMemoryOnly()
    {
        using var services = BuildServices(null);

        var session = new CoreHostRuntimeSessionFactory().CreateHostRuntimeSession(services);

        Assert.Null(session.EngineSession.Locations);
        Assert.Null(session.HostSession.Locations);
        Assert.False(session.EngineSession.IsPersistable);
        Assert.False(session.HostSession.IsPersistable);
    }

    [Fact]
    public void Factory_WithoutLocationProvider_CreatesSessionsInMemoryOnly()
    {
        using var services = new ServiceCollection().AddSingleton<IFileSystem>(_fileSystem).BuildServiceProvider();

        var session = new CoreHostRuntimeSessionFactory().CreateHostRuntimeSession(services);

        Assert.False(session.EngineSession.IsPersistable);
        Assert.False(session.HostSession.IsPersistable);
    }

    [Fact]
    public void Factory_WithInvalidStoredEngineSession_StartsOnlyItAnew()
    {
        using var services = BuildServices();
        Assert.True(services.GetRequiredService<IProfileDataLocationProviderService>()
            .TryGetEngineLocations(CoreHostRuntimeSessionFactory.DefaultProfileName, out var engineLocations));
        WriteFile(engineLocations.SessionFilePath, "not json");

        var session = new CoreHostRuntimeSessionFactory().CreateHostRuntimeSession(services);

        Assert.False(session.EngineSession.IsPersistable);
        Assert.True(session.HostSession.IsPersistable);
    }

    [Fact]
    public void Manager_CreatesHostRuntimeSessionOnFirstAccessOnly()
    {
        using var services = BuildServices();
        var manager = services.GetRequiredService<IShebratSessionManager>();

        Assert.Same(manager.HostRuntimeSession, manager.HostRuntimeSession);
    }

    [Fact]
    public async Task Manager_Start_MarksSessionsStartedAndSavesThem()
    {
        using var services = BuildServices();
        var manager = services.GetRequiredService<IShebratSessionManager>();
        _timeProvider.Now = SecondTime;

        await manager.StartAsync(TestContext.Current.CancellationToken);

        var session = manager.HostRuntimeSession;
        Assert.Equal(SecondTime, session.EngineSession.LastStartedAt);
        Assert.Equal(SecondTime, session.HostSession.LastStartedAt);
        Assert.True(_fileSystem.File.Exists(session.EngineSession.Locations!.SessionFilePath));
        Assert.True(_fileSystem.File.Exists(session.HostSession.Locations!.SessionFilePath));
    }

    [Fact]
    public async Task Manager_Stop_SavesSessions()
    {
        using var services = BuildServices();
        var manager = services.GetRequiredService<IShebratSessionManager>();
        await manager.StartAsync(TestContext.Current.CancellationToken);
        var sessionFilePath = manager.HostRuntimeSession.HostSession.Locations!.SessionFilePath;
        _fileSystem.File.Delete(sessionFilePath);

        await manager.StopAsync(TestContext.Current.CancellationToken);

        Assert.True(_fileSystem.File.Exists(sessionFilePath));
    }

    [Fact]
    public async Task Manager_StopWithoutSessions_StoresNothing()
    {
        using var services = BuildServices();
        var manager = services.GetRequiredService<IShebratSessionManager>();

        await manager.StopAsync(TestContext.Current.CancellationToken);

        Assert.Empty(_fileSystem.AllFiles);
    }

    [Fact]
    public async Task Manager_ContinuesSessionsOfEarlierRuns()
    {
        IHostRuntimeSession firstSession;
        using (var services = BuildServices())
        {
            var manager = services.GetRequiredService<IShebratSessionManager>();
            await manager.StartAsync(TestContext.Current.CancellationToken);
            firstSession = manager.HostRuntimeSession;
        }
        _timeProvider.Now = SecondTime;

        using var laterServices = BuildServices();
        var laterSession = laterServices.GetRequiredService<IShebratSessionManager>().HostRuntimeSession;

        Assert.NotEqual(firstSession.Id, laterSession.Id);
        Assert.Equal(firstSession.EngineSession.Id, laterSession.EngineSession.Id);
        Assert.Equal(firstSession.HostSession.Id, laterSession.HostSession.Id);
        Assert.Equal(FirstTime, laterSession.EngineSession.CreatedAt);
        Assert.Equal(FirstTime, laterSession.EngineSession.LastStartedAt);
        Assert.Equal(SecondTime, laterSession.CreatedAt);
    }

    [Fact]
    public void Settings_StoreProfileLayersWhereTheSessionsKeepTheirSettings()
    {
        var settings = new ShebratHostSettings(EngineName);
        using var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IFileSystem>(_fileSystem)
            .AddSingleton<IHostEnvironment>(new HostingEnvironment { ApplicationName = HostName })
            .AddShebratSettingsSetup([], settings)
            .AddShebratSessionSetup([], settings)
            .BuildServiceProvider();
        var locator = services.GetRequiredService<ISettingsPersistenceLocatorService>();
        var session = services.GetRequiredService<IShebratSessionManager>().HostRuntimeSession;

        Assert.True(locator.TryGetLayerFilePath(DefaultSettingLayerNames.EngineProfile, out var engineProfilePath));
        Assert.True(locator.TryGetLayerFilePath(DefaultSettingLayerNames.HostProfile, out var hostProfilePath));

        Assert.Equal(session.EngineSession.Locations!.SettingsFilePath, engineProfilePath);
        Assert.Equal(session.HostSession.Locations!.SettingsFilePath, hostProfilePath);
    }

    [Fact]
    public void Settings_WithoutSessions_DoNotStoreProfileLayers()
    {
        using var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IFileSystem>(_fileSystem)
            .AddSingleton<IHostEnvironment>(new HostingEnvironment { ApplicationName = HostName })
            .AddShebratSettingsSetup([], new ShebratHostSettings(EngineName))
            .BuildServiceProvider();

        var persistableLayerNames = services.GetRequiredService<IShebratSettingsService>().GetPersistableLayers().Select(layer => layer.LayerName).ToList();

        Assert.Contains(DefaultSettingLayerNames.HostUser, persistableLayerNames);
        Assert.DoesNotContain(DefaultSettingLayerNames.EngineProfile, persistableLayerNames);
        Assert.DoesNotContain(DefaultSettingLayerNames.HostProfile, persistableLayerNames);
    }
}