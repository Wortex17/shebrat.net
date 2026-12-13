using System.Diagnostics.CodeAnalysis;
using System.IO.Abstractions.TestingHelpers;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Shebrat.Core.Settings;
using Shebrat.Core.Settings.Defaults;
using Shebrat.Core.Settings.Persistence;

namespace Shebrat.Core.Tests.Settings;

public class SettingsLayerReadOnlyTests
{
    private sealed class NoSettingsPersistorService : ISettingsPersistorService
    {
        public bool TryCreatePersistor(string layerName, [NotNullWhen(true)] out ISettingsPersistor? persistor)
        {
            persistor = null;
            return false;
        }
    }

    private static SettingsLayerStore CreateReadOnlyLayer()
    {
        var layer = new SettingsLayerStore("Layer");
        layer.SetSettingValue("key", 1);
        layer.IsReadOnly = true;
        return layer;
    }

    [Fact]
    public void Layer_IsNotReadOnly_ByDefault()
    {
        Assert.False(new SettingsLayerStore("Layer").IsReadOnly);
    }

    [Fact]
    public void ReadOnlyLayer_DeniesWrites()
    {
        var layer = CreateReadOnlyLayer();

        var exception = Assert.Throws<InvalidOperationException>(() => layer.SetSettingValue("key", 2));
        Assert.Contains("read-only", exception.Message);
        Assert.Throws<InvalidOperationException>(() => layer.SetSettingValue("new", 2));
        Assert.Throws<InvalidOperationException>(() => layer.SetSettingValueRaw("key", JsonValue.Create(2)));
        Assert.Throws<InvalidOperationException>(() => layer.RemoveSettingValue("key"));

        List<string> keys = [];
        layer.FindReadableSettingsKeys(keys);
        Assert.Equal(["key"], keys);
        Assert.Equal(1, layer.GetOrDefaultSettingValue("key", 0));
    }

    [Fact]
    public void ReadOnlyLayer_DeniesRemovingMissingKey()
    {
        Assert.Throws<InvalidOperationException>(() => CreateReadOnlyLayer().RemoveSettingValue("missing"));
    }

    [Fact]
    public void ReadOnlyLayer_CanBeTurnedOff()
    {
        var layer = CreateReadOnlyLayer();

        layer.IsReadOnly = false;
        layer.SetSettingValue("key", 2);

        Assert.Equal(2, layer.GetOrDefaultSettingValue("key", 0));
    }

    [Fact]
    public async Task ReadOnlyLayer_IsStillPersistable()
    {
        var fileSystem = new MockFileSystem();
        var path = fileSystem.Path.Combine(fileSystem.Path.GetTempPath(), "read-only-tests", "layer.json");
        var layer = new SettingsLayerStore("Layer", new JsonFileSettingsPersistor(fileSystem, path));
        layer.SetSettingValue("key", 1);
        layer.IsReadOnly = true;

        Assert.True(layer.IsPersistable);
        await layer.SaveAsync(TestContext.Current.CancellationToken);

        Assert.True(fileSystem.File.Exists(path));
    }

    [Fact]
    public void Stack_WritingToReadOnlyLayer_Throws()
    {
        var readOnly = CreateReadOnlyLayer();
        var stack = new SettingsLayerStack([readOnly], readOnly.LayerName);

        Assert.Throws<InvalidOperationException>(() => stack.SetSettingValue("key", 2));
        Assert.Throws<InvalidOperationException>(() => stack.SetSettingValueOnLayer(readOnly.LayerName, "key", 2));
        Assert.Throws<InvalidOperationException>(() => stack.RemoveSettingValue("key"));
        Assert.Equal(1, stack.GetOrDefaultSettingValue("key", 0));
    }

    [Fact]
    public void Stack_KeepsReadOnlyLayerAmongWritableLayers()
    {
        var readOnly = CreateReadOnlyLayer();
        var stack = new SettingsLayerStack([readOnly]);

        Assert.True(stack.TryGetWritableLayer(readOnly.LayerName, out var layer));
        Assert.True(layer.IsReadOnly);
    }

