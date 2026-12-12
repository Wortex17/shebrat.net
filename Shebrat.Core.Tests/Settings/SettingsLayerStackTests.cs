using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Nodes;
using Shebrat.Core.Settings;

namespace Shebrat.Core.Tests.Settings;

public class SettingsLayerStackTests
{
    /// <summary>
    /// A layer that only offers reading, like a defaults or command line layer would
    /// </summary>
    private sealed class ReadOnlyLayer(SettingsLayerStore inner) : IReadableSettingsLayer
    {
        public string LayerName => inner.LayerName;
        public bool TryGetSettingValue<T>(string key, [MaybeNullWhen(false)] out T value) => inner.TryGetSettingValue(key, out value);
        public bool TryGetSettingValueRaw(string key, out JsonNode? rawValue) => inner.TryGetSettingValueRaw(key, out rawValue);
        public void FindReadableSettingsKeys(ICollection<string> keys) => inner.FindReadableSettingsKeys(keys);
    }

    private static readonly string[] LayerNames =
        ["Default", "Global", "HostMachine", "HostUser", "ClientMachine", "ClientUser", "HostOverrides"];

    private readonly Dictionary<string, SettingsLayerStore> _layers = LayerNames.ToDictionary(name => name, name => new SettingsLayerStore(name));
    private readonly SettingsLayerStack _stack;

    public SettingsLayerStackTests()
    {
        _stack = new SettingsLayerStack(LayerNames.Select(name => _layers[name]));
    }

    [Fact]
    public void Layers_KeepOrder()
    {
        Assert.Equal(LayerNames, _stack.ReadableLayers.Select(layer => layer.LayerName));
    }

    [Fact]
    public void EmptyStack_HasNoValues()
    {
        var stack = new SettingsLayerStack([]);

        Assert.Empty(stack.ReadableLayers);
        Assert.False(stack.TryGetSettingValue<int>("key", out _));
        Assert.False(stack.TryGetSettingValueRaw("key", out _));
    }

    [Fact]
    public void TryGet_WithoutValue_ReturnsFalse()
    {
        Assert.False(_stack.TryGetSettingValue<int>("missing", out _));
        Assert.False(_stack.TryGetSettingValueRaw("missing", out _));
        Assert.Equal(7, _stack.GetOrDefaultSettingValue("missing", 7));
    }

    [Fact]
    public void HighestLayer_Wins()
    {
        for (var index = 0; index < LayerNames.Length; index++)
        {
            _layers[LayerNames[index]].SetSettingValue("key", LayerNames[index]);
            Assert.Equal(LayerNames[index], _stack.GetOrDefaultSettingValue("key", ""));
        }
    }

    [Fact]
    public void LowerLayers_DoNotOverrideHigherOnes()
    {
        _layers["ClientUser"].SetSettingValue("key", "ClientUser");
        _layers["Default"].SetSettingValue("key", "Default");
        _layers["HostUser"].SetSettingValue("key", "HostUser");

        Assert.Equal("ClientUser", _stack.GetOrDefaultSettingValue("key", ""));
    }

    [Fact]
    public void MissingKey_FallsThroughToLowerLayer()
    {
        _layers["Default"].SetSettingValue("theme", "light");
        _layers["HostOverrides"].SetSettingValue("other", 1);

        Assert.Equal("light", _stack.GetOrDefaultSettingValue("theme", ""));
    }

    [Fact]
    public void Remove_RevealsLowerLayer()
    {
        _layers["Default"].SetSettingValue("theme", "light");
        _layers["HostUser"].SetSettingValue("theme", "dark");

        _layers["HostUser"].RemoveSettingValue("theme");

        Assert.Equal("light", _stack.GetOrDefaultSettingValue("theme", ""));
    }

    [Fact]
    public void Null_HidesLowerLayers()
    {
        _layers["Default"].SetSettingValue("theme", "light");
        _layers["HostUser"].SetSettingValueRaw("theme", null);

        Assert.False(_stack.TryGetSettingValue<string>("theme", out _));
        Assert.True(_stack.TryGetSettingValueRaw("theme", out var rawValue));
        Assert.Null(rawValue);
        Assert.Equal("fallback", _stack.GetOrDefaultSettingValue("theme", "fallback"));
    }

    [Fact]
    public void Null_CanBeOverriddenByHigherLayer()
    {
        _layers["HostUser"].SetSettingValueRaw("theme", null);
        _layers["ClientUser"].SetSettingValue("theme", "dark");

        Assert.Equal("dark", _stack.GetOrDefaultSettingValue("theme", ""));
    }

    [Fact]
    public void IncompatibleValue_InHigherLayer_ThrowsInsteadOfFallingBack()
    {
        _layers["Default"].SetSettingValue("size", 12);
        _layers["ClientUser"].SetSettingValue("size", "large");

        var exception = Assert.Throws<InvalidOperationException>(() => _stack.TryGetSettingValue<int>("size", out _));
        Assert.Contains("'size'", exception.Message);
    }

