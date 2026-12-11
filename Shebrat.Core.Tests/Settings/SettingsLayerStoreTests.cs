using System.Text.Json.Nodes;
using Shebrat.Core.Settings;

namespace Shebrat.Core.Tests.Settings;

public class SettingsLayerStoreTests
{
    private readonly SettingsLayerStore _store = new("User");

    public record Window(string Title, int Width, List<string> Tabs);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Constructor_RejectsInvalidLayerName(string? layerName)
    {
        Assert.ThrowsAny<ArgumentException>(() => new SettingsLayerStore(layerName!));
    }

    [Fact]
    public void LayerName_IsKept()
    {
        Assert.Equal("User", _store.LayerName);
    }

    [Fact]
    public void TryGet_WithoutValue_ReturnsFalse()
    {
        Assert.False(_store.TryGet<int>("missing", out var value));
        Assert.Equal(0, value);
        Assert.False(_store.TryGetRaw("missing", out var rawValue));
        Assert.Null(rawValue);
    }

    [Fact]
    public void Set_RoundTripsScalars()
    {
        var time = new DateTimeOffset(2026, 12, 11, 14, 40, 29, TimeSpan.FromHours(1));
        var id = Guid.NewGuid();
        _store.Set("int", 42);
        _store.Set("long", long.MaxValue);
        _store.Set("double", 0.1);
        _store.Set("decimal", 1.23m);
        _store.Set("bool", true);
        _store.Set("string", "text with \"quotes\" and ünïcode");
        _store.Set("emptyString", "");
        _store.Set("time", time);
        _store.Set("guid", id);

        Assert.Equal(42, _store.GetOrDefault("int", 0));
        Assert.Equal(long.MaxValue, _store.GetOrDefault("long", 0L));
        Assert.Equal(0.1, _store.GetOrDefault("double", 0.0));
        Assert.Equal(1.23m, _store.GetOrDefault("decimal", 0m));
        Assert.True(_store.GetOrDefault("bool", false));
        Assert.Equal("text with \"quotes\" and ünïcode", _store.GetOrDefault("string", ""));
        Assert.Equal("", _store.GetOrDefault("emptyString", "fallback"));
        Assert.Equal(time, _store.GetOrDefault("time", default(DateTimeOffset)));
        Assert.Equal(id, _store.GetOrDefault("guid", Guid.Empty));
    }

    [Fact]
    public void Set_RoundTripsCollectionsAndObjects()
    {
        var window = new Window("Main", 800, ["Home", "Settings"]);
        _store.Set("list", new List<int> { 1, 2, 3 });
        _store.Set("dictionary", new Dictionary<string, int> { ["a"] = 1 });
        _store.Set("window", window);

        Assert.Equal([1, 2, 3], _store.GetOrDefault<List<int>>("list", []));
        Assert.Equal(1, _store.GetOrDefault<Dictionary<string, int>>("dictionary", [])["a"]);
        var readWindow = _store.GetOrDefault<Window?>("window", null);
        Assert.NotNull(readWindow);
        Assert.Equal(window.Title, readWindow.Title);
        Assert.Equal(window.Width, readWindow.Width);
        Assert.Equal(window.Tabs, readWindow.Tabs);
    }

    [Fact]
    public void Set_StoresObjectsAsJsonObjects()
    {
        _store.Set("window", new Window("Main", 800, []));
        _store.Set("list", new List<int> { 1 });

        Assert.True(_store.TryGetRaw("window", out var window));
        Assert.IsType<JsonObject>(window);
        Assert.True(_store.TryGetRaw("list", out var list));
        Assert.IsType<JsonArray>(list);
    }

    [Fact]
    public void Set_ReplacesExistingValue()
    {
        _store.Set("key", 1);
        _store.Set("key", 2);
        _store.Set("key", "now a string");

        Assert.Equal("now a string", _store.GetOrDefault("key", ""));
    }