    [Fact]
    public void Stack_WithoutDefaultLayer_IsReadOnly()
    {
        Assert.True(new SettingsLayerStack([new SettingsLayerStore("Layer")]).IsReadOnly);
    }

    [Fact]
    public void Stack_WithWritableDefaultLayer_IsNotReadOnly()
    {
        Assert.False(new SettingsLayerStack([new SettingsLayerStore("Layer")], "Layer").IsReadOnly);
    }

    [Fact]
    public void Stack_IsReadOnly_FollowsDefaultLayer()
    {
        var defaultLayer = new SettingsLayerStore("Default");
        var stack = new SettingsLayerStack([new SettingsLayerStore("Other") { IsReadOnly = true }, defaultLayer], defaultLayer.LayerName);
        Assert.False(stack.IsReadOnly);

        defaultLayer.IsReadOnly = true;
        Assert.True(stack.IsReadOnly);

        defaultLayer.IsReadOnly = false;
        Assert.False(stack.IsReadOnly);
    }

    [Fact]
    public void Stack_ReadOnly_StillWritesToNamedWritableLayers()
    {
        var other = new SettingsLayerStore("Other");
        var stack = new SettingsLayerStack([other, new SettingsLayerStore("Default") { IsReadOnly = true }], "Default");

        Assert.True(stack.IsReadOnly);
        stack.SetSettingValueOnLayer(other.LayerName, "key", 1);

        Assert.Equal(1, other.GetOrDefaultSettingValue("key", 0));
    }

    [Fact]
    public void Service_IsReadOnly_FollowsStack()
    {
        using var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<ISettingsPersistorService, NoSettingsPersistorService>()
            .AddShebratSettingsSetup([])
            .BuildServiceProvider();
        var settings = services.GetRequiredService<IShebratSettingsService>();
        var defaultLayer = Assert.IsType<SettingsLayerStore>(settings.GetSettingsLayerStack().DefaultWritableLayer);
        Assert.False(settings.IsReadOnly);

        defaultLayer.IsReadOnly = true;

        Assert.True(settings.IsReadOnly);
        Assert.Throws<InvalidOperationException>(() => settings.SetSettingValue("key", 1));
    }

    [Fact]
    public void DefaultSetup_LocksHostLaunchAfterReadingArgs()
    {
        var stack = DefaultSettingLayerSetup.CreateStack(["--setting:a=1"], out _);

        Assert.True(stack.TryGetWritableLayer(DefaultSettingLayerNames.HostLaunch, out var hostLaunch));
        Assert.True(hostLaunch.IsReadOnly);
        Assert.Equal(1, hostLaunch.GetOrDefaultSettingValue("a", 0));
        Assert.Throws<InvalidOperationException>(() => stack.SetSettingValueOnLayer(DefaultSettingLayerNames.HostLaunch, "a", 2));
    }

    [Fact]
    public void DefaultSetup_LocksHostLaunchWithoutArgs()
    {
        var stack = DefaultSettingLayerSetup.CreateStack([], out _);

        Assert.True(stack.TryGetWritableLayer(DefaultSettingLayerNames.HostLaunch, out var hostLaunch));
        Assert.True(hostLaunch.IsReadOnly);
    }

    [Fact]
    public void DefaultSetup_LeavesOtherLayersWritable()
    {
        var stack = DefaultSettingLayerSetup.CreateStack([], out _);

        Assert.Equal([DefaultSettingLayerNames.HostDefault, DefaultSettingLayerNames.HostPackage, DefaultSettingLayerNames.HostLaunch],
            stack.WritableLayers.Where(layer => layer.IsReadOnly).Select(layer => layer.LayerName));
        stack.SetSettingValue("a", 1);
        Assert.Equal(1, stack.GetOrDefaultSettingValue("a", 0));
    }
}