    [Fact]
    public void WholeValues_AreReplacedNotMerged()
    {
        _layers["Default"].SetSettingValueRaw("window", JsonNode.Parse("""{"width":800,"height":600}"""));
        _layers["HostUser"].SetSettingValueRaw("window", JsonNode.Parse("""{"width":1024}"""));

        Assert.True(_stack.TryGetSettingValueRaw("window", out var rawValue));
        Assert.Equal("""{"width":1024}""", rawValue!.ToJsonString());
    }

    [Fact]
    public void Arrays_AreReplacedNotMerged()
    {
        _layers["Default"].SetSettingValue("tabs", new[] { "Home", "Settings" });
        _layers["HostUser"].SetSettingValue("tabs", new[] { "Home" });

        Assert.Equal(["Home"], _stack.GetOrDefaultSettingValue<string[]>("tabs", []));
    }

    [Fact]
    public void Stack_SeesLaterChangesOfLayers()
    {
        Assert.False(_stack.TryGetSettingValueRaw("key", out _));

        _layers["Global"].SetSettingValue("key", 1);

        Assert.Equal(1, _stack.GetOrDefaultSettingValue("key", 0));
    }

    [Fact]
    public void TryGetRaw_ReturnsCopy()
    {
        _layers["Default"].SetSettingValueRaw("list", new JsonArray(1));
        Assert.True(_stack.TryGetSettingValueRaw("list", out var rawValue));
        rawValue!.AsArray().Add(2);

        Assert.True(_stack.TryGetSettingValueRaw("list", out var again));
        Assert.Equal("[1]", again!.ToJsonString());
    }

    [Fact]
    public void Constructor_CopiesLayerList()
    {
        var layers = new List<IReadableSettingsLayer> { new SettingsLayerStore("A") };
        var stack = new SettingsLayerStack(layers);

        layers.Add(new SettingsLayerStore("B"));

        Assert.Single(stack.ReadableLayers);
    }

    [Fact]
    public void Constructor_RejectsDuplicateLayerNames()
    {
        var exception = Assert.Throws<ArgumentException>(() =>
            new SettingsLayerStack([new SettingsLayerStore("User"), new SettingsLayerStore("Default"), new SettingsLayerStore("User")]));
        Assert.Contains("User", exception.Message);
    }

    [Fact]
    public void LayerNames_AreCaseSensitive()
    {
        var stack = new SettingsLayerStack([new SettingsLayerStore("User"), new SettingsLayerStore("user")]);

        Assert.Equal(2, stack.ReadableLayers.Count);
    }

    [Fact]
    public void ReadOnlyLayers_TakePart()
    {
        var defaults = new SettingsLayerStore("Default");
        defaults.SetSettingValue("theme", "light");
        var user = new SettingsLayerStore("User");
        var stack = new SettingsLayerStack([new ReadOnlyLayer(defaults), user]);

        Assert.Equal("light", stack.GetOrDefaultSettingValue("theme", ""));
        user.SetSettingValue("theme", "dark");
        Assert.Equal("dark", stack.GetOrDefaultSettingValue("theme", ""));
    }

    [Fact]
    public void ReadOnlyLayer_AboveWritableLayer_Wins()
    {
        var overrides = new SettingsLayerStore("HostOverrides");
        overrides.SetSettingValue("theme", "contrast");
        var user = new SettingsLayerStore("User");
        user.SetSettingValue("theme", "dark");
        var stack = new SettingsLayerStack([user, new ReadOnlyLayer(overrides)]);

        Assert.Equal("contrast", stack.GetOrDefaultSettingValue("theme", ""));
    }

    [Fact]
    public void Stack_DoesNotOfferWriting()
    {
        Assert.False(typeof(IWritableSettings).IsAssignableFrom(typeof(SettingsLayerStack)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void InvalidKeys_AreRejected_EvenWithoutLayers(string? key)
    {
        var stack = new SettingsLayerStack([]);

        Assert.ThrowsAny<ArgumentException>(() => stack.TryGetSettingValue<int>(key!, out _));
        Assert.ThrowsAny<ArgumentException>(() => stack.TryGetSettingValueRaw(key!, out _));
    }

    [Fact]
    public void ConcurrentReadsAndWrites_DoNotThrow()
    {
        Parallel.For(0, 10_000, index =>
        {
            var layer = _layers[LayerNames[index % LayerNames.Length]];
            if (index % 5 == 0)
                layer.RemoveSettingValue("key");
            else
                layer.SetSettingValue("key", index);
            _stack.TryGetSettingValue<int>("key", out _);
        });
    }
}
