using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Nodes;
using Shebrat.Core.Settings;

namespace Shebrat.Core.Tests.Settings;

public class SettingsLayerStackWriteTests
{
    private sealed class ReadOnlyLayer(SettingsLayerStore inner) : IReadableSettingsLayer
    {
        public string LayerName => inner.LayerName;
        public bool TryGetSettingValue<T>(string key, [MaybeNullWhen(false)] out T value) => inner.TryGetSettingValue(key, out value);
        public bool TryGetSettingValueRaw(string key, out JsonNode? rawValue) => inner.TryGetSettingValueRaw(key, out rawValue);
        public void FindReadableSettingsKeys(ICollection<string> keys) => inner.FindReadableSettingsKeys(keys);
    }

    private readonly SettingsLayerStore _defaults = new("Default");
    private readonly SettingsLayerStore _user = new("User");
    private readonly SettingsLayerStore _overrides = new("Overrides");
    private readonly SettingsLayerStack _stack;

    public SettingsLayerStackWriteTests()
    {
        // Default is read-only for writers through the stack, but can still be filled directly
        _stack = new SettingsLayerStack([new ReadOnlyLayer(_defaults), _user, _overrides]);
    }

    [Fact]
    public void WritableLayers_ContainOnlyWritableLayers_InOrder()
    {
        Assert.Equal(["User", "Overrides"], _stack.WritableLayers.Select(layer => layer.LayerName));
        Assert.Equal(["Default", "User", "Overrides"], _stack.ReadableLayers.Select(layer => layer.LayerName));
    }

    [Fact]
    public void WritableLayers_CannotBeChangedByCaller()
    {
        Assert.Throws<NotSupportedException>(() => ((IList<IWritableSettingsLayer>)_stack.WritableLayers).Add(new SettingsLayerStore("Other")));
    }

    [Fact]
    public void SetSettingValueOnLayer_WritesIntoNamedLayerOnly()
    {
        _stack.SetSettingValueOnLayer("User", "key", 5);

        Assert.True(_user.TryGetSettingValue<int>("key", out var value));
        Assert.Equal(5, value);
        Assert.False(_overrides.TryGetSettingValueRaw("key", out _));
        Assert.False(_defaults.TryGetSettingValueRaw("key", out _));
        Assert.Equal(5, _stack.GetOrDefaultSettingValue("key", 0));
    }

    [Fact]
    public void SetSettingValueOnLayer_OverwritesExistingValue()
    {
        _stack.SetSettingValueOnLayer("User", "key", 1);
        _stack.SetSettingValueOnLayer("User", "key", "text");

        Assert.Equal("text", _stack.GetOrDefaultSettingValue("key", ""));
    }

    [Fact]
    public void SetSettingValueOnLayer_BelowHigherDefinition_IsHiddenFromReaders()
    {
        _stack.SetSettingValueOnLayer("Overrides", "key", 9);
        _stack.SetSettingValueOnLayer("User", "key", 1);

        Assert.Equal(1, _user.GetOrDefaultSettingValue("key", 0));
        Assert.Equal(9, _stack.GetOrDefaultSettingValue("key", 0));
    }

    [Fact]
    public void SetSettingValueOnLayer_Null_HidesLowerLayers()
    {
        _defaults.SetSettingValue("key", 1);

        _stack.SetSettingValueOnLayer<int?>("User", "key", null);

        Assert.False(_stack.TryGetSettingValue<int>("key", out _));
        Assert.True(_stack.TryGetSettingValueRaw("key", out var rawValue));
        Assert.Null(rawValue);
    }

    [Fact]
    public void SetSettingValueRawOnLayer_Null_HidesLowerLayers()
    {
        _defaults.SetSettingValue("key", 1);

        _stack.SetSettingValueRawOnLayer("User", "key", null);

        Assert.False(_stack.TryGetSettingValue<int>("key", out _));
        Assert.Equal(["Default", "User"], _stack.Resolve("key").Layers.Select(entry => entry.Layer.LayerName));
    }

    [Fact]
    public void SetSettingValueRawOnLayer_StoresCopy()
    {
        var node = new JsonObject { ["name"] = "before" };

        _stack.SetSettingValueRawOnLayer("User", "key", node);
        node["name"] = "after";

        Assert.True(_stack.TryGetSettingValueRaw("key", out var rawValue));
        Assert.Equal("before", rawValue!["name"]!.GetValue<string>());
    }

    [Fact]
    public void RemoveSettingValueOnLayer_RevealsLowerLayer()
    {
        _defaults.SetSettingValue("key", 1);
        _stack.SetSettingValueOnLayer("User", "key", 2);

        Assert.True(_stack.RemoveSettingValueOnLayer("User", "key"));

        Assert.Equal(1, _stack.GetOrDefaultSettingValue("key", 0));
    }

    [Fact]
    public void RemoveSettingValueOnLayer_OfMissingKey_ReturnsFalse()
    {
        _stack.SetSettingValueOnLayer("Overrides", "key", 1);

        Assert.False(_stack.RemoveSettingValueOnLayer("User", "key"));
        Assert.Equal(1, _stack.GetOrDefaultSettingValue("key", 0));
    }

