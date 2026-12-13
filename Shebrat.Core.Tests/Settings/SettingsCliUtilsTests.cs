using System.Text.Json.Nodes;
using Shebrat.Core.Settings;
using Shebrat.Core.Settings.Defaults;

namespace Shebrat.Core.Tests.Settings;

public class SettingsCliUtilsTests
{
    private static Dictionary<string, JsonNode?> Read(params string[] args)
    {
        var values = SettingsCliUtils.ReadValues(args, out var errors);
        Assert.Empty(errors);
        return values;
    }

    private static void AssertJson(string expectedJson, JsonNode? actual)
    {
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expectedJson), actual), $"Expected {expectedJson}, got {actual?.ToJsonString() ?? "null"}");
    }

    private static void AssertText(string expected, JsonNode? actual)
    {
        Assert.NotNull(actual);
        Assert.Equal(System.Text.Json.JsonValueKind.String, actual.GetValueKind());
        Assert.Equal(expected, actual.GetValue<string>());
    }

    [Fact]
    public void NoArgs_GiveNoValues()
    {
        Assert.Empty(Read());
    }

    [Fact]
    public void UnknownArgs_AreSkipped()
    {
        var values = Read("--log-level", "Debug", "--Logging:LogLevel:Default=Debug", "positional", "--setting", "--settingx:key=1", "-setting:key=1", "--Settings:key=1");

        Assert.Empty(values);
    }

    [Theory]
    [InlineData("--setting:key=1")]
    [InlineData("--SETTING:key=1")]
    [InlineData("--Setting:key=1")]
    public void SettingPrefix_IsCaseInsensitive(string arg)
    {
        AssertJson("1", Read(arg)["key"]);
    }

    [Theory]
    [InlineData("--setting-str:key=1")]
    [InlineData("--SETTING-STR:key=1")]
    [InlineData("--Setting-Str:key=1")]
    public void TextSettingPrefix_IsCaseInsensitive(string arg)
    {
        AssertText("1", Read(arg)["key"]);
    }

    [Fact]
    public void Keys_AreCaseSensitive()
    {
        var values = Read("--setting:Key=1", "--setting:key=2");

        Assert.Equal(2, values.Count);
        AssertJson("1", values["Key"]);
        AssertJson("2", values["key"]);
        Assert.False(values.ContainsKey("KEY"));
    }

    [Fact]
    public void Keys_AreTakenAsTheyAre()
    {
        var values = Read("--setting:ui.theme=dark", "--setting:Logging:LogLevel=1", "--setting: padded =1");

        AssertText("dark", values["ui.theme"]);
        AssertJson("1", values["Logging:LogLevel"]);
        AssertJson("1", values[" padded "]);
    }

    [Fact]
    public void ArgsAroundOptions_AreKept()
    {
        var values = Read("first", "--setting:a=1", "--other", "--setting-str:b", "2", "last");

        Assert.Equal(["a", "b"], values.Keys.Order());
        AssertJson("1", values["a"]);
        AssertText("2", values["b"]);
    }

    [Fact]
    public void Value_AfterEqualsSign()
    {
        AssertJson("5", Read("--setting:key=5")["key"]);
    }

    [Fact]
    public void Value_AsNextArg()
    {
        AssertJson("5", Read("--setting:key", "5")["key"]);
        AssertText("5", Read("--setting-str:key", "5")["key"]);
    }

    [Fact]
    public void Value_SplitsAtFirstEqualsSign()
    {
        AssertText("a=b=c", Read("--setting:key=a=b=c")["key"]);
        AssertText("x=1", Read("--setting-str:key=x=1")["key"]);
    }

    [Fact]
    public void NextArgValue_MayContainEqualsSign()
    {
        AssertText("a=b", Read("--setting:key", "a=b")["key"]);
    }

    [Fact]
    public void NextArgValue_IsTakenEvenIfItLooksLikeAnOption()
    {
        var values = Read("--setting:key", "--setting:other=1");

        Assert.Single(values);
        AssertText("--setting:other=1", values["key"]);
    }

    [Fact]
    public void EmptyValue_IsEmptyText()
    {
        AssertText("", Read("--setting:key=")["key"]);
        AssertText("", Read("--setting-str:key=")["key"]);
        AssertText("", Read("--setting:key", "")["key"]);
    }

    [Fact]
    public void Values_WithSpaces_AreKept()
    {
        AssertText("a b", Read("--setting:key", "a b")["key"]);
        AssertText(" padded ", Read("--setting-str:key= padded ")["key"]);
    }

    [Fact]
    public void LastValue_Wins()
    {
        var values = Read("--setting:key=1", "--setting-str:key=2", "--setting:key=3");

        AssertJson("3", values["key"]);
    }

    [Fact]
    public void LastValue_Wins_AcrossPrefixes()
    {
        AssertText("1", Read("--setting:key=1", "--setting-str:key=1")["key"]);
        AssertJson("1", Read("--setting-str:key=1", "--setting:key=1")["key"]);
    }

    [Theory]
    [InlineData("5", "5")]
    [InlineData("-1.5", "-1.5")]
    [InlineData("1e3", "1e3")]
    [InlineData(" 5 ", "5")]
    [InlineData("true", "true")]
    [InlineData("false", "false")]
    [InlineData("\"quoted\"", "\"quoted\"")]
    [InlineData("\"123\"", "\"123\"")]
    [InlineData("[1,2]", "[1,2]")]
    [InlineData("{\"a\":1,\"b\":[true]}", "{\"a\":1,\"b\":[true]}")]
    public void Setting_ReadsValidJson(string value, string expectedJson)
    {
        AssertJson(expectedJson, Read($"--setting:key={value}")["key"]);
    }

    [Fact]
    public void Setting_Null_IsStoredAsNull()
    {
        var values = Read("--setting:key=null");

        Assert.True(values.ContainsKey("key"));
        Assert.Null(values["key"]);
    }

    [Theory]
    [InlineData("dark")]
    [InlineData("True")]
    [InlineData("NULL")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("123abc")]
    [InlineData("1,5")]
    [InlineData("[1,")]
    [InlineData("{a:1}")]
    [InlineData("'single'")]
    [InlineData("C:\\path\\file.txt")]
    [InlineData("http://example.com/?a=1")]
    [InlineData(" ")]
    public void Setting_ReadsInvalidJsonAsText(string value)
    {
        AssertText(value, Read($"--setting:key={value}")["key"]);
    }

    [Theory]
    [InlineData("123")]
    [InlineData("true")]
    [InlineData("null")]
    [InlineData("[1,2]")]
    [InlineData("{\"a\":1}")]
    [InlineData("\"quoted\"")]
    [InlineData("dark")]
    public void TextSetting_KeepsValueAsText(string value)
    {
        AssertText(value, Read($"--setting-str:key={value}")["key"]);
    }

    [Fact]
    public void TextSetting_IsNotTakenForSetting()
    {
        // "--setting-str:" does not start with "--setting:", so the key is not "-str:key"
        var values = Read("--setting-str:key=1");

        Assert.Equal(["key"], values.Keys);
    }

    [Theory]
    [InlineData("--setting:=1", "--setting:")]
    [InlineData("--setting-str:=1", "--setting-str:")]
    [InlineData("--setting: =1", "--setting:")]
    [InlineData("--setting:\t=1", "--setting:")]
    [InlineData("--setting:", "--setting:")]
    [InlineData("--setting-str:", "--setting-str:")]
    public void MissingKey_IsReported(string arg, string prefix)
    {
        var values = SettingsCliUtils.ReadValues([arg], out var errors);

        Assert.Empty(values);
        var error = Assert.Single(errors);
        Assert.StartsWith(arg, error);
        Assert.Contains($"needs a key after {prefix}", error);
    }

    [Fact]
    public void MissingKey_DoesNotTakeNextArg()
    {
        var values = SettingsCliUtils.ReadValues(["--setting:", "--setting:key=1"], out var errors);

        Assert.Single(errors);
        AssertJson("1", values["key"]);
    }

    [Theory]
    [InlineData("--setting:key")]
    [InlineData("--setting-str:key")]
    public void MissingValue_AtEnd_IsReported(string arg)
    {
        var values = SettingsCliUtils.ReadValues(["--setting:other=1", arg], out var errors);

        Assert.Equal(["other"], values.Keys);
        var error = Assert.Single(errors);
        Assert.Equal($"{arg} needs a value, eg. {arg}=value", error);
    }

    [Fact]
    public void Errors_DoNotStopReading()
    {
        var values = SettingsCliUtils.ReadValues(["--setting:=x", "--setting:a=1", "--setting-str:=y", "--setting-str:b=2", "--setting:c"], out var errors);

        Assert.Equal(3, errors.Count);
        Assert.Equal(["a", "b"], values.Keys.Order());
    }

    [Fact]
    public void ErrorsList_IsEmptyWhenAllOptionsAreValid()
    {
        SettingsCliUtils.ReadValues(["--setting:a=1"], out var errors);

        Assert.NotNull(errors);
        Assert.Empty(errors);
    }

    [Fact]
    public void Result_ComparesKeysOrdinally()
    {
        var values = Read("--setting:key=1");

        Assert.Same(StringComparer.Ordinal, values.Comparer);
    }

    [Fact]
    public void Result_CanBeStoredInLayer()
    {
        var layer = new SettingsLayerStore("HostRuntime");

        foreach (var (key, rawValue) in Read("--setting:a=1", "--setting:b=null", "--setting-str:c=x", "--setting:d={\"e\":[1]}"))
            layer.SetSettingValueRaw(key, rawValue);

        Assert.Equal(1, layer.GetOrDefaultSettingValue("a", 0));
        Assert.True(layer.TryGetSettingValueRaw("b", out var b));
        Assert.Null(b);
        Assert.Equal("x", layer.GetOrDefaultSettingValue("c", ""));
        Assert.True(layer.TryGetSettingValueRaw("d", out var d));
        AssertJson("{\"e\":[1]}", d);
    }

    [Fact]
    public void ParseValue_ReadsJsonOrText()
    {
        AssertJson("5", SettingsCliUtils.ParseValue("5"));
        AssertJson("[1]", SettingsCliUtils.ParseValue("[1]"));
        Assert.Null(SettingsCliUtils.ParseValue("null"));
        AssertText("dark", SettingsCliUtils.ParseValue("dark"));
        AssertText("", SettingsCliUtils.ParseValue(""));
    }

    [Fact]
    public void ParseValue_ReturnsNodeWithoutParent()
    {
        Assert.Null(SettingsCliUtils.ParseValue("[1]")!.Parent);
        Assert.Null(SettingsCliUtils.ParseValue("text")!.Parent);
    }

    [Fact]
    public void DefaultSetup_FillsHostLaunchLayer()
    {
        var stack = DefaultSettingLayerSetup.CreateStack(["--setting:a=1", "--setting-str:b=2", "unrelated"], out var errors);

        Assert.Empty(errors);
        Assert.True(stack.TryGetWritableLayer(DefaultSettingLayerNames.HostLaunch, out var hostLaunch));
        Assert.Equal(1, hostLaunch.GetOrDefaultSettingValue("a", 0));
        Assert.Equal("2", hostLaunch.GetOrDefaultSettingValue("b", ""));
        foreach (var layer in stack.ReadableLayers.Where(layer => layer.LayerName != DefaultSettingLayerNames.HostLaunch))
            Assert.False(layer.TryGetSettingValueRaw("a", out _), layer.LayerName);
    }

    [Fact]
    public void DefaultSetup_HostLaunchOverridesLowerLayers()
    {
        var stack = DefaultSettingLayerSetup.CreateStack(["--setting:key=null", "--setting-str:text=cli"], out _);
        stack.SetSettingValueOnLayer(DefaultSettingLayerNames.EngineSystem, "key", 1);
        stack.SetSettingValueOnLayer(DefaultSettingLayerNames.HostUser, "text", "user");

        Assert.False(stack.TryGetSettingValue<int>("key", out _));
        Assert.Equal("cli", stack.GetOrDefaultSettingValue("text", ""));
    }

    [Fact]
    public void DefaultSetup_HostRuntimeOverridesHostLaunch()
    {
        var stack = DefaultSettingLayerSetup.CreateStack(["--setting:key=1"], out _);

        stack.SetSettingValueOnLayer(DefaultSettingLayerNames.HostRuntime, "key", 2);

        Assert.Equal(2, stack.GetOrDefaultSettingValue("key", 0));
        Assert.Equal([DefaultSettingLayerNames.HostLaunch, DefaultSettingLayerNames.HostRuntime],
            stack.Resolve("key").Layers.Select(entry => entry.Layer.LayerName));

        stack.RemoveSettingValueOnLayer(DefaultSettingLayerNames.HostRuntime, "key");

        Assert.Equal(1, stack.GetOrDefaultSettingValue("key", 0));
    }

    [Fact]
    public void DefaultSetup_ReportsSkippedOptions()
    {
        var stack = DefaultSettingLayerSetup.CreateStack(["--setting:=1", "--setting:ok=1"], out var errors);

        Assert.Single(errors);
        Assert.Equal(1, stack.GetOrDefaultSettingValue("ok", 0));
    }

    [Fact]
    public void DefaultSetup_AcceptsAnyList()
    {
        var stack = DefaultSettingLayerSetup.CreateStack(new List<string> { "--setting:a=1" }, out _);

        Assert.Equal(1, stack.GetOrDefaultSettingValue("a", 0));
    }
}