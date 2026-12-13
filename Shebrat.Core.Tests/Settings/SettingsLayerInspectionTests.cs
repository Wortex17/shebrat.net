using System.Diagnostics.CodeAnalysis;
using System.IO.Abstractions.TestingHelpers;
using System.Text.Json.Nodes;
using Shebrat.Core.Settings;
using Shebrat.Core.Settings.Persistence;

namespace Shebrat.Core.Tests.Settings;

public class SettingsLayerInspectionTests
{
    private sealed class ReadOnlyLayer(SettingsLayerStore inner) : IReadableSettingsLayer
    {
        public string LayerName => inner.LayerName;
        public bool TryGetSettingValue<T>(string key, [MaybeNullWhen(false)] out T value) => inner.TryGetSettingValue(key, out value);
        public bool TryGetSettingValueRaw(string key, out JsonNode? rawValue) => inner.TryGetSettingValueRaw(key, out rawValue);
        public void FindReadableSettingsKeys(ICollection<string> keys) => inner.FindReadableSettingsKeys(keys);
    }

    private readonly MockFileSystem _fileSystem = new();

    private string GetPath(string fileName)
    {
        return _fileSystem.Path.Combine(_fileSystem.Path.GetTempPath(), "inspection-tests", fileName);
    }

    private JsonFileSettingsPersistor CreatePersistor(string fileName = "layer.json", bool isReadOnly = false)
    {
        return new JsonFileSettingsPersistor(_fileSystem, GetPath(fileName), isReadOnly);
    }

    [Fact]
    public void Inspect_LayerWithoutPersistor()
    {
        var info = SettingsLayerInspection.Inspect(new SettingsLayerStore("Layer"));

        Assert.Equal(new SettingsLayerInfo("Layer", true, false, false, false, null, false), info);
    }

    [Fact]
    public void Inspect_LayerWithPersistor()
    {
        var info = SettingsLayerInspection.Inspect(new SettingsLayerStore("Layer", CreatePersistor()));

        Assert.Equal(new SettingsLayerInfo("Layer", true, false, true, false, GetPath("layer.json"), false), info);
    }

    [Fact]
    public void Inspect_MemoryOnlyLayer_StillShowsPersistor()
    {
        var info = SettingsLayerInspection.Inspect(new SettingsLayerStore("Layer", CreatePersistor()) { IsMemoryOnly = true });

        Assert.Equal(new SettingsLayerInfo("Layer", true, false, false, true, GetPath("layer.json"), false), info);
    }

    [Fact]
    public void Inspect_LayerWithReadOnlyFile()
    {
        var path = GetPath("layer.json");
        _fileSystem.AddFile(path, new MockFileData("{}") { Attributes = FileAttributes.ReadOnly });

        var info = SettingsLayerInspection.Inspect(new SettingsLayerStore("Layer", CreatePersistor()));

        Assert.Equal(new SettingsLayerInfo("Layer", true, false, false, false, path, true), info);
    }

    [Fact]
    public void Inspect_LayerWithPersistorMadeReadOnly()
    {
        var info = SettingsLayerInspection.Inspect(new SettingsLayerStore("Layer", CreatePersistor(isReadOnly: true)));

        Assert.Equal(new SettingsLayerInfo("Layer", true, false, false, false, GetPath("layer.json"), true), info);
    }

    [Fact]
    public void Inspect_ReadOnlyLayer_IsNeitherWritableNorPersistable()
    {
        var info = SettingsLayerInspection.Inspect(new ReadOnlyLayer(new SettingsLayerStore("Layer", CreatePersistor())));

        Assert.Equal(new SettingsLayerInfo("Layer", false, false, false, false, null, false), info);
    }

    [Fact]
    public void Inspect_LayerMarkedReadOnly()
    {
        var info = SettingsLayerInspection.Inspect(new SettingsLayerStore("Layer") { IsReadOnly = true });

        Assert.Equal(new SettingsLayerInfo("Layer", true, true, false, false, null, false), info);
    }

    [Fact]
    public void Inspect_Layers_KeepsTheirOrder()
    {
        var stack = new SettingsLayerStack([
            new SettingsLayerStore("Low"),
            new ReadOnlyLayer(new SettingsLayerStore("Middle")),
            new SettingsLayerStore("High", CreatePersistor()),
        ]);

        var infos = SettingsLayerInspection.Inspect(stack.ReadableLayers);

        Assert.Equal(["Low", "Middle", "High"], infos.Select(info => info.LayerName));
    }

    [Fact]
    public void Inspect_IsASnapshot()
    {
        var layer = new SettingsLayerStore("Layer", CreatePersistor());
        var info = SettingsLayerInspection.Inspect(layer);

        layer.IsMemoryOnly = true;

        Assert.False(info.IsMemoryOnly);
        Assert.True(info.IsPersistable);
        Assert.True(SettingsLayerInspection.Inspect(layer).IsMemoryOnly);
    }
}