using System.Text.Json.Nodes;
using Shebrat.Core.Settings;

namespace Shebrat.Core.Tests.Settings;

public class SettingsResolveTests
{
    private static readonly string[] LayerNames =
        ["Default", "Global", "HostMachine", "HostUser", "ClientMachine", "ClientUser", "HostOverrides"];

    private readonly Dictionary<string, SettingsLayerStore> _layers = LayerNames.ToDictionary(name => name, name => new SettingsLayerStore(name));
    private readonly SettingsLayerStack _stack;

    public SettingsResolveTests()
    {
        _stack = new SettingsLayerStack(LayerNames.Select(name => _layers[name]));
    }

    private static string[] TraceNames(IResolvedSetting resolved) => resolved.Layers.Select(entry => entry.Layer.LayerName).ToArray();

    [Fact]
    public void MissingKey_HasEmptyTraceAndNoValue()
    {
        _layers["Default"].Set("other", 1);

        var resolved = _stack.Resolve("missing");

        Assert.Equal("missing", resolved.Key);
        Assert.Empty(resolved.Layers);
        Assert.False(resolved.TryGetValue<int>(out _));
        Assert.False(resolved.TryGetValueRaw(out var rawValue));
        Assert.Null(rawValue);
    }

    [Fact]
    public void EmptyStack_ResolvesToNothing()
    {
        var resolved = new SettingsLayerStack([]).Resolve("key");

        Assert.Empty(resolved.Layers);
        Assert.False(resolved.TryGetValueRaw(out _));
    }

    [Fact]
    public void Trace_ListsDefiningLayers_LowestFirst()
    {
        _layers["ClientUser"].Set("key", 3);
        _layers["Default"].Set("key", 1);
        _layers["HostUser"].Set("key", 2);

        var resolved = _stack.Resolve("key");

        Assert.Equal(["Default", "HostUser", "ClientUser"], TraceNames(resolved));
        Assert.Same(_layers["ClientUser"], resolved.Layers[^1].Layer);
        Assert.All(resolved.Layers, entry => Assert.Equal(SettingLayerInstruction.Redefine, entry.Instruction));
    }

    [Fact]
    public void Value_ComesFromHighestLayer()
    {
        _layers["Default"].Set("key", "Default");
        _layers["HostOverrides"].Set("key", "HostOverrides");

        Assert.True(_stack.Resolve("key").TryGetValue<string>(out var value));
        Assert.Equal("HostOverrides", value);
    }

    [Fact]
    public void Trace_IncludesNullLayers_AndNullHidesLowerLayers()
    {
        _layers["Default"].Set("key", 1);
        _layers["HostUser"].SetRaw("key", null);

        var resolved = _stack.Resolve("key");

        Assert.Equal(["Default", "HostUser"], TraceNames(resolved));
        Assert.False(resolved.TryGetValue<int>(out _));
        Assert.True(resolved.TryGetValueRaw(out var rawValue));
        Assert.Null(rawValue);
    }

    [Fact]
    public void NullOverriddenByHigherLayer_ResolvesToHigherValue()
    {
        _layers["HostUser"].SetRaw("key", null);
        _layers["ClientUser"].Set("key", 5);

        var resolved = _stack.Resolve("key");

        Assert.Equal(["HostUser", "ClientUser"], TraceNames(resolved));
        Assert.True(resolved.TryGetValue<int>(out var value));
        Assert.Equal(5, value);
    }

    [Fact]
    public void Resolve_MatchesFastPath()
    {
        _layers["Default"].Set("number", 1);
        _layers["HostUser"].Set("number", 2);
        _layers["Global"].Set("list", new[] { "a", "b" });
        _layers["ClientMachine"].SetRaw("nothing", null);
        _layers["Default"].Set("hidden", 1);
        _layers["HostOverrides"].SetRaw("hidden", null);

        foreach (var key in new[] { "number", "list", "nothing", "hidden", "missing" })
        {
            var resolved = _stack.Resolve(key);
            Assert.Equal(_stack.TryGetRaw(key, out var fastRaw), resolved.TryGetValueRaw(out var resolvedRaw));
            Assert.True(JsonNode.DeepEquals(fastRaw, resolvedRaw), key);
            Assert.Equal(_stack.TryGet<JsonNode>(key, out _), resolved.TryGetValue<JsonNode>(out _));
        }
    }

    [Fact]
    public void Value_IsCached_LaterLayerChangesDoNotAffectIt()
    {
        _layers["Default"].Set("key", 1);
        _layers["HostUser"].Set("key", 2);
        var resolved = _stack.Resolve("key");

        _layers["HostUser"].Remove("key");
        _layers["HostOverrides"].Set("key", 9);
        _layers["Default"].Set("key", 7);

        Assert.True(resolved.TryGetValue<int>(out var value));
        Assert.Equal(2, value);
        Assert.Equal(["Default", "HostUser"], TraceNames(resolved));
        Assert.Equal(9, _stack.GetOrDefault("key", 0));
    }

    [Fact]
    public void Value_IsCached_ChangedObjectInLayerDoesNotAffectIt()
    {
        var node = new JsonObject { ["name"] = "before" };
        _layers["Default"].SetRaw("key", node);
        var resolved = _stack.Resolve("key");

        _layers["Default"].SetRaw("key", new JsonObject { ["name"] = "after" });
        node["name"] = "changed";

        Assert.True(resolved.TryGetValueRaw(out var rawValue));
        Assert.Equal("before", rawValue!["name"]!.GetValue<string>());
    }

    [Fact]
    public void TryGetValueRaw_ReturnsCopy()
    {
        _layers["Default"].SetRaw("key", new JsonObject { ["name"] = "original" });
        var resolved = _stack.Resolve("key");

        Assert.True(resolved.TryGetValueRaw(out var first));
        first!["name"] = "changed";
        new JsonObject { ["joined"] = first };

        Assert.True(resolved.TryGetValueRaw(out var second));
        Assert.Equal("original", second!["name"]!.GetValue<string>());
        Assert.Null(second.Parent);
    }

    [Fact]
    public void TryGetValue_ConvertsLikeStack()
    {
        _layers["Default"].SetRaw("key", JsonNode.Parse("""{ "Name": "x", "Count": 3 }"""));
        _layers["HostUser"].Set("number", 5);
        _layers["HostUser"].Set("day", DayOfWeek.Friday);

        Assert.True(_stack.Resolve("key").TryGetValue<Sample>(out var sample));
        Assert.Equal(new Sample("x", 3), sample);
        Assert.True(_stack.Resolve("number").TryGetValue<long>(out var number));
        Assert.Equal(5L, number);
        Assert.True(_stack.Resolve("day").TryGetValue<DayOfWeek>(out var day));
        Assert.Equal(DayOfWeek.Friday, day);
    }

    [Fact]
    public void IncompatibleValue_ThrowsNamingKeyAndWinningLayer()
    {
        _layers["Default"].Set("key", 1);
        _layers["ClientUser"].Set("key", "text");
        var resolved = _stack.Resolve("key");

        var exception = Assert.Throws<InvalidOperationException>(() => resolved.TryGetValue<int>(out _));

        Assert.Contains("'key'", exception.Message);
        Assert.Contains("'ClientUser'", exception.Message);
    }

    [Fact]
    public void ReadOnlyAndWritableLayers_AppearInTrace()
    {
        var defaults = new SettingsLayerStore("Default");
        defaults.Set("key", 1);
        var user = new SettingsLayerStore("User");
        user.Set("key", 2);
        var stack = new SettingsLayerStack([new ReadOnlyLayer(defaults), user]);

        var resolved = stack.Resolve("key");

        Assert.IsType<ReadOnlyLayer>(resolved.Layers[0].Layer);
        Assert.Same(user, resolved.Layers[1].Layer);
    }

    [Fact]
    public void Trace_CannotBeChangedByCaller()
    {
        _layers["Default"].Set("key", 1);
        var resolved = _stack.Resolve("key");

        Assert.False(resolved.Layers is List<ResolvedSettingLayer>);
        Assert.Throws<NotSupportedException>(() => ((IList<ResolvedSettingLayer>)resolved.Layers).Add(default));
    }

    [Fact]
    public void Keys_AreCaseSensitive()
    {
        _layers["Default"].Set("Key", 1);

        Assert.Empty(_stack.Resolve("key").Layers);
        Assert.Single(_stack.Resolve("Key").Layers);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t")]
    public void InvalidKeys_AreRejected(string? key)
    {
        Assert.ThrowsAny<ArgumentException>(() => _stack.Resolve(key!));
        Assert.ThrowsAny<ArgumentException>(() => new SettingsLayerStack([]).Resolve(key!));
    }

    [Fact]
    public void SharedResolvedSetting_CanBeReadConcurrently()
    {
        _layers["Default"].SetRaw("key", JsonNode.Parse("""{ "Name": "x", "Count": 3, "Tags": ["a", "b"] }"""));
        var resolved = _stack.Resolve("key");

        Parallel.For(0, 2000, index =>
        {
            if (index % 2 == 0)
            {
                Assert.True(resolved.TryGetValue<Sample>(out var sample));
                Assert.Equal(3, sample.Count);
            }
            else
            {
                Assert.True(resolved.TryGetValueRaw(out var rawValue));
                Assert.Equal(2, rawValue!["Tags"]!.AsArray().Count);
            }
        });
    }

    [Fact]
    public void ConcurrentResolveAndWrites_DoNotThrow()
    {
        Parallel.For(0, 2000, index =>
        {
            var layer = _layers[LayerNames[index % LayerNames.Length]];
            if (index % 3 == 0)
                layer.Remove("key");
            else
                layer.Set("key", index);
            var resolved = _stack.Resolve("key");
            Assert.All(resolved.Layers, entry => Assert.Equal(SettingLayerInstruction.Redefine, entry.Instruction));
            resolved.TryGetValue<int>(out _);
        });
    }

    private sealed record Sample(string Name, int Count);

    private sealed class ReadOnlyLayer(SettingsLayerStore inner) : IReadableSettingsLayer
    {
        public string LayerName => inner.LayerName;
        public bool TryGet<T>(string key, [System.Diagnostics.CodeAnalysis.MaybeNullWhen(false)] out T value) => inner.TryGet(key, out value);
        public bool TryGetRaw(string key, out JsonNode? rawValue) => inner.TryGetRaw(key, out rawValue);
    }
}