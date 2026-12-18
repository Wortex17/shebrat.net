using System.Diagnostics.CodeAnalysis;
using System.IO.Abstractions;
using System.IO.Abstractions.TestingHelpers;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Shebrat.Core.Hosting;
using Shebrat.Core.Sessions;
using Shebrat.Core.Settings;
using Shebrat.Core.Settings.Defaults;
using Shebrat.Core.Settings.Persistence;

namespace Shebrat.Core.Tests.Settings;

public class SettingsPersistenceTests
{
    private sealed class ReadOnlyLayer(SettingsLayerStore inner) : IReadableSettingsLayer
    {
        public string LayerName => inner.LayerName;
        public bool TryGetSettingValue<T>(string key, [MaybeNullWhen(false)] out T value) => inner.TryGetSettingValue(key, out value);
        public bool TryGetSettingValueRaw(string key, out JsonNode? rawValue) => inner.TryGetSettingValueRaw(key, out rawValue);
        public void FindReadableSettingsKeys(ICollection<string> keys) => inner.FindReadableSettingsKeys(keys);
    }

    private sealed class FailingSavePersistor : ISettingsPersistor
    {
        public bool IsReadOnly => false;
        public string Location => "nowhere";
        public IReadOnlyDictionary<string, JsonNode?> Load() => new Dictionary<string, JsonNode?>();
        public Task SaveAsync(IReadOnlyDictionary<string, JsonNode?> settings, CancellationToken cancellationToken = default) => Task.FromException(new IOException("Disk full"));
    }

    private sealed class NoSettingsPersistorService : ISettingsPersistorService
    {
        public bool TryCreatePersistor(string layerName, [NotNullWhen(true)] out ISettingsPersistor? persistor)
        {
            persistor = null;
            return false;
        }
    }

    private const string HostName = "TestHost";
    private const string HostFolderName = "testhost";
    private const string EngineName = "TestEngine";

    private static readonly string[] StoredEngineAndHostLayers =
    [
        DefaultSettingLayerNames.EngineSystem, DefaultSettingLayerNames.EngineUser, DefaultSettingLayerNames.HostSystem,
        DefaultSettingLayerNames.HostUser, DefaultSettingLayerNames.EngineProfile, DefaultSettingLayerNames.HostProfile,
    ];

    private readonly MockFileSystem _fileSystem = new();

    private string GetPath(string fileName)
    {
        return _fileSystem.Path.Combine(_fileSystem.Path.GetTempPath(), "settings-tests", fileName);
    }

    private JsonFileSettingsPersistor CreatePersistor(string fileName = "layer.json", bool isReadOnly = false)
    {
        return new JsonFileSettingsPersistor(_fileSystem, GetPath(fileName), isReadOnly);
    }

    private void SetFileReadOnly(string fileName, bool isReadOnly)
    {
        var path = GetPath(fileName);
        var attributes = _fileSystem.File.GetAttributes(path);
        _fileSystem.File.SetAttributes(path, isReadOnly ? attributes | FileAttributes.ReadOnly : attributes & ~FileAttributes.ReadOnly);
    }

    private void WriteFile(string fileName, string content)
    {
        var path = GetPath(fileName);
        _fileSystem.Directory.CreateDirectory(_fileSystem.Path.GetDirectoryName(path)!);
        _fileSystem.File.WriteAllText(path, content);
    }

    private string ReadFile(string fileName)
    {
        return _fileSystem.File.ReadAllText(GetPath(fileName));
    }

    private IHostRuntimeSession CreateHostRuntimeSession(string hostName, string? engineName)
    {
        using var services = new ServiceCollection()
            .AddSingleton<IFileSystem>(_fileSystem)
            .AddSingleton<IHostEnvironment>(new HostingEnvironment { ApplicationName = hostName })
            .AddShebratSessionSetup([], engineName is null ? null : new ShebratHostSettings(engineName))
            .BuildServiceProvider();
        return new CoreHostRuntimeSessionFactory().CreateHostRuntimeSession(services);
    }

    private SettingsPersistenceLocatorService CreateLocator(string hostName = HostName, string? engineName = EngineName)
    {
        return new SettingsPersistenceLocatorService(_fileSystem, new HostingEnvironment { ApplicationName = hostName }, engineName,
            CreateHostRuntimeSession(hostName, engineName));
    }

    private static string ExpectedDataPath(Environment.SpecialFolder folder)
    {
        if (folder == Environment.SpecialFolder.CommonApplicationData && OperatingSystem.IsLinux())
            return "/etc";
        return Environment.GetFolderPath(folder, Environment.SpecialFolderOption.DoNotVerify);
    }

    private static string ExpectedPath(Environment.SpecialFolder folder, params string[] parts)
    {
        return Path.Combine([ExpectedDataPath(folder), "testengine", .. parts, "settings.json"]);
    }

    private ServiceProvider BuildServices()
    {
        return new ServiceCollection()
            .AddLogging()
            .AddSingleton<IFileSystem>(_fileSystem)
            .AddSingleton<IHostEnvironment>(new HostingEnvironment { ApplicationName = HostName })
            .AddShebratSettingsSetup([], new ShebratHostSettings(EngineName: EngineName))
            .AddShebratSessionSetup([], new ShebratHostSettings(EngineName: EngineName))
            .BuildServiceProvider();
    }

    [Fact]
    public void Persistor_LoadsMissingFileAsNoSettings()
    {
        Assert.Empty(CreatePersistor().Load());
    }

    [Fact]
    public void Persistor_FilePath_IsFull()
    {
        Assert.True(_fileSystem.Path.IsPathFullyQualified(new JsonFileSettingsPersistor(_fileSystem, "relative.json").FilePath));
    }

    [Fact]
    public async Task Persistor_SaveThenLoad_KeepsValues()
    {
        var persistor = CreatePersistor();
        var settings = new Dictionary<string, JsonNode?>
        {
            ["number"] = 1.5,
            ["text"] = "hello",
            ["nothing"] = null,
            ["object"] = new JsonObject { ["list"] = new JsonArray(1, "two") },
        };

        await persistor.SaveAsync(settings, TestContext.Current.CancellationToken);
        var loaded = CreatePersistor().Load();

        Assert.Equal(settings.Keys.Order(), loaded.Keys.Order());
        foreach (var (key, rawValue) in settings)
            Assert.True(JsonNode.DeepEquals(rawValue, loaded[key]), key);
    }

    [Fact]
    public async Task Persistor_Save_CreatesDirectory()
    {
        Assert.False(_fileSystem.Directory.Exists(_fileSystem.Path.GetDirectoryName(GetPath("layer.json"))));

        await CreatePersistor().SaveAsync(new Dictionary<string, JsonNode?> { ["key"] = 1 }, TestContext.Current.CancellationToken);

        Assert.True(_fileSystem.File.Exists(GetPath("layer.json")));
    }

    [Fact]
    public async Task Persistor_Save_WritesSortedReadableJson()
    {
        await CreatePersistor().SaveAsync(new Dictionary<string, JsonNode?> { ["b"] = "<ä & ö>", ["a"] = 1 }, TestContext.Current.CancellationToken);

        var json = ReadFile("layer.json");

        Assert.True(json.IndexOf("\"a\"", StringComparison.Ordinal) < json.IndexOf("\"b\"", StringComparison.Ordinal));
        Assert.Contains("\"<ä & ö>\"", json);
        Assert.Contains("\n", json);
    }

    [Fact]
    public async Task Persistor_Save_ReplacesStoredSettings()
    {
        var persistor = CreatePersistor();
        await persistor.SaveAsync(new Dictionary<string, JsonNode?> { ["old"] = 1, ["kept"] = 1 }, TestContext.Current.CancellationToken);

        await persistor.SaveAsync(new Dictionary<string, JsonNode?> { ["kept"] = 2 }, TestContext.Current.CancellationToken);

        var loaded = persistor.Load();
        Assert.Equal(["kept"], loaded.Keys);
        Assert.Equal(2, loaded["kept"]!.GetValue<int>());
    }

    [Fact]
    public async Task Persistor_SaveEmpty_CreatesNoFileOrDirectory()
    {
        await CreatePersistor().SaveAsync(new Dictionary<string, JsonNode?>(), TestContext.Current.CancellationToken);

        Assert.False(_fileSystem.Directory.Exists(_fileSystem.Path.GetDirectoryName(GetPath("layer.json"))));
    }

    [Fact]
    public async Task Persistor_SaveEmpty_KeepsStoredFile()
    {
        const string storedJson = """{ "key": 1 }""";
        WriteFile("layer.json", storedJson);

        await CreatePersistor().SaveAsync(new Dictionary<string, JsonNode?>(), TestContext.Current.CancellationToken);

        Assert.Equal(storedJson, ReadFile("layer.json"));
    }

    [Fact]
    public void Persistor_IsNotReadOnly_ForMissingOrWritableFile()
    {
        var persistor = CreatePersistor();
        Assert.False(persistor.IsReadOnly);

        WriteFile("layer.json", "{}");

        Assert.False(persistor.IsReadOnly);
    }

    [Fact]
    public void Persistor_IsReadOnly_FollowsFileSystem()
    {
        WriteFile("layer.json", "{}");
        var persistor = CreatePersistor();

        SetFileReadOnly("layer.json", true);
        Assert.True(persistor.IsReadOnly);

        SetFileReadOnly("layer.json", false);
        Assert.False(persistor.IsReadOnly);
    }

    [Fact]
    public void Persistor_MadeReadOnly_IsReadOnly_ForMissingOrWritableFile()
    {
        var persistor = CreatePersistor(isReadOnly: true);
        Assert.True(persistor.IsReadOnly);

        WriteFile("layer.json", "{}");

        Assert.True(persistor.IsReadOnly);
    }

    [Fact]
    public async Task Persistor_MadeReadOnly_LoadsButDoesNotSave()
    {
        const string storedJson = """{ "key": 1 }""";
        WriteFile("layer.json", storedJson);
        var persistor = CreatePersistor(isReadOnly: true);

        Assert.Equal(1, persistor.Load()["key"]!.GetValue<int>());
        await Assert.ThrowsAsync<InvalidOperationException>(() => persistor.SaveAsync(new Dictionary<string, JsonNode?> { ["key"] = 2 }, TestContext.Current.CancellationToken));
        Assert.Equal(storedJson, ReadFile("layer.json"));
    }

    [Fact]
    public async Task Layer_SaveWithoutSettings_CreatesNoFile()
    {
        var layer = new SettingsLayerStore("Layer", CreatePersistor());

        await layer.SaveAsync(TestContext.Current.CancellationToken);

        Assert.False(_fileSystem.File.Exists(GetPath("layer.json")));
    }

    [Fact]
    public async Task Persistor_Save_LeavesNoTemporaryFiles()
    {
        var persistor = CreatePersistor();

        await persistor.SaveAsync(new Dictionary<string, JsonNode?> { ["key"] = 1 }, TestContext.Current.CancellationToken);
        await persistor.SaveAsync(new Dictionary<string, JsonNode?> { ["key"] = 2 }, TestContext.Current.CancellationToken);

        Assert.Equal([GetPath("layer.json")], _fileSystem.Directory.GetFiles(_fileSystem.Path.GetDirectoryName(GetPath("layer.json"))!));
    }

    [Fact]
    public async Task Persistor_Save_DoesNotKeepGivenNodes()
    {
        var node = new JsonObject { ["name"] = "before" };
        var settings = new Dictionary<string, JsonNode?> { ["key"] = node };

        await CreatePersistor().SaveAsync(settings, TestContext.Current.CancellationToken);

        // The node got no parent, so it can still be added elsewhere
        Assert.Null(node.Parent);
        Assert.Same(node, settings["key"]);
    }

    [Fact]
    public void Persistor_Load_AllowsCommentsAndTrailingCommas()
    {
        WriteFile("layer.json", """
            {
                // set by hand
                "key": 1,
            }
            """);

        var loaded = CreatePersistor().Load();

        Assert.Equal(1, loaded["key"]!.GetValue<int>());
    }

    [Fact]
    public void Persistor_Load_ReturnsDetachedValues()
    {
        WriteFile("layer.json", """{ "key": { "a": 1 } }""");

        var loaded = CreatePersistor().Load();

        Assert.Null(loaded["key"]!.Parent);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("[1, 2]")]
    [InlineData("42")]
    [InlineData("null")]
    [InlineData("""{ " ": 1 }""")]
    [InlineData("""{ "": 1 }""")]
    [InlineData("""{ "key": 1, "key": 2 }""")]
    public void Persistor_Load_RejectsMalformedFile(string content)
    {
        WriteFile("layer.json", content);

        var exception = Assert.Throws<InvalidDataException>(() => CreatePersistor().Load());

        Assert.Contains(GetPath("layer.json"), exception.Message);
    }

    [Fact]
    public void Layer_WithoutPersistor_IsNotPersistable()
    {
        var layer = new SettingsLayerStore("Layer");

        Assert.False(layer.IsPersistable);
        var exception = Assert.Throws<InvalidOperationException>(() => { _ = layer.SaveAsync(TestContext.Current.CancellationToken); });
        Assert.Contains("'Layer'", exception.Message);
    }

    [Fact]
    public void Layer_WithPersistor_IsPersistable()
    {
        Assert.True(new SettingsLayerStore("Layer", CreatePersistor()).IsPersistable);
    }

    [Fact]
    public void Layer_LoadsStoredSettingsOnCreation()
    {
        WriteFile("layer.json", """{ "number": 1, "nothing": null }""");

        var layer = new SettingsLayerStore("Layer", CreatePersistor());

        Assert.Equal(1, layer.GetOrDefaultSettingValue("number", 0));
        Assert.True(layer.TryGetSettingValueRaw("nothing", out var rawValue));
        Assert.Null(rawValue);
    }

    [Fact]
    public void Layer_LoadFailure_IsThrownOnCreation()
    {
        WriteFile("layer.json", "[]");

        Assert.Throws<InvalidDataException>(() => new SettingsLayerStore("Layer", CreatePersistor()));
    }

    [Fact]
    public async Task Layer_Save_StoresCurrentSettings()
    {
        WriteFile("layer.json", """{ "removed": 1, "changed": 1 }""");
        var layer = new SettingsLayerStore("Layer", CreatePersistor());
        layer.RemoveSettingValue("removed");
        layer.SetSettingValue("changed", 2);
        layer.SetSettingValue("added", "new");

        await layer.SaveAsync(TestContext.Current.CancellationToken);

        var reloaded = new SettingsLayerStore("Layer", CreatePersistor());
        List<string> keys = [];
        reloaded.FindReadableSettingsKeys(keys);
        Assert.Equal(["added", "changed"], keys.Order());
        Assert.Equal(2, reloaded.GetOrDefaultSettingValue("changed", 0));
        Assert.Equal("new", reloaded.GetOrDefaultSettingValue("added", ""));
    }

    [Fact]
    public async Task Layer_ConcurrentSaves_KeepFileValid()
    {
        var layer = new SettingsLayerStore("Layer", CreatePersistor());

        await Task.WhenAll(Enumerable.Range(0, 20).Select(index =>
        {
            layer.SetSettingValue($"key{index % 5}", index);
            return layer.SaveAsync(TestContext.Current.CancellationToken);
        }));

        Assert.Equal(5, CreatePersistor().Load().Count);
    }

    [Fact]
    public void Layer_MemoryOnly_LoadsStoredSettingsButIsNotPersistable()
    {
        WriteFile("layer.json", """{ "key": 1 }""");

        var layer = new SettingsLayerStore("Layer", CreatePersistor()) { IsMemoryOnly = true };

        Assert.Equal(1, layer.GetOrDefaultSettingValue("key", 0));
        Assert.False(layer.IsPersistable);
        var exception = Assert.Throws<InvalidOperationException>(() => { _ = layer.SaveAsync(TestContext.Current.CancellationToken); });
        Assert.Contains("memory-only", exception.Message);
    }

    [Fact]
    public async Task Layer_MemoryOnly_KeepsChangesInMemoryOnly()
    {
        const string storedJson = """{ "key": 1 }""";
        WriteFile("layer.json", storedJson);
        var layer = new SettingsLayerStore("Layer", CreatePersistor()) { IsMemoryOnly = true };

        layer.SetSettingValue("key", 2);

        Assert.Equal(2, layer.GetOrDefaultSettingValue("key", 0));
        Assert.False(await layer.SaveIfPersistableAsync(TestContext.Current.CancellationToken));
        Assert.Equal(storedJson, ReadFile("layer.json"));
    }

    [Fact]
    public async Task Layer_MemoryOnly_CanBeTurnedOff()
    {
        var layer = new SettingsLayerStore("Layer", CreatePersistor()) { IsMemoryOnly = true };
        layer.SetSettingValue("key", 1);

        layer.IsMemoryOnly = false;

        Assert.True(layer.IsPersistable);
        await layer.SaveAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, CreatePersistor().Load()["key"]!.GetValue<int>());
    }

    [Fact]
    public void Layer_WithoutPersistor_IsNotPersistable_WhenNotMemoryOnly()
    {
        var layer = new SettingsLayerStore("Layer") { IsMemoryOnly = false };

        Assert.False(layer.IsPersistable);
    }

    [Fact]
    public async Task Layer_WithReadOnlyFile_LoadsButIsNotPersistable()
    {
        WriteFile("layer.json", """{ "key": 1 }""");
        SetFileReadOnly("layer.json", true);

        var layer = new SettingsLayerStore("Layer", CreatePersistor());

        Assert.Equal(1, layer.GetOrDefaultSettingValue("key", 0));
        Assert.False(layer.IsPersistable);
        var exception = Assert.Throws<InvalidOperationException>(() => { _ = layer.SaveAsync(TestContext.Current.CancellationToken); });
        Assert.Contains("read-only", exception.Message);
        Assert.False(await layer.SaveIfPersistableAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Layer_BecomesPersistable_WhenFileIsMadeWritable()
    {
        WriteFile("layer.json", """{ "key": 1 }""");
        SetFileReadOnly("layer.json", true);
        var layer = new SettingsLayerStore("Layer", CreatePersistor());
        layer.SetSettingValue("key", 2);

        SetFileReadOnly("layer.json", false);

        Assert.True(layer.IsPersistable);
        await layer.SaveAsync(TestContext.Current.CancellationToken);
        Assert.Equal(2, CreatePersistor().Load()["key"]!.GetValue<int>());
    }

    [Fact]
    public void Layer_WithPersistorMadeReadOnly_IsNotPersistable()
    {
        var layer = new SettingsLayerStore("Layer", CreatePersistor(isReadOnly: true));

        Assert.False(layer.IsPersistable);
        Assert.Throws<InvalidOperationException>(() => { _ = layer.SaveAsync(TestContext.Current.CancellationToken); });
    }

    [Fact]
    public async Task SaveIfPersistable_SkipsLayerWithoutPersistor()
    {
        Assert.False(await new SettingsLayerStore("Layer").SaveIfPersistableAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SaveIfPersistable_SavesPersistableLayer()
    {
        var layer = new SettingsLayerStore("Layer", CreatePersistor());
        layer.SetSettingValue("key", 1);

        Assert.True(await layer.SaveIfPersistableAsync(TestContext.Current.CancellationToken));

        Assert.True(_fileSystem.File.Exists(GetPath("layer.json")));
    }

    [Fact]
    public void Stack_GetPersistableLayers_ReturnsThePersistableWritableLayers()
    {
        var persisted = new SettingsLayerStore("Persisted", CreatePersistor("persisted.json"));
        var memoryOnly = new SettingsLayerStore("MemoryOnly");
        var readOnly = new ReadOnlyLayer(new SettingsLayerStore("ReadOnly", CreatePersistor("read-only.json")));

        var stack = new SettingsLayerStack([readOnly, persisted, memoryOnly]);

        Assert.Equal([persisted], stack.GetPersistableLayers());
        Assert.True(stack.IsPersistable);
    }

    [Fact]
    public async Task Stack_Save_SkipsLayersMadeMemoryOnlyAfterCreation()
    {
        var memoryOnly = new SettingsLayerStore("MemoryOnly", CreatePersistor("memory-only.json"));
        var persisted = new SettingsLayerStore("Persisted", CreatePersistor("persisted.json"));
        var stack = new SettingsLayerStack([memoryOnly, persisted]);
        memoryOnly.SetSettingValue("key", 1);
        persisted.SetSettingValue("key", 2);

        memoryOnly.IsMemoryOnly = true;
        await stack.SaveAsync(TestContext.Current.CancellationToken);

        Assert.Equal([persisted], stack.GetPersistableLayers());
        Assert.False(_fileSystem.File.Exists(GetPath("memory-only.json")));
        Assert.Equal(2, CreatePersistor("persisted.json").Load()["key"]!.GetValue<int>());
    }

    [Fact]
    public void Stack_WithOnlyMemoryOnlyLayers_IsNotPersistable()
    {
        var layer = new SettingsLayerStore("MemoryOnly", CreatePersistor()) { IsMemoryOnly = true };
        var stack = new SettingsLayerStack([layer]);

        Assert.False(stack.IsPersistable);
        Assert.Throws<InvalidOperationException>(() => { _ = stack.SaveAsync(TestContext.Current.CancellationToken); });
    }

    [Fact]
    public async Task Stack_Save_SkipsLayersWithReadOnlyPersistor()
    {
        const string storedJson = """{ "key": 1 }""";
        WriteFile("read-only-file.json", storedJson);
        SetFileReadOnly("read-only-file.json", true);
        var readOnlyFile = new SettingsLayerStore("ReadOnlyFile", CreatePersistor("read-only-file.json"));
        var readOnlyPersistor = new SettingsLayerStore("ReadOnlyPersistor", CreatePersistor("read-only-persistor.json", isReadOnly: true));
        var persisted = new SettingsLayerStore("Persisted", CreatePersistor("persisted.json"));
        var stack = new SettingsLayerStack([readOnlyFile, readOnlyPersistor, persisted]);
        readOnlyFile.SetSettingValue("key", 2);
        readOnlyPersistor.SetSettingValue("key", 2);
        persisted.SetSettingValue("key", 2);

        await stack.SaveAsync(TestContext.Current.CancellationToken);

        Assert.Equal([persisted], stack.GetPersistableLayers());
        Assert.Equal(storedJson, ReadFile("read-only-file.json"));
        Assert.False(_fileSystem.File.Exists(GetPath("read-only-persistor.json")));
        Assert.Equal(2, CreatePersistor("persisted.json").Load()["key"]!.GetValue<int>());
    }

    [Fact]
    public void Stack_WithoutPersistableLayers_IsNotPersistable()
    {
        var stack = new SettingsLayerStack([new SettingsLayerStore("MemoryOnly")]);

        Assert.False(stack.IsPersistable);
        Assert.Empty(stack.GetPersistableLayers());
        Assert.Throws<InvalidOperationException>(() => { _ = stack.SaveAsync(TestContext.Current.CancellationToken); });
    }

    [Fact]
    public async Task Stack_SaveIfPersistable_SkipsStackWithoutPersistableLayers()
    {
        var stack = new SettingsLayerStack([new SettingsLayerStore("MemoryOnly")]);

        Assert.False(await stack.SaveIfPersistableAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Stack_Save_SavesEachPersistableLayer()
    {
        var first = new SettingsLayerStore("First", CreatePersistor("first.json"));
        var second = new SettingsLayerStore("Second", CreatePersistor("second.json"));
        var memoryOnly = new SettingsLayerStore("MemoryOnly");
        var stack = new SettingsLayerStack([first, second, memoryOnly], "MemoryOnly");
        first.SetSettingValue("key", 1);
        second.SetSettingValue("key", 2);
        stack.SetSettingValue("key", 3);

        await stack.SaveAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, CreatePersistor("first.json").Load()["key"]!.GetValue<int>());
        Assert.Equal(2, CreatePersistor("second.json").Load()["key"]!.GetValue<int>());
        Assert.Equal(2, _fileSystem.Directory.GetFiles(_fileSystem.Path.GetDirectoryName(GetPath("first.json"))!).Length);
    }

    [Fact]
    public async Task Stack_Save_SavesOtherLayers_WhenOneFails()
    {
        var failing = new SettingsLayerStore("Failing", new FailingSavePersistor());
        var working = new SettingsLayerStore("Working", CreatePersistor("working.json"));
        var stack = new SettingsLayerStack([failing, working]);
        working.SetSettingValue("key", 1);

        var exception = await Assert.ThrowsAsync<IOException>(() => stack.SaveAsync(TestContext.Current.CancellationToken));

        Assert.Equal("Disk full", exception.Message);

        Assert.Equal(1, CreatePersistor("working.json").Load()["key"]!.GetValue<int>());
    }

    [Theory]
    [InlineData(DefaultSettingLayerNames.EngineSystem, Environment.SpecialFolder.CommonApplicationData, new string[0])]
    [InlineData(DefaultSettingLayerNames.EngineUser, Environment.SpecialFolder.LocalApplicationData, new string[0])]
    [InlineData(DefaultSettingLayerNames.HostSystem, Environment.SpecialFolder.CommonApplicationData, new[] { "hosts", HostFolderName })]
    [InlineData(DefaultSettingLayerNames.HostUser, Environment.SpecialFolder.LocalApplicationData, new[] { "hosts", HostFolderName })]
    [InlineData(DefaultSettingLayerNames.EngineProfile, Environment.SpecialFolder.LocalApplicationData, new[] { "profiles", "default" })]
    [InlineData(DefaultSettingLayerNames.HostProfile, Environment.SpecialFolder.LocalApplicationData, new[] { "profiles", "default", "hosts", HostFolderName })]
    public void Locator_MapsStoredLayers(string layerName, Environment.SpecialFolder folder, string[] parts)
    {
        Assert.True(CreateLocator().TryGetLayerFilePath(layerName, out var filePath));

        Assert.Equal(ExpectedPath(folder, parts), filePath);
    }

    [Theory]
    [InlineData(DefaultSettingLayerNames.HostDefault)]
    [InlineData(DefaultSettingLayerNames.HostLaunch)]
    [InlineData(DefaultSettingLayerNames.HostRuntime)]
    [InlineData("Unknown")]
    [InlineData("hostuser")]
    public void Locator_DoesNotMapOtherLayers(string layerName)
    {
        Assert.False(CreateLocator().TryGetLayerFilePath(layerName, out var filePath));
        Assert.Null(filePath);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("bad/name")]
    public void Locator_WithUnusableHostName_MapsOnlyEngineLayers(string hostName)
    {
        var locator = CreateLocator(hostName);

        Assert.True(locator.TryGetLayerFilePath(DefaultSettingLayerNames.EngineSystem, out _));
        Assert.True(locator.TryGetLayerFilePath(DefaultSettingLayerNames.EngineUser, out _));
        Assert.True(locator.TryGetLayerFilePath(DefaultSettingLayerNames.EngineProfile, out _));
        Assert.False(locator.TryGetLayerFilePath(DefaultSettingLayerNames.HostSystem, out _));
        Assert.False(locator.TryGetLayerFilePath(DefaultSettingLayerNames.HostUser, out _));
        Assert.False(locator.TryGetLayerFilePath(DefaultSettingLayerNames.HostProfile, out _));
    }

    [Fact]
    public void Locator_MapsHostPackageNextToExecutable()
    {
        Assert.True(CreateLocator().TryGetLayerFilePath(DefaultSettingLayerNames.HostPackage, out var filePath));

        Assert.Equal(Path.Combine(AppContext.BaseDirectory, "settings.json"), filePath);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("bad/name")]
    [InlineData("..")]
    public void Locator_WithoutUsableEngineName_MapsOnlyHostPackage(string? engineName)
    {
        var locator = CreateLocator(engineName: engineName);

        Assert.True(locator.TryGetLayerFilePath(DefaultSettingLayerNames.HostPackage, out _));
        foreach (var layerName in StoredEngineAndHostLayers)
            Assert.False(locator.TryGetLayerFilePath(layerName, out _), layerName);
    }

    [Fact]
    public void Locator_UsesLowercaseEngineAndHostNames()
    {
        var locator = CreateLocator("Sample.Host", "Sample-Engine");

        Assert.True(locator.TryGetLayerFilePath(DefaultSettingLayerNames.HostProfile, out var filePath));

        Assert.Equal(Path.Combine(ExpectedDataPath(Environment.SpecialFolder.LocalApplicationData),
            "sample-engine", "profiles", "default", "hosts", "sample.host", "settings.json"), filePath);
    }


    [Fact]
    public void PersistorService_CreatesFilePersistorForMappedLayer()
    {
        var service = new SettingsPersistorService(_fileSystem, CreateLocator());

        Assert.True(service.TryCreatePersistor(DefaultSettingLayerNames.HostUser, out var persistor));

        Assert.Equal(ExpectedPath(Environment.SpecialFolder.LocalApplicationData, "hosts", HostFolderName), Assert.IsType<JsonFileSettingsPersistor>(persistor).FilePath);
    }

    [Fact]
    public void PersistorService_CreatesNoPersistorForUnmappedLayer()
    {
        var service = new SettingsPersistorService(_fileSystem, CreateLocator());

        Assert.False(service.TryCreatePersistor(DefaultSettingLayerNames.HostRuntime, out var persistor));
        Assert.Null(persistor);
    }

    [Fact]
    public void DefaultSetup_PersistsStoredLayers()
    {
        var stack = DefaultSettingLayerSetup.CreateStack([], new SettingsPersistorService(_fileSystem, CreateLocator()), out _, out var persistenceErrors);

        Assert.Empty(persistenceErrors);
        Assert.Equal([DefaultSettingLayerNames.EngineSystem, DefaultSettingLayerNames.EngineUser, DefaultSettingLayerNames.HostSystem,
                DefaultSettingLayerNames.HostUser, DefaultSettingLayerNames.EngineProfile, DefaultSettingLayerNames.HostProfile],
            stack.GetPersistableLayers().Select(layer => layer.LayerName));
    }

    [Fact]
    public void DefaultSetup_WithoutPersistorService_PersistsNothing()
    {
        Assert.False(DefaultSettingLayerSetup.CreateStack([], out _).IsPersistable);
        Assert.False(DefaultSettingLayerSetup.CreateStack([], null, out _, out _).IsPersistable);
    }

    [Fact]
    public async Task DefaultSetup_LoadsAndSavesStoredLayers()
    {
        var hostUserPath = ExpectedPath(Environment.SpecialFolder.LocalApplicationData, "hosts", HostFolderName);
        _fileSystem.AddFile(hostUserPath, new MockFileData("""{ "theme": "dark" }"""));
        var persistorService = new SettingsPersistorService(_fileSystem, CreateLocator());

        var stack = DefaultSettingLayerSetup.CreateStack([], persistorService, out _, out _);
        Assert.Equal("dark", stack.GetOrDefaultSettingValue("theme", ""));
        stack.SetSettingValueOnLayer(DefaultSettingLayerNames.HostUser, "theme", "light");
        stack.SetSettingValue("runtimeOnly", 1);
        await stack.SaveAsync(TestContext.Current.CancellationToken);

        var reloaded = DefaultSettingLayerSetup.CreateStack([], persistorService, out _, out _);
        Assert.Equal("light", reloaded.GetOrDefaultSettingValue("theme", ""));
        Assert.False(reloaded.TryGetSettingValueRaw("runtimeOnly", out _));
    }

    [Fact]
    public async Task DefaultSetup_MalformedFile_LeavesLayerEmptyAndUnpersisted()
    {
        var hostUserPath = ExpectedPath(Environment.SpecialFolder.LocalApplicationData, "hosts", HostFolderName);
        _fileSystem.AddFile(hostUserPath, new MockFileData("not json"));

        var stack = DefaultSettingLayerSetup.CreateStack([], new SettingsPersistorService(_fileSystem, CreateLocator()), out _, out var persistenceErrors);
        stack.SetSettingValueOnLayer(DefaultSettingLayerNames.HostUser, "key", 1);
        await stack.SaveAsync(TestContext.Current.CancellationToken);

        var error = Assert.Single(persistenceErrors);
        Assert.StartsWith($"{DefaultSettingLayerNames.HostUser}: ", error);
        Assert.DoesNotContain(stack.GetPersistableLayers(), layer => layer.LayerName == DefaultSettingLayerNames.HostUser);
        Assert.Equal("not json", _fileSystem.File.ReadAllText(hostUserPath));
    }

    [Fact]
    public void Service_LoadsStoredSettings_ThroughRegisteredFileSystem()
    {
        _fileSystem.AddFile(ExpectedPath(Environment.SpecialFolder.LocalApplicationData), new MockFileData("""{ "shared": 1 }"""));
        using var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IFileSystem>(_fileSystem)
            .AddSingleton<IHostEnvironment>(new HostingEnvironment { ApplicationName = HostName })
            .AddShebratSettingsSetup([], new ShebratHostSettings(EngineName: EngineName))
            .BuildServiceProvider();

        var settings = services.GetRequiredService<IShebratSettingsService>();

        Assert.Equal(1, settings.GetOrDefaultSettingValue("shared", 0));
        Assert.True(settings.GetSettingsLayerStack().IsPersistable);
    }

    [Fact]
    public async Task Service_Save_StoresPersistableLayers()
    {
        using (var services = BuildServices())
        {
            var settings = services.GetRequiredService<IShebratSettingsService>();
            settings.GetSettingsLayerStack().SetSettingValueOnLayer(DefaultSettingLayerNames.HostUser, "key", 1);
            settings.SetSettingValue("runtimeOnly", 1);

            Assert.True(settings.IsPersistable);
            Assert.Equal([DefaultSettingLayerNames.EngineSystem, DefaultSettingLayerNames.EngineUser, DefaultSettingLayerNames.HostSystem,
                DefaultSettingLayerNames.HostUser, DefaultSettingLayerNames.EngineProfile, DefaultSettingLayerNames.HostProfile],
                settings.GetPersistableLayers().Select(layer => layer.LayerName));
            await settings.SaveAsync(TestContext.Current.CancellationToken);
        }

        Assert.True(_fileSystem.File.Exists(ExpectedPath(Environment.SpecialFolder.LocalApplicationData, "hosts", HostFolderName)));
        using var reloadedServices = BuildServices();
        var reloaded = reloadedServices.GetRequiredService<IShebratSettingsService>();
        Assert.Equal(1, reloaded.GetOrDefaultSettingValue("key", 0));
        Assert.False(reloaded.TryGetSettingValueRaw("runtimeOnly", out _));
    }

    [Fact]
    public async Task DefaultSetup_LoadsHostPackageReadOnly()
    {
        var packagePath = Path.Combine(AppContext.BaseDirectory, "settings.json");
        const string packagedJson = """{ "packaged": 1 }""";
        _fileSystem.AddFile(packagePath, new MockFileData(packagedJson));

        var stack = DefaultSettingLayerSetup.CreateStack([], new SettingsPersistorService(_fileSystem, CreateLocator()), out _, out var persistenceErrors);
        stack.SetSettingValueOnLayer(DefaultSettingLayerNames.HostUser, "user", 1);
        await stack.SaveAsync(TestContext.Current.CancellationToken);

        Assert.Empty(persistenceErrors);
        Assert.Equal(1, stack.GetOrDefaultSettingValue("packaged", 0));
        Assert.True(stack.TryGetWritableLayer(DefaultSettingLayerNames.HostPackage, out var hostPackage));
        Assert.True(hostPackage.IsReadOnly);
        Assert.False(((IPersistableSettingsLayer)hostPackage).IsPersistable);
        Assert.Throws<InvalidOperationException>(() => hostPackage.SetSettingValue("packaged", 2));
        Assert.Equal(packagedJson, _fileSystem.File.ReadAllText(packagePath));
    }

    [Fact]
    public void Service_WithoutEngineName_LoadsHostPackageButPersistsNothing()
    {
        _fileSystem.AddFile(Path.Combine(AppContext.BaseDirectory, "settings.json"), new MockFileData("""{ "packaged": 1 }"""));
        using var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IFileSystem>(_fileSystem)
            .AddSingleton<IHostEnvironment>(new HostingEnvironment { ApplicationName = HostName })
            .AddShebratSettingsSetup([])
            .BuildServiceProvider();

        var settings = services.GetRequiredService<IShebratSettingsService>();

        Assert.Equal(1, settings.GetOrDefaultSettingValue("packaged", 0));
        Assert.False(settings.IsPersistable);
    }

    [Fact]
    public async Task Service_WithoutPersistableLayers_IsNotPersistable()
    {
        using var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<ISettingsPersistorService, NoSettingsPersistorService>()
            .AddShebratSettingsSetup([])
            .BuildServiceProvider();
        var settings = services.GetRequiredService<IShebratSettingsService>();

        Assert.False(settings.IsPersistable);
        Assert.Empty(settings.GetPersistableLayers());
        Assert.Throws<InvalidOperationException>(() => { _ = settings.SaveAsync(TestContext.Current.CancellationToken); });
        Assert.False(await settings.SaveIfPersistableAsync(TestContext.Current.CancellationToken));
    }
}