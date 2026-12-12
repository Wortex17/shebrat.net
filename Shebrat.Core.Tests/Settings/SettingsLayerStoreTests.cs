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
        Assert.False(_store.TryGetSettingValue<int>("missing", out var value));
        Assert.Equal(0, value);
        Assert.False(_store.TryGetSettingValueRaw("missing", out var rawValue));
        Assert.Null(rawValue);
    }

    [Fact]
    public void Set_RoundTripsScalars()
    {
        var time = new DateTimeOffset(2026, 12, 11, 14, 40, 29, TimeSpan.FromHours(1));
        var id = Guid.NewGuid();
        _store.SetSettingValue("int", 42);
        _store.SetSettingValue("long", long.MaxValue);
        _store.SetSettingValue("double", 0.1);
        _store.SetSettingValue("decimal", 1.23m);
        _store.SetSettingValue("bool", true);
        _store.SetSettingValue("string", "text with \"quotes\" and ünïcode");
        _store.SetSettingValue("emptyString", "");
        _store.SetSettingValue("time", time);
        _store.SetSettingValue("guid", id);

        Assert.Equal(42, _store.GetOrDefaultSettingValue("int", 0));
        Assert.Equal(long.MaxValue, _store.GetOrDefaultSettingValue("long", 0L));
        Assert.Equal(0.1, _store.GetOrDefaultSettingValue("double", 0.0));
        Assert.Equal(1.23m, _store.GetOrDefaultSettingValue("decimal", 0m));
        Assert.True(_store.GetOrDefaultSettingValue("bool", false));
        Assert.Equal("text with \"quotes\" and ünïcode", _store.GetOrDefaultSettingValue("string", ""));
        Assert.Equal("", _store.GetOrDefaultSettingValue("emptyString", "fallback"));
        Assert.Equal(time, _store.GetOrDefaultSettingValue("time", default(DateTimeOffset)));
        Assert.Equal(id, _store.GetOrDefaultSettingValue("guid", Guid.Empty));
    }

    [Fact]
    public void Set_RoundTripsCollectionsAndObjects()
    {
        var window = new Window("Main", 800, ["Home", "Settings"]);
        _store.SetSettingValue("list", new List<int> { 1, 2, 3 });
        _store.SetSettingValue("dictionary", new Dictionary<string, int> { ["a"] = 1 });
        _store.SetSettingValue("window", window);

        Assert.Equal([1, 2, 3], _store.GetOrDefaultSettingValue<List<int>>("list", []));
        Assert.Equal(1, _store.GetOrDefaultSettingValue<Dictionary<string, int>>("dictionary", [])["a"]);
        var readWindow = _store.GetOrDefaultSettingValue<Window?>("window", null);
        Assert.NotNull(readWindow);
        Assert.Equal(window.Title, readWindow.Title);
        Assert.Equal(window.Width, readWindow.Width);
        Assert.Equal(window.Tabs, readWindow.Tabs);
    }

    [Fact]
    public void Set_StoresObjectsAsJsonObjects()
    {
        _store.SetSettingValue("window", new Window("Main", 800, []));
        _store.SetSettingValue("list", new List<int> { 1 });

        Assert.True(_store.TryGetSettingValueRaw("window", out var window));
        Assert.IsType<JsonObject>(window);
        Assert.True(_store.TryGetSettingValueRaw("list", out var list));
        Assert.IsType<JsonArray>(list);
    }

    [Fact]
    public void Set_ReplacesExistingValue()
    {
        _store.SetSettingValue("key", 1);
        _store.SetSettingValue("key", 2);
        _store.SetSettingValue("key", "now a string");

        Assert.Equal("now a string", _store.GetOrDefaultSettingValue("key", ""));
    }

    [Fact]
    public void TryGet_ConvertsCompatibleNumbers()
    {
        _store.SetSettingValue("set", 1);
        _store.SetSettingValueRaw("parsed", JsonNode.Parse("1"));

        Assert.Equal(1L, _store.GetOrDefaultSettingValue("set", 0L));
        Assert.Equal(1.0, _store.GetOrDefaultSettingValue("set", 0.0));
        Assert.Equal(1L, _store.GetOrDefaultSettingValue("parsed", 0L));
        Assert.Equal(1m, _store.GetOrDefaultSettingValue("parsed", 0m));
    }

    [Fact]
    public void TryGet_WithIncompatibleType_ThrowsWithKeyAndLayer()
    {
        _store.SetSettingValue("text", "not a number");

        var exception = Assert.Throws<InvalidOperationException>(() => _store.TryGetSettingValue<int>("text", out _));
        Assert.Contains("'text'", exception.Message);
        Assert.Contains("'User'", exception.Message);
        Assert.Contains("\"not a number\"", exception.Message);
    }

    [Fact]
    public void TryGet_WithFractionAsInteger_Throws()
    {
        _store.SetSettingValue("fraction", 1.5);

        Assert.Throws<InvalidOperationException>(() => _store.TryGetSettingValue<int>("fraction", out _));
    }

    [Fact]
    public void TryGet_WithOverflow_Throws()
    {
        _store.SetSettingValue("big", long.MaxValue);

        Assert.Throws<InvalidOperationException>(() => _store.TryGetSettingValue<int>("big", out _));
    }

    [Fact]
    public void Set_Null_IsStoredButNotReadAsValue()
    {
        _store.SetSettingValue<string?>("key", null);

        Assert.False(_store.TryGetSettingValue<string>("key", out _));
        Assert.True(_store.TryGetSettingValueRaw("key", out var rawValue));
        Assert.Null(rawValue);
        Assert.Equal("fallback", _store.GetOrDefaultSettingValue("key", "fallback"));
    }

    [Fact]
    public void SetRaw_Null_IsStoredButNotReadAsValue()
    {
        _store.SetSettingValueRaw("key", null);

        Assert.False(_store.TryGetSettingValue<int>("key", out _));
        Assert.True(_store.TryGetSettingValueRaw("key", out var rawValue));
        Assert.Null(rawValue);
    }

    [Fact]
    public void SetRaw_ParsedJsonNull_IsStoredAsNull()
    {
        _store.SetSettingValueRaw("key", JsonNode.Parse("null"));

        Assert.True(_store.TryGetSettingValueRaw("key", out var rawValue));
        Assert.Null(rawValue);
    }

    [Fact]
    public void TryGet_NullAsValueType_ReturnsFalse()
    {
        _store.SetSettingValueRaw("key", null);

        Assert.False(_store.TryGetSettingValue<int>("key", out var value));
        Assert.Equal(0, value);
        Assert.False(_store.TryGetSettingValue<int?>("key", out _));
    }

    [Fact]
    public void Set_CopiesValue()
    {
        var list = new List<int> { 1 };
        _store.SetSettingValue("list", list);
        list.Add(2);

        Assert.Equal([1], _store.GetOrDefaultSettingValue<List<int>>("list", []));
    }

    [Fact]
    public void SetRaw_CopiesNode()
    {
        var node = new JsonArray(1);
        _store.SetSettingValueRaw("list", node);
        node.Add(2);

        Assert.Equal("[1]", RawJson("list"));
    }

    [Fact]
    public void TryGetRaw_ReturnsCopy()
    {
        _store.SetSettingValueRaw("list", new JsonArray(1));
        Assert.True(_store.TryGetSettingValueRaw("list", out var rawValue));
        rawValue!.AsArray().Add(2);

        Assert.Equal("[1]", RawJson("list"));
    }

    [Fact]
    public void SetRaw_AcceptsNodeWithParent()
    {
        var parent = JsonNode.Parse("""{"child":[1,2]}""")!;

        _store.SetSettingValueRaw("list", parent["child"]);

        Assert.Equal("[1,2]", RawJson("list"));
    }

    [Fact]
    public void SetRaw_SameNodeInTwoLayers_Works()
    {
        var other = new SettingsLayerStore("Other");
        var node = new JsonArray(1);

        _store.SetSettingValueRaw("list", node);
        other.SetSettingValueRaw("list", node);

        Assert.Equal("[1]", RawJson("list"));
        Assert.True(other.TryGetSettingValueRaw("list", out _));
    }

    [Fact]
    public void TryGetRaw_ResultCanJoinAnotherDocument()
    {
        _store.SetSettingValueRaw("list", new JsonArray(1));
        Assert.True(_store.TryGetSettingValueRaw("list", out var rawValue));

        var document = new JsonObject { ["list"] = rawValue };

        Assert.Equal("""{"list":[1]}""", document.ToJsonString());
    }

    [Fact]
    public void Enums_AreStoredByName()
    {
        _store.SetSettingValue("day", DayOfWeek.Friday);

        Assert.Equal("\"Friday\"", RawJson("day"));
        Assert.Equal(DayOfWeek.Friday, _store.GetOrDefaultSettingValue("day", DayOfWeek.Monday));
    }

    [Fact]
    public void Enums_AreReadFromNumbers()
    {
        _store.SetSettingValueRaw("day", JsonValue.Create(5));

        Assert.Equal(DayOfWeek.Friday, _store.GetOrDefaultSettingValue("day", DayOfWeek.Monday));
    }

    [Fact]
    public void Enums_WithUnknownName_Throw()
    {
        _store.SetSettingValueRaw("day", JsonValue.Create("Caturday"));

        Assert.Throws<InvalidOperationException>(() => _store.TryGetSettingValue<DayOfWeek>("day", out _));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void Set_NonJsonNumber_ThrowsAndKeepsOldValue(double value)
    {
        _store.SetSettingValue("number", 1.0);

        Assert.ThrowsAny<ArgumentException>(() => _store.SetSettingValue("number", value));
        Assert.Equal(1.0, _store.GetOrDefaultSettingValue("number", 0.0));
    }

    [Fact]
    public void Remove_RemovesValue()
    {
        _store.SetSettingValue("key", 1);

        Assert.True(_store.RemoveSettingValue("key"));
        Assert.False(_store.TryGetSettingValueRaw("key", out _));
        Assert.False(_store.RemoveSettingValue("key"));
    }

    [Fact]
    public void Remove_RemovesNullValue()
    {
        _store.SetSettingValueRaw("key", null);

        Assert.True(_store.RemoveSettingValue("key"));
        Assert.False(_store.TryGetSettingValueRaw("key", out _));
    }

    [Fact]
    public void Keys_AreCaseSensitive()
    {
        _store.SetSettingValue("Theme", "dark");
        _store.SetSettingValue("theme", "light");

        Assert.Equal("dark", _store.GetOrDefaultSettingValue("Theme", ""));
        Assert.Equal("light", _store.GetOrDefaultSettingValue("theme", ""));
        Assert.False(_store.TryGetSettingValueRaw("THEME", out _));
    }

    [Fact]
    public void Keys_AreNotTrimmed()
    {
        _store.SetSettingValue("key", 1);

        Assert.False(_store.TryGetSettingValueRaw(" key", out _));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t")]
    public void AllMethods_RejectInvalidKeys(string? key)
    {
        Assert.ThrowsAny<ArgumentException>(() => _store.TryGetSettingValue<int>(key!, out _));
        Assert.ThrowsAny<ArgumentException>(() => _store.TryGetSettingValueRaw(key!, out _));
        Assert.ThrowsAny<ArgumentException>(() => _store.SetSettingValue(key!, 1));
        Assert.ThrowsAny<ArgumentException>(() => _store.SetSettingValueRaw(key!, null));
        Assert.ThrowsAny<ArgumentException>(() => _store.RemoveSettingValue(key!));
    }

    [Fact]
    public void GetOrDefault_WithIncompatibleType_Throws()
    {
        _store.SetSettingValue("text", "abc");

        Assert.Throws<InvalidOperationException>(() => _store.GetOrDefaultSettingValue("text", 0));
    }

    [Fact]
    public void ConcurrentReadsAndWrites_DoNotThrow()
    {
        Parallel.For(0, 10_000, index =>
        {
            var key = $"key{index % 16}";
            _store.SetSettingValue(key, new List<int> { index });
            _store.TryGetSettingValue<List<int>>(key, out _);
            _store.TryGetSettingValueRaw(key, out _);
            if (index % 7 == 0)
                _store.RemoveSettingValue(key);
        });
    }

    private string? RawJson(string key)
    {
        Assert.True(_store.TryGetSettingValueRaw(key, out var rawValue));
        return rawValue?.ToJsonString();
    }
}