    [Fact]
    public void TryGet_ConvertsCompatibleNumbers()
    {
        _store.Set("set", 1);
        _store.SetRaw("parsed", JsonNode.Parse("1"));

        Assert.Equal(1L, _store.GetOrDefault("set", 0L));
        Assert.Equal(1.0, _store.GetOrDefault("set", 0.0));
        Assert.Equal(1L, _store.GetOrDefault("parsed", 0L));
        Assert.Equal(1m, _store.GetOrDefault("parsed", 0m));
    }

    [Fact]
    public void TryGet_WithIncompatibleType_ThrowsWithKeyAndLayer()
    {
        _store.Set("text", "not a number");

        var exception = Assert.Throws<InvalidOperationException>(() => _store.TryGet<int>("text", out _));
        Assert.Contains("'text'", exception.Message);
        Assert.Contains("'User'", exception.Message);
        Assert.Contains("\"not a number\"", exception.Message);
    }

    [Fact]
    public void TryGet_WithFractionAsInteger_Throws()
    {
        _store.Set("fraction", 1.5);

        Assert.Throws<InvalidOperationException>(() => _store.TryGet<int>("fraction", out _));
    }

    [Fact]
    public void TryGet_WithOverflow_Throws()
    {
        _store.Set("big", long.MaxValue);

        Assert.Throws<InvalidOperationException>(() => _store.TryGet<int>("big", out _));
    }

    [Fact]
    public void Set_Null_IsStoredButNotReadAsValue()
    {
        _store.Set<string?>("key", null);

        Assert.False(_store.TryGet<string>("key", out _));
        Assert.True(_store.TryGetRaw("key", out var rawValue));
        Assert.Null(rawValue);
        Assert.Equal("fallback", _store.GetOrDefault("key", "fallback"));
    }

    [Fact]
    public void SetRaw_Null_IsStoredButNotReadAsValue()
    {
        _store.SetRaw("key", null);

        Assert.False(_store.TryGet<int>("key", out _));
        Assert.True(_store.TryGetRaw("key", out var rawValue));
        Assert.Null(rawValue);
    }

    [Fact]
    public void SetRaw_ParsedJsonNull_IsStoredAsNull()
    {
        _store.SetRaw("key", JsonNode.Parse("null"));

        Assert.True(_store.TryGetRaw("key", out var rawValue));
        Assert.Null(rawValue);
    }

    [Fact]
    public void TryGet_NullAsValueType_ReturnsFalse()
    {
        _store.SetRaw("key", null);

        Assert.False(_store.TryGet<int>("key", out var value));
        Assert.Equal(0, value);
        Assert.False(_store.TryGet<int?>("key", out _));
    }

    [Fact]
    public void Set_CopiesValue()
    {
        var list = new List<int> { 1 };
        _store.Set("list", list);
        list.Add(2);

        Assert.Equal([1], _store.GetOrDefault<List<int>>("list", []));
    }

    [Fact]
    public void SetRaw_CopiesNode()
    {
        var node = new JsonArray(1);
        _store.SetRaw("list", node);
        node.Add(2);

        Assert.Equal("[1]", RawJson("list"));
    }

    [Fact]
    public void TryGetRaw_ReturnsCopy()
    {
        _store.SetRaw("list", new JsonArray(1));
        Assert.True(_store.TryGetRaw("list", out var rawValue));
        rawValue!.AsArray().Add(2);

        Assert.Equal("[1]", RawJson("list"));
    }

    [Fact]
    public void SetRaw_AcceptsNodeWithParent()
    {
        var parent = JsonNode.Parse("""{"child":[1,2]}""")!;

        _store.SetRaw("list", parent["child"]);

        Assert.Equal("[1,2]", RawJson("list"));
    }

    [Fact]
    public void SetRaw_SameNodeInTwoLayers_Works()
    {
        var other = new SettingsLayerStore("Other");
        var node = new JsonArray(1);

        _store.SetRaw("list", node);
        other.SetRaw("list", node);

        Assert.Equal("[1]", RawJson("list"));
        Assert.True(other.TryGetRaw("list", out _));
    }

    [Fact]
    public void TryGetRaw_ResultCanJoinAnotherDocument()
    {
        _store.SetRaw("list", new JsonArray(1));
        Assert.True(_store.TryGetRaw("list", out var rawValue));

        var document = new JsonObject { ["list"] = rawValue };

        Assert.Equal("""{"list":[1]}""", document.ToJsonString());
    }

    [Fact]
    public void Enums_AreStoredByName()
    {
        _store.Set("day", DayOfWeek.Friday);

        Assert.Equal("\"Friday\"", RawJson("day"));
        Assert.Equal(DayOfWeek.Friday, _store.GetOrDefault("day", DayOfWeek.Monday));
    }

    [Fact]
    public void Enums_AreReadFromNumbers()
    {
        _store.SetRaw("day", JsonValue.Create(5));

        Assert.Equal(DayOfWeek.Friday, _store.GetOrDefault("day", DayOfWeek.Monday));
    }

    [Fact]
    public void Enums_WithUnknownName_Throw()
    {
        _store.SetRaw("day", JsonValue.Create("Caturday"));

        Assert.Throws<InvalidOperationException>(() => _store.TryGet<DayOfWeek>("day", out _));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void Set_NonJsonNumber_ThrowsAndKeepsOldValue(double value)
    {
        _store.Set("number", 1.0);

        Assert.ThrowsAny<ArgumentException>(() => _store.Set("number", value));
        Assert.Equal(1.0, _store.GetOrDefault("number", 0.0));
    }

    [Fact]
    public void Remove_RemovesValue()
    {
        _store.Set("key", 1);

        Assert.True(_store.Remove("key"));
        Assert.False(_store.TryGetRaw("key", out _));
        Assert.False(_store.Remove("key"));
    }

    [Fact]
    public void Remove_RemovesNullValue()
    {
        _store.SetRaw("key", null);

        Assert.True(_store.Remove("key"));
        Assert.False(_store.TryGetRaw("key", out _));
    }

    [Fact]
    public void Keys_AreCaseSensitive()
    {
        _store.Set("Theme", "dark");
        _store.Set("theme", "light");

        Assert.Equal("dark", _store.GetOrDefault("Theme", ""));
        Assert.Equal("light", _store.GetOrDefault("theme", ""));
        Assert.False(_store.TryGetRaw("THEME", out _));
    }

    [Fact]
    public void Keys_AreNotTrimmed()
    {
        _store.Set("key", 1);

        Assert.False(_store.TryGetRaw(" key", out _));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t")]
    public void AllMethods_RejectInvalidKeys(string? key)
    {
        Assert.ThrowsAny<ArgumentException>(() => _store.TryGet<int>(key!, out _));
        Assert.ThrowsAny<ArgumentException>(() => _store.TryGetRaw(key!, out _));
        Assert.ThrowsAny<ArgumentException>(() => _store.Set(key!, 1));
        Assert.ThrowsAny<ArgumentException>(() => _store.SetRaw(key!, null));
        Assert.ThrowsAny<ArgumentException>(() => _store.Remove(key!));
    }

    [Fact]
    public void GetOrDefault_WithIncompatibleType_Throws()
    {
        _store.Set("text", "abc");

        Assert.Throws<InvalidOperationException>(() => _store.GetOrDefault("text", 0));
    }

    [Fact]
    public void ConcurrentReadsAndWrites_DoNotThrow()
    {
        Parallel.For(0, 10_000, index =>
        {
            var key = $"key{index % 16}";
            _store.Set(key, new List<int> { index });
            _store.TryGet<List<int>>(key, out _);
            _store.TryGetRaw(key, out _);
            if (index % 7 == 0)
                _store.Remove(key);
        });
    }

    private string? RawJson(string key)
    {
        Assert.True(_store.TryGetRaw(key, out var rawValue));
        return rawValue?.ToJsonString();
    }
}