    [Fact]
    public void RemoveSettingValueOnLayer_OfNullValue_ReturnsTrue()
    {
        _stack.SetSettingValueRawOnLayer("User", "key", null);

        Assert.True(_stack.RemoveSettingValueOnLayer("User", "key"));
        Assert.False(_stack.TryGetSettingValueRaw("key", out _));
    }

    [Fact]
    public void UnknownLayer_Throws_NamingTheLayer()
    {
        var set = Assert.Throws<ArgumentException>(() => _stack.SetSettingValueOnLayer("Usr", "key", 1));
        var setRaw = Assert.Throws<ArgumentException>(() => _stack.SetSettingValueRawOnLayer("Usr", "key", 1));
        var remove = Assert.Throws<ArgumentException>(() => _stack.RemoveSettingValueOnLayer("Usr", "key"));

        Assert.All([set, setRaw, remove], exception =>
        {
            Assert.Contains("'Usr'", exception.Message);
            Assert.Equal("layerName", exception.ParamName);
        });
        Assert.False(_stack.TryGetSettingValueRaw("key", out _));
    }

    [Fact]
    public void LayerNames_AreCaseSensitive()
    {
        Assert.Throws<ArgumentException>(() => _stack.SetSettingValueOnLayer("user", "key", 1));
        Assert.False(_stack.TryGetWritableLayer("user", out _));
    }

    [Fact]
    public void ReadOnlyLayer_Throws_NamingTheLayer()
    {
        var set = Assert.Throws<ArgumentException>(() => _stack.SetSettingValueOnLayer("Default", "key", 1));
        var setRaw = Assert.Throws<ArgumentException>(() => _stack.SetSettingValueRawOnLayer("Default", "key", 1));
        var remove = Assert.Throws<ArgumentException>(() => _stack.RemoveSettingValueOnLayer("Default", "key"));

        Assert.All([set, setRaw, remove], exception =>
        {
            Assert.Contains("'Default'", exception.Message);
            Assert.Equal("layerName", exception.ParamName);
        });
        Assert.False(_defaults.TryGetSettingValueRaw("key", out _));
    }

    [Fact]
    public void ReadOnlyLayer_ThrowsEvenForInvalidKey()
    {
        // The layer is checked before the key
        var exception = Assert.Throws<ArgumentException>(() => _stack.SetSettingValueOnLayer("Default", "", 1));
        Assert.Equal("layerName", exception.ParamName);
    }

    [Fact]
    public void TryGetWritableLayer_FindsWritableLayer()
    {
        Assert.True(_stack.TryGetWritableLayer("User", out var layer));
        Assert.Same(_user, layer);
    }

    [Fact]
    public void TryGetWritableLayer_ReturnsFalse_ForReadOnlyAndUnknownLayers()
    {
        Assert.False(_stack.TryGetWritableLayer("Default", out var readOnly));
        Assert.Null(readOnly);
        Assert.False(_stack.TryGetWritableLayer("Missing", out var missing));
        Assert.Null(missing);
    }

    [Fact]
    public void TryGetWritableLayer_RejectsNullName()
    {
        Assert.Throws<ArgumentNullException>(() => _stack.TryGetWritableLayer(null!, out _));
        Assert.Throws<ArgumentNullException>(() => _stack.SetSettingValueOnLayer(null!, "key", 1));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t")]
    public void InvalidKeys_AreRejected(string? key)
    {
        Assert.ThrowsAny<ArgumentException>(() => _stack.SetSettingValueOnLayer("User", key!, 1));
        Assert.ThrowsAny<ArgumentException>(() => _stack.SetSettingValueRawOnLayer("User", key!, 1));
        Assert.ThrowsAny<ArgumentException>(() => _stack.RemoveSettingValueOnLayer("User", key!));
    }

    [Fact]
    public void NonJsonValue_IsRejected_AndKeepsOldValue()
    {
        _stack.SetSettingValueOnLayer("User", "key", 1.5);

        Assert.Throws<ArgumentException>(() => _stack.SetSettingValueOnLayer("User", "key", double.NaN));

        Assert.Equal(1.5, _stack.GetOrDefaultSettingValue("key", 0.0));
    }

    [Fact]
    public void EmptyStack_HasNoWritableLayers()
    {
        var stack = new SettingsLayerStack([]);

        Assert.Empty(stack.WritableLayers);
        Assert.Throws<ArgumentException>(() => stack.SetSettingValueOnLayer("User", "key", 1));
    }

    [Fact]
    public void ConcurrentWritesThroughStack_DoNotThrow()
    {
        string[] writable = ["User", "Overrides"];
        Parallel.For(0, 2000, index =>
        {
            var layerName = writable[index % writable.Length];
            if (index % 3 == 0)
                _stack.RemoveSettingValueOnLayer(layerName, "key");
            else
                _stack.SetSettingValueOnLayer(layerName, "key", index);
            _stack.TryGetSettingValue<int>("key", out _);
        });
    }
}