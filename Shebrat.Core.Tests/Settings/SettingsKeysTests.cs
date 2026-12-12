using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Nodes;
using Shebrat.Core.Settings;

namespace Shebrat.Core.Tests.Settings;

public class SettingsKeysTests
{
    private sealed class ReadOnlyLayer(SettingsLayerStore inner) : IReadableSettingsLayer
    {
        public string LayerName => inner.LayerName;
        public bool TryGetSettingValue<T>(string key, [MaybeNullWhen(false)] out T value) => inner.TryGetSettingValue(key, out value);
        public bool TryGetSettingValueRaw(string key, out JsonNode? rawValue) => inner.TryGetSettingValueRaw(key, out rawValue);
        public void FindReadableSettingsKeys(ICollection<string> keys) => inner.FindReadableSettingsKeys(keys);
    }

    private static readonly string[] LayerNames = ["Default", "Global", "User", "Overrides"];

    private readonly Dictionary<string, SettingsLayerStore> _layers = LayerNames.ToDictionary(name => name, name => new SettingsLayerStore(name));
    private readonly SettingsLayerStack _stack;

    public SettingsKeysTests()
    {
        _stack = new SettingsLayerStack(LayerNames.Select(name => _layers[name]));
    }

    private static List<string> FindKeys(IReadableSettings settings)
    {
        List<string> keys = [];
        settings.FindReadableSettingsKeys(keys);
        return keys;
    }

    private static string[] LayerNamesOf(IEnumerable<IReadableSettingsLayer> layers) => layers.Select(layer => layer.LayerName).ToArray();

    [Fact]
    public void Store_Empty_AddsNothing()
    {
        Assert.Empty(FindKeys(new SettingsLayerStore("Layer")));
    }

    [Fact]
    public void Store_AddsAllSetKeys()
    {
        var store = new SettingsLayerStore("Layer");
        store.SetSettingValue("a", 1);
        store.SetSettingValue("b", "text");
        store.SetSettingValueRaw("c", null);
        store.SetSettingValueRaw("d", new JsonObject { ["x"] = 1 });

        Assert.Equal(["a", "b", "c", "d"], FindKeys(store).Order());
    }

    [Fact]
    public void Store_DoesNotAddRemovedKeys()
    {
        var store = new SettingsLayerStore("Layer");
        store.SetSettingValue("a", 1);
        store.SetSettingValue("b", 2);
        store.RemoveSettingValue("a");

        Assert.Equal(["b"], FindKeys(store));
    }

    [Fact]
    public void Store_OverwrittenKey_IsAddedOnce()
    {
        var store = new SettingsLayerStore("Layer");
        store.SetSettingValue("a", 1);
        store.SetSettingValue("a", 2);
        store.SetSettingValueRaw("a", null);

        Assert.Equal(["a"], FindKeys(store));
    }

