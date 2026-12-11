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
        public bool TryGet<T>(string key, [MaybeNullWhen(false)] out T value) => inner.TryGet(key, out value);
        public bool TryGetRaw(string key, out JsonNode? rawValue) => inner.TryGetRaw(key, out rawValue);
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
        Assert.Equal(LayerNames, _stack.Layers.Select(layer => layer.LayerName));
    }

    [Fact]
    public void EmptyStack_HasNoValues()
    {
        var stack = new SettingsLayerStack([]);

        Assert.Empty(stack.Layers);
        Assert.False(stack.TryGet<int>("key", out _));
        Assert.False(stack.TryGetRaw("key", out _));
    }

    [Fact]
    public void TryGet_WithoutValue_ReturnsFalse()
    {
        Assert.False(_stack.TryGet<int>("missing", out _));
        Assert.False(_stack.TryGetRaw("missing", out _));
        Assert.Equal(7, _stack.GetOrDefault("missing", 7));
    }

    [Fact]
    public void HighestLayer_Wins()
    {
        for (var index = 0; index < LayerNames.Length; index++)
        {
            _layers[LayerNames[index]].Set("key", LayerNames[index]);
            Assert.Equal(LayerNames[index], _stack.GetOrDefault("key", ""));
        }
    }

    [Fact]
    public void LowerLayers_DoNotOverrideHigherOnes()
    {
        _layers["ClientUser"].Set("key", "ClientUser");
        _layers["Default"].Set("key", "Default");
        _layers["HostUser"].Set("key", "HostUser");

        Assert.Equal("ClientUser", _stack.GetOrDefault("key", ""));
    }

    [Fact]
    public void MissingKey_FallsThroughToLowerLayer()
    {
        _layers["Default"].Set("theme", "light");
        _layers["HostOverrides"].Set("other", 1);

        Assert.Equal("light", _stack.GetOrDefault("theme", ""));
    }

    [Fact]
    public void Remove_RevealsLowerLayer()
    {
        _layers["Default"].Set("theme", "light");
        _layers["HostUser"].Set("theme", "dark");

        _layers["HostUser"].Remove("theme");

        Assert.Equal("light", _stack.GetOrDefault("theme", ""));
    }

    [Fact]
    public void Null_HidesLowerLayers()
    {
        _layers["Default"].Set("theme", "light");
        _layers["HostUser"].SetRaw("theme", null);

        Assert.False(_stack.TryGet<string>("theme", out _));
        Assert.True(_stack.TryGetRaw("theme", out var rawValue));
        Assert.Null(rawValue);
        Assert.Equal("fallback", _stack.GetOrDefault("theme", "fallback"));
    }

    [Fact]
    public void Null_CanBeOverriddenByHigherLayer()
    {
        _layers["HostUser"].SetRaw("theme", null);
        _layers["ClientUser"].Set("theme", "dark");

        Assert.Equal("dark", _stack.GetOrDefault("theme", ""));
    }

    [Fact]
    public void IncompatibleValue_InHigherLayer_ThrowsInsteadOfFallingBack()
    {
        _layers["Default"].Set("size", 12);
        _layers["ClientUser"].Set("size", "large");

        var exception = Assert.Throws<InvalidOperationException>(() => _stack.TryGet<int>("size", out _));
        Assert.Contains("'ClientUser'", exception.Message);
        Assert.Contains("'size'", exception.Message);
    }

    [Fact]
    public void WholeValues_AreReplacedNotMerged()
    {
        _layers["Default"].SetRaw("window", JsonNode.Parse("""{"width":800,"height":600}"""));
        _layers["HostUser"].SetRaw("window", JsonNode.Parse("""{"width":1024}"""));

        Assert.True(_stack.TryGetRaw("window", out var rawValue));
        Assert.Equal("""{"width":1024}""", rawValue!.ToJsonString());
    }

    [Fact]
    public void Arrays_AreReplacedNotMerged()
    {
        _layers["Default"].Set("tabs", new[] { "Home", "Settings" });
        _layers["HostUser"].Set("tabs", new[] { "Home" });

        Assert.Equal(["Home"], _stack.GetOrDefault<string[]>("tabs", []));
    }

    [Fact]
    public void Stack_SeesLaterChangesOfLayers()
    {
        Assert.False(_stack.TryGetRaw("key", out _));

        _layers["Global"].Set("key", 1);

        Assert.Equal(1, _stack.GetOrDefault("key", 0));
    }

    [Fact]
    public void TryGetRaw_ReturnsCopy()
    {
        _layers["Default"].SetRaw("list", new JsonArray(1));
        Assert.True(_stack.TryGetRaw("list", out var rawValue));
        rawValue!.AsArray().Add(2);

        Assert.True(_stack.TryGetRaw("list", out var again));
        Assert.Equal("[1]", again!.ToJsonString());
    }

    [Fact]
    public void Constructor_CopiesLayerList()
    {
        var layers = new List<IReadableSettingsLayer> { new SettingsLayerStore("A") };
        var stack = new SettingsLayerStack(layers);

        layers.Add(new SettingsLayerStore("B"));

        Assert.Single(stack.Layers);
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

        Assert.Equal(2, stack.Layers.Count);
    }

    [Fact]
    public void ReadOnlyLayers_TakePart()
    {
        var defaults = new SettingsLayerStore("Default");
        defaults.Set("theme", "light");
        var user = new SettingsLayerStore("User");
        var stack = new SettingsLayerStack([new ReadOnlyLayer(defaults), user]);

        Assert.Equal("light", stack.GetOrDefault("theme", ""));
        user.Set("theme", "dark");
        Assert.Equal("dark", stack.GetOrDefault("theme", ""));
    }

    [Fact]
    public void ReadOnlyLayer_AboveWritableLayer_Wins()
    {
        var overrides = new SettingsLayerStore("HostOverrides");
        overrides.Set("theme", "contrast");
        var user = new SettingsLayerStore("User");
        user.Set("theme", "dark");
        var stack = new SettingsLayerStack([user, new ReadOnlyLayer(overrides)]);

        Assert.Equal("contrast", stack.GetOrDefault("theme", ""));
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

        Assert.ThrowsAny<ArgumentException>(() => stack.TryGet<int>(key!, out _));
        Assert.ThrowsAny<ArgumentException>(() => stack.TryGetRaw(key!, out _));
    }

    [Fact]
    public void ConcurrentReadsAndWrites_DoNotThrow()
    {
        Parallel.For(0, 10_000, index =>
        {
            var layer = _layers[LayerNames[index % LayerNames.Length]];
            if (index % 5 == 0)
                layer.Remove("key");
            else
                layer.Set("key", index);
            _stack.TryGet<int>("key", out _);
        });
    }
}
