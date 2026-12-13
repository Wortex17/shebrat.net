using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Shebrat.Core.Settings;
using Shebrat.Core.Settings.Defaults;
using Shebrat.Core.Settings.Persistence;

namespace Shebrat.Core.Tests.Settings;

public class SettingsLayerStackDefaultWriteTests
{
    private sealed class ReadOnlyLayer(SettingsLayerStore inner) : IReadableSettingsLayer
    {
        public string LayerName => inner.LayerName;
        public bool TryGetSettingValue<T>(string key, [MaybeNullWhen(false)] out T value) => inner.TryGetSettingValue(key, out value);
        public bool TryGetSettingValueRaw(string key, out JsonNode? rawValue) => inner.TryGetSettingValueRaw(key, out rawValue);
        public void FindReadableSettingsKeys(ICollection<string> keys) => inner.FindReadableSettingsKeys(keys);
    }

    // Keeps the service from loading or storing the settings of the user running the tests
    private sealed class NoSettingsPersistorService : ISettingsPersistorService
    {
        public bool TryCreatePersistor(string layerName, [NotNullWhen(true)] out ISettingsPersistor? persistor)
        {
            persistor = null;
            return false;
        }
    }

    private readonly SettingsLayerStore _defaults = new("Default");
    private readonly SettingsLayerStore _user = new("User");
    private readonly SettingsLayerStore _runtime = new("Runtime");
    private readonly SettingsLayerStore _overrides = new("Overrides");

    /// <summary>
    /// Writes to <c>Runtime</c> by default, below <c>Overrides</c>; <c>Default</c> is read-only
    /// </summary>
    private SettingsLayerStack CreateStack(string? defaultWritableLayerName = "Runtime")
    {
        return new SettingsLayerStack([new ReadOnlyLayer(_defaults), _user, _runtime, _overrides], defaultWritableLayerName);
    }

    [Fact]
    public void Stack_IsWritableSettings()
    {
        Assert.IsAssignableFrom<IWritableSettings>(CreateStack());
    }

    [Fact]
    public void DefaultWritableLayer_IsTheNamedLayer()
    {
        Assert.Same(_runtime, CreateStack().DefaultWritableLayer);
        Assert.Same(_overrides, CreateStack("Overrides").DefaultWritableLayer);
    }

    [Fact]
    public void WithoutDefault_DefaultWritableLayerIsNull()
    {
        Assert.Null(CreateStack(null).DefaultWritableLayer);
        Assert.Null(new SettingsLayerStack([_user]).DefaultWritableLayer);
    }

    [Fact]
    public void Constructor_RejectsUnknownDefaultLayer()
    {
        var exception = Assert.Throws<ArgumentException>(() => CreateStack("Missing"));

        Assert.Equal("defaultWritableLayerName", exception.ParamName);
        Assert.Contains("'Missing'", exception.Message);
    }

    [Fact]
    public void Constructor_RejectsReadOnlyDefaultLayer()
    {
        var exception = Assert.Throws<ArgumentException>(() => CreateStack("Default"));

        Assert.Equal("defaultWritableLayerName", exception.ParamName);
        Assert.Contains("'Default'", exception.Message);
    }