    [Fact]
    public void Store_KeysAreCaseSensitive()
    {
        var store = new SettingsLayerStore("Layer");
        store.SetSettingValue("Key", 1);
        store.SetSettingValue("key", 2);

        Assert.Equal(["Key", "key"], FindKeys(store).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Store_SkipsKeysAlreadyInCollection_AndKeepsOthers()
    {
        var store = new SettingsLayerStore("Layer");
        store.SetSettingValue("a", 1);
        store.SetSettingValue("b", 2);
        List<string> keys = ["a", "unrelated"];

        store.FindReadableSettingsKeys(keys);

        Assert.Equal(["a", "b", "unrelated"], keys.Order());
    }

    [Fact]
    public void Store_UsesComparerOfCollection()
    {
        // Merging keys that differ in case is the caller's choice
        var store = new SettingsLayerStore("Layer");
        store.SetSettingValue("Key", 1);
        store.SetSettingValue("key", 2);
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        store.FindReadableSettingsKeys(keys);

        Assert.Single(keys);
    }

    [Fact]
    public void Store_FillsHashSet()
    {
        var store = new SettingsLayerStore("Layer");
        store.SetSettingValue("a", 1);
        var keys = new HashSet<string>(StringComparer.Ordinal) { "a" };

        store.FindReadableSettingsKeys(keys);

        Assert.Equal(["a"], keys);
    }

    [Fact]
    public void Store_RejectsNullCollection()
    {
        Assert.Throws<ArgumentNullException>(() => new SettingsLayerStore("Layer").FindReadableSettingsKeys(null!));
    }

    [Fact]
    public void Store_KeysAreSnapshot()
    {
        var store = new SettingsLayerStore("Layer");
        store.SetSettingValue("a", 1);
        var keys = FindKeys(store);

        store.SetSettingValue("b", 2);
        store.RemoveSettingValue("a");

        Assert.Equal(["a"], keys);
    }

    [Fact]
    public void Store_ConcurrentWrites_DoNotThrow()
    {
        var store = new SettingsLayerStore("Layer");
        Parallel.For(0, 2000, index =>
        {
            var key = $"key{index % 50}";
            if (index % 3 == 0)
                store.RemoveSettingValue(key);
            else
                store.SetSettingValue(key, index);
            var keys = FindKeys(store);
            Assert.Equal(keys.Count, keys.Distinct().Count());
        });
    }

    [Fact]
    public void Stack_Empty_AddsNothing()
    {
        Assert.Empty(FindKeys(new SettingsLayerStack([])));
        Assert.Empty(FindKeys(_stack));
    }

    [Fact]
    public void Stack_AddsUnionOfLayers_EachKeyOnce()
    {
        _layers["Default"].SetSettingValue("a", 1);
        _layers["Default"].SetSettingValue("b", 1);
        _layers["User"].SetSettingValue("b", 2);
        _layers["Overrides"].SetSettingValue("b", 3);
        _layers["Overrides"].SetSettingValue("c", 3);

        var keys = FindKeys(_stack);

        Assert.Equal(["a", "b", "c"], keys.Order());
    }

    [Fact]
    public void Stack_AddsKeysHiddenByNull()
    {
        _layers["Default"].SetSettingValue("hidden", 1);
        _layers["Overrides"].SetSettingValueRaw("hidden", null);
        _layers["User"].SetSettingValueRaw("cleared", null);

        Assert.Equal(["cleared", "hidden"], FindKeys(_stack).Order());
    }

    [Fact]
    public void Stack_SkipsKeysAlreadyInCollection()
    {
        _layers["Default"].SetSettingValue("a", 1);
        _layers["User"].SetSettingValue("a", 2);
        List<string> keys = ["a"];

        _stack.FindReadableSettingsKeys(keys);

        Assert.Equal(["a"], keys);
    }

    [Fact]
    public void Stack_IncludesReadOnlyLayers()
    {
        var defaults = new SettingsLayerStore("Default");
        defaults.SetSettingValue("fromDefaults", 1);
        var user = new SettingsLayerStore("User");
        user.SetSettingValue("fromUser", 1);
        var stack = new SettingsLayerStack([new ReadOnlyLayer(defaults), user]);

        Assert.Equal(["fromDefaults", "fromUser"], FindKeys(stack).Order());
    }

    [Fact]
    public void Stack_RejectsNullCollection()
    {
        Assert.Throws<ArgumentNullException>(() => _stack.FindReadableSettingsKeys(null!));
        Assert.Throws<ArgumentNullException>(() => new SettingsLayerStack([]).FindReadableSettingsKeys(null!));
    }

    [Fact]
    public void Stack_SeesLaterChangesOfLayers()
    {
        _layers["Default"].SetSettingValue("a", 1);
        Assert.Equal(["a"], FindKeys(_stack));

        _layers["Default"].RemoveSettingValue("a");
        _layers["User"].SetSettingValue("b", 1);

        Assert.Equal(["b"], FindKeys(_stack));
    }

    [Fact]
    public void KeyLayers_Empty_ReturnsEmptyDictionary()
    {
        Assert.Empty(_stack.FindReadableSettingsKeyLayers());
        Assert.Empty(new SettingsLayerStack([]).FindReadableSettingsKeyLayers());
    }

    [Fact]
    public void KeyLayers_ListsDefiningLayers_LowestFirst()
    {
        _layers["Overrides"].SetSettingValue("key", 3);
        _layers["Default"].SetSettingValue("key", 1);
        _layers["User"].SetSettingValue("key", 2);
        _layers["Global"].SetSettingValue("other", 1);

        var keyLayers = _stack.FindReadableSettingsKeyLayers();

        Assert.Equal(["key", "other"], keyLayers.Keys.Order());
        Assert.Equal(["Default", "User", "Overrides"], LayerNamesOf(keyLayers["key"]));
        Assert.Equal(["Global"], LayerNamesOf(keyLayers["other"]));
        Assert.Same(_layers["Overrides"], keyLayers["key"][^1]);
    }

    [Fact]
    public void KeyLayers_MatchResolveTrace()
    {
        _layers["Default"].SetSettingValue("a", 1);
        _layers["User"].SetSettingValueRaw("a", null);
        _layers["Global"].SetSettingValue("b", "x");
        _layers["Overrides"].SetSettingValue("b", "y");
        _layers["Overrides"].SetSettingValue("c", true);

        foreach (var (key, layers) in _stack.FindReadableSettingsKeyLayers())
            Assert.Equal(_stack.Resolve(key).Layers.Select(entry => entry.Layer), layers);
    }

    [Fact]
    public void KeyLayers_KeysMatchFindReadableSettingsKeys()
    {
        _layers["Default"].SetSettingValue("a", 1);
        _layers["User"].SetSettingValue("b", 1);
        _layers["Overrides"].SetSettingValueRaw("c", null);
        _layers["Overrides"].SetSettingValue("a", 2);

        Assert.Equal(FindKeys(_stack).Order(), _stack.FindReadableSettingsKeyLayers().Keys.Order());
    }

    [Fact]
    public void KeyLayers_IncludeNullValues()
    {
        _layers["Default"].SetSettingValue("key", 1);
        _layers["Overrides"].SetSettingValueRaw("key", null);

        Assert.Equal(["Default", "Overrides"], LayerNamesOf(_stack.FindReadableSettingsKeyLayers()["key"]));
    }

    [Fact]
    public void KeyLayers_DoNotListRemovedKeys()
    {
        _layers["Default"].SetSettingValue("key", 1);
        _layers["User"].SetSettingValue("key", 2);
        _layers["User"].RemoveSettingValue("key");

        Assert.Equal(["Default"], LayerNamesOf(_stack.FindReadableSettingsKeyLayers()["key"]));
    }

    [Fact]
    public void KeyLayers_CompareKeysOrdinally()
    {
        _layers["Default"].SetSettingValue("Key", 1);
        _layers["User"].SetSettingValue("key", 2);

        var keyLayers = _stack.FindReadableSettingsKeyLayers();

        Assert.Same(StringComparer.Ordinal, keyLayers.Comparer);
        Assert.Equal(["Default"], LayerNamesOf(keyLayers["Key"]));
        Assert.Equal(["User"], LayerNamesOf(keyLayers["key"]));
    }

    [Fact]
    public void KeyLayers_IncludeReadOnlyLayers()
    {
        var defaults = new SettingsLayerStore("Default");
        defaults.SetSettingValue("key", 1);
        var user = new SettingsLayerStore("User");
        user.SetSettingValue("key", 2);
        var readOnlyDefaults = new ReadOnlyLayer(defaults);
        var stack = new SettingsLayerStack([readOnlyDefaults, user]);

        var layers = stack.FindReadableSettingsKeyLayers()["key"];

        Assert.Same(readOnlyDefaults, layers[0]);
        Assert.Same(user, layers[1]);
    }

    [Fact]
    public void KeyLayers_AreSnapshot_AndFreshPerCall()
    {
        _layers["Default"].SetSettingValue("key", 1);
        var first = _stack.FindReadableSettingsKeyLayers();

        first["key"].Clear();
        first["added"] = [];
        _layers["User"].SetSettingValue("key", 2);

        Assert.Empty(first["key"]);
        var second = _stack.FindReadableSettingsKeyLayers();
        Assert.Equal(["key"], second.Keys);
        Assert.Equal(["Default", "User"], LayerNamesOf(second["key"]));
    }

    [Fact]
    public void KeyLayers_ConcurrentWrites_DoNotThrow()
    {
        Parallel.For(0, 2000, index =>
        {
            var layer = _layers[LayerNames[index % LayerNames.Length]];
            var key = $"key{index % 20}";
            if (index % 3 == 0)
                layer.RemoveSettingValue(key);
            else
                layer.SetSettingValue(key, index);
            foreach (var layers in _stack.FindReadableSettingsKeyLayers().Values)
                Assert.NotEmpty(layers);
        });
    }
}