    [Fact]
    public void Constructor_DefaultLayerName_IsCaseSensitive()
    {
        Assert.Throws<ArgumentException>(() => CreateStack("runtime"));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Constructor_RejectsBlankDefaultLayerName(string layerName)
    {
        Assert.Throws<ArgumentException>(() => CreateStack(layerName));
    }

    [Fact]
    public void Constructor_RejectsDefaultLayer_OnEmptyStack()
    {
        Assert.Throws<ArgumentException>(() => new SettingsLayerStack([], "Runtime"));
    }

    [Fact]
    public void Constructor_StillRejectsDuplicateNames_WithDefault()
    {
        var exception = Assert.Throws<ArgumentException>(() => new SettingsLayerStack([_runtime, new SettingsLayerStore("Runtime")], "Runtime"));

        Assert.Equal("layers", exception.ParamName);
    }

    [Fact]
    public void SetSettingValue_WritesIntoDefaultLayerOnly()
    {
        var stack = CreateStack();

        stack.SetSettingValue("key", 5);

        Assert.Equal(5, _runtime.GetOrDefaultSettingValue("key", 0));
        Assert.False(_user.TryGetSettingValueRaw("key", out _));
        Assert.False(_overrides.TryGetSettingValueRaw("key", out _));
        Assert.False(_defaults.TryGetSettingValueRaw("key", out _));
        Assert.Equal(5, stack.GetOrDefaultSettingValue("key", 0));
    }

    [Fact]
    public void SetSettingValue_OverwritesValue()
    {
        var stack = CreateStack();

        stack.SetSettingValue("key", 1);
        stack.SetSettingValue("key", "text");

        Assert.Equal("text", stack.GetOrDefaultSettingValue("key", ""));
    }

    [Fact]
    public void SetSettingValue_OverridesLowerLayers()
    {
        _defaults.SetSettingValue("key", 1);
        _user.SetSettingValue("key", 2);
        var stack = CreateStack();

        stack.SetSettingValue("key", 3);

        Assert.Equal(3, stack.GetOrDefaultSettingValue("key", 0));
    }

    [Fact]
    public void SetSettingValue_IsHiddenByHigherLayer()
    {
        _overrides.SetSettingValue("key", 9);
        var stack = CreateStack();

        stack.SetSettingValue("key", 1);

        Assert.Equal(1, _runtime.GetOrDefaultSettingValue("key", 0));
        Assert.Equal(9, stack.GetOrDefaultSettingValue("key", 0));
    }

    [Fact]
    public void SetSettingValue_Null_HidesLowerLayers()
    {
        _user.SetSettingValue("key", 1);
        var stack = CreateStack();

        stack.SetSettingValue<int?>("key", null);

        Assert.False(stack.TryGetSettingValue<int>("key", out _));
        Assert.True(stack.TryGetSettingValueRaw("key", out var rawValue));
        Assert.Null(rawValue);
    }

    [Fact]
    public void SetSettingValueRaw_WritesCopyIntoDefaultLayer()
    {
        var stack = CreateStack();
        var node = new JsonObject { ["name"] = "before" };

        stack.SetSettingValueRaw("key", node);
        node["name"] = "after";

        Assert.True(_runtime.TryGetSettingValueRaw("key", out var rawValue));
        Assert.Equal("before", rawValue!["name"]!.GetValue<string>());
    }

    [Fact]
    public void SetSettingValueRaw_Null_HidesLowerLayers()
    {
        _user.SetSettingValue("key", 1);
        var stack = CreateStack();

        stack.SetSettingValueRaw("key", null);

        Assert.False(stack.TryGetSettingValue<int>("key", out _));
        Assert.Equal(["User", "Runtime"], stack.Resolve("key").Layers.Select(entry => entry.Layer.LayerName));
    }

    [Fact]
    public void RemoveSettingValue_RemovesFromDefaultLayerOnly()
    {
        _user.SetSettingValue("key", 1);
        _runtime.SetSettingValue("key", 2);
        var stack = CreateStack();

        Assert.True(stack.RemoveSettingValue("key"));

        Assert.False(_runtime.TryGetSettingValueRaw("key", out _));
        Assert.Equal(1, stack.GetOrDefaultSettingValue("key", 0));
    }

    [Fact]
    public void RemoveSettingValue_OfKeyOnlyInOtherLayers_ReturnsFalse()
    {
        _user.SetSettingValue("key", 1);
        _overrides.SetSettingValue("key", 2);
        var stack = CreateStack();

        Assert.False(stack.RemoveSettingValue("key"));

        Assert.True(_user.TryGetSettingValueRaw("key", out _));
        Assert.True(_overrides.TryGetSettingValueRaw("key", out _));
    }

    [Fact]
    public void WithoutDefault_WritesThrow_AndChangeNothing()
    {
        var stack = CreateStack(null);

        Assert.Throws<InvalidOperationException>(() => stack.SetSettingValue("key", 1));
        Assert.Throws<InvalidOperationException>(() => stack.SetSettingValueRaw("key", 1));
        Assert.Throws<InvalidOperationException>(() => stack.RemoveSettingValue("key"));

        Assert.False(stack.TryGetSettingValueRaw("key", out _));
    }

    [Fact]
    public void WithoutDefault_NamedLayerWritesStillWork()
    {
        var stack = CreateStack(null);

        stack.SetSettingValueOnLayer("User", "key", 1);

        Assert.Equal(1, stack.GetOrDefaultSettingValue("key", 0));
    }

    [Fact]
    public void NamedLayerWrites_IgnoreDefault()
    {
        var stack = CreateStack();

        stack.SetSettingValueOnLayer("User", "key", 1);

        Assert.True(_user.TryGetSettingValueRaw("key", out _));
        Assert.False(_runtime.TryGetSettingValueRaw("key", out _));
    }

    [Fact]
    public void WithoutDefault_InvalidKey_ReportsMissingDefaultFirst()
    {
        Assert.Throws<InvalidOperationException>(() => CreateStack(null).SetSettingValue("", 1));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t")]
    public void InvalidKeys_AreRejected(string? key)
    {
        var stack = CreateStack();

        Assert.ThrowsAny<ArgumentException>(() => stack.SetSettingValue(key!, 1));
        Assert.ThrowsAny<ArgumentException>(() => stack.SetSettingValueRaw(key!, 1));
        Assert.ThrowsAny<ArgumentException>(() => stack.RemoveSettingValue(key!));
    }

    [Fact]
    public void NonJsonValue_IsRejected_AndKeepsOldValue()
    {
        var stack = CreateStack();
        stack.SetSettingValue("key", 1.5);

        Assert.Throws<ArgumentException>(() => stack.SetSettingValue("key", double.NaN));

        Assert.Equal(1.5, stack.GetOrDefaultSettingValue("key", 0.0));
    }

    [Fact]
    public void ConcurrentWrites_DoNotThrow()
    {
        var stack = CreateStack();
        Parallel.For(0, 2000, index =>
        {
            var key = $"key{index % 10}";
            if (index % 3 == 0)
                stack.RemoveSettingValue(key);
            else
                stack.SetSettingValue(key, index);
            stack.TryGetSettingValue<int>(key, out _);
        });
    }

    [Fact]
    public void DefaultSetup_WritesToHostRuntime()
    {
        var stack = DefaultSettingLayerSetup.CreateStack(["--setting:key=1"], out _);

        stack.SetSettingValue("key", 2);
        stack.SetSettingValue("other", 3);

        Assert.Same(stack.ReadableLayers.Single(layer => layer.LayerName == DefaultSettingLayerNames.HostRuntime), stack.DefaultWritableLayer);
        Assert.Equal(2, stack.GetOrDefaultSettingValue("key", 0));
        Assert.Equal([DefaultSettingLayerNames.HostLaunch, DefaultSettingLayerNames.HostRuntime],
            stack.Resolve("key").Layers.Select(entry => entry.Layer.LayerName));
        Assert.Equal([DefaultSettingLayerNames.HostRuntime], stack.Resolve("other").Layers.Select(entry => entry.Layer.LayerName));

        Assert.True(stack.RemoveSettingValue("key"));

        Assert.Equal(1, stack.GetOrDefaultSettingValue("key", 0));
    }

    [Fact]
    public void Service_DelegatesWritesToStack()
    {
        using var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<ISettingsPersistorService, NoSettingsPersistorService>()
            .AddShebratSettingsSetup(["--setting:key=1"])
            .BuildServiceProvider();
        var settings = services.GetRequiredService<IShebratSettingsService>();
        var stack = settings.GetSettingsLayerStack();
        Assert.IsAssignableFrom<IWritableSettings>(settings);

        settings.SetSettingValue("key", 2);
        settings.SetSettingValueRaw("raw", new JsonArray(1, 2));

        Assert.True(stack.DefaultWritableLayer!.TryGetSettingValueRaw("key", out var key));
        Assert.Equal(2, key!.GetValue<int>());
        Assert.True(stack.DefaultWritableLayer.TryGetSettingValueRaw("raw", out var raw));
        Assert.True(JsonNode.DeepEquals(new JsonArray(1, 2), raw));
        Assert.Equal(2, settings.GetOrDefaultSettingValue("key", 0));

        Assert.True(settings.RemoveSettingValue("key"));
        Assert.False(settings.RemoveSettingValue("key"));

        Assert.Equal(1, settings.GetOrDefaultSettingValue("key", 0));
    }
}