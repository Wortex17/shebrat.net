using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Shebrat.Core.Settings;
using Shebrat.Core.Settings.Defaults;
using Shebrat.Core.Settings.Persistence;

namespace Shebrat.Core.Tests.Settings;

public class SettingsRegistryTests
{
    private sealed class NoSettingsPersistorService : ISettingsPersistorService
    {
        public bool TryCreatePersistor(string layerName, [NotNullWhen(true)] out ISettingsPersistor? persistor)
        {
            persistor = null;
            return false;
        }
    }

    private sealed class CountingRegistryFactoryService : IShebratSettingsRegistryFactoryService
    {
        public int CreatedCount { get; private set; }

        public ISettingsRegistry CreateRegistry()
        {
            CreatedCount++;
            return new SettingsRegistry();
        }
    }

    private static ServiceCollection CreateServices()
    {
        var services = new ServiceCollection();
        services.AddLogging()
            .AddSingleton<ISettingsPersistorService, NoSettingsPersistorService>();
        return services;
    }

    private static SettingsLayerStack CreateStack(ISettingsRegistry? registry)
    {
        var layer = new SettingsLayerStore("Layer");
        layer.SetSettingValue("set", 1);
        return new SettingsLayerStack([layer], "Layer", registry);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Declaration_RejectsInvalidKey(string key)
    {
        Assert.Throws<ArgumentException>(() => new SettingDeclaration(key));
    }

    [Fact]
    public void Declaration_KeepsKeyAndDescription()
    {
        var declaration = new SettingDeclaration("key", "What it is for");

        Assert.Equal("key", declaration.Key);
        Assert.Equal("What it is for", declaration.Description);
        Assert.Null(new SettingDeclaration("key").Description);
    }

    [Fact]
    public void Registry_Declare_MakesKeyDeclared()
    {
        var registry = new SettingsRegistry();
        Assert.False(registry.IsDeclared("key"));

        var declaration = registry.Declare("key", "What it is for");

        Assert.True(registry.IsDeclared("key"));
        Assert.True(registry.TryGetDeclaration("key", out var found));
        Assert.Same(declaration, found);
    }

    [Fact]
    public void Registry_TryGetDeclaration_UnknownKey_ReturnsFalse()
    {
        Assert.False(new SettingsRegistry().TryGetDeclaration("key", out var declaration));
        Assert.Null(declaration);
    }

    [Fact]
    public void Registry_DeclareTwice_ThrowsAndKeepsFirst()
    {
        var registry = new SettingsRegistry();
        var first = registry.Declare("key", "First");

        Assert.Throws<InvalidOperationException>(() => registry.Declare("key", "Second"));

        Assert.True(registry.TryGetDeclaration("key", out var found));
        Assert.Same(first, found);
    }

    [Fact]
    public void Registry_TryDeclare_DeclaresOnlyOnce()
    {
        var registry = new SettingsRegistry();

        Assert.True(registry.TryDeclare("key", "First"));
        Assert.False(registry.TryDeclare("key", "Second"));

        Assert.True(registry.TryGetDeclaration("key", out var declaration));
        Assert.Equal("First", declaration.Description);
    }

    [Fact]
    public void Registry_ComparesKeysOrdinally()
    {
        var registry = new SettingsRegistry();
        registry.Declare("Key");

        Assert.False(registry.IsDeclared("key"));
        registry.Declare("key");
        Assert.Equal(2, registry.GetDeclarations().Count);
    }

    [Fact]
    public void Registry_GetDeclarations_IsSortedSnapshot()
    {
        var registry = new SettingsRegistry();
        registry.Declare("b");
        registry.Declare("a");

        var declarations = registry.GetDeclarations();
        registry.Declare("c");

        Assert.Equal(["a", "b"], declarations.Select(declaration => declaration.Key));
    }

    [Fact]
    public void FactoryService_CreatesNewEmptyRegistry()
    {
        var service = new ShebratSettingsRegistryFactoryService();

        var registry = service.CreateRegistry();

        Assert.IsType<SettingsRegistry>(registry);
        Assert.Empty(registry.GetDeclarations());
        Assert.NotSame(registry, service.CreateRegistry());
    }

    [Fact]
    public void Resolve_DeclaredSetting_HasDeclaration()
    {
        var registry = new SettingsRegistry();
        var declaration = registry.Declare("set", "Set and declared");

        var resolved = CreateStack(registry).Resolve("set");

        Assert.True(resolved.IsDeclared);
        Assert.Same(declaration, resolved.Declaration);
        Assert.True(resolved.TryGetValue<int>(out var value));
        Assert.Equal(1, value);
    }

    [Fact]
    public void Resolve_DeclaredButUnsetSetting_IsDeclaredWithoutValue()
    {
        var registry = new SettingsRegistry();
        registry.Declare("unset");

        var resolved = CreateStack(registry).Resolve("unset");

        Assert.True(resolved.IsDeclared);
        Assert.Empty(resolved.Layers);
        Assert.False(resolved.TryGetValueRaw(out _));
    }

    [Fact]
    public void Resolve_UndeclaredSetting_IsNotDeclared()
    {
        var resolved = CreateStack(new SettingsRegistry()).Resolve("set");

        Assert.False(resolved.IsDeclared);
        Assert.Null(resolved.Declaration);
    }

    [Fact]
    public void Resolve_WithoutRegistry_IsNotDeclared()
    {
        var stack = CreateStack(null);

        Assert.Null(stack.Registry);
        Assert.False(stack.Resolve("set").IsDeclared);
    }

    [Fact]
    public void Resolve_TakesDeclarationAtResolveTime()
    {
        var registry = new SettingsRegistry();
        var stack = CreateStack(registry);

        var before = stack.Resolve("set");
        registry.Declare("set");

        Assert.False(before.IsDeclared);
        Assert.True(stack.Resolve("set").IsDeclared);
    }

    [Fact]
    public void DefaultSetup_PassesRegistryToStack()
    {
        var registry = new SettingsRegistry();
        registry.Declare("key");

        var stack = DefaultSettingLayerSetup.CreateStack([], null, null, registry, out _, out _);

        Assert.Same(registry, stack.Registry);
        Assert.True(stack.Resolve("key").IsDeclared);
    }

    [Fact]
    public void Service_SharesRegistryWithStack()
    {
        using var services = CreateServices().AddShebratSettingsSetup([]).BuildServiceProvider();

        var settings = services.GetRequiredService<IShebratSettingsService>();
        settings.Registry.Declare("key", "Declared through the service");

        Assert.IsType<SettingsRegistry>(settings.Registry);
        Assert.Same(settings.Registry, settings.GetSettingsLayerStack().Registry);
        Assert.Equal("Declared through the service", settings.GetSettingsLayerStack().Resolve("key").Declaration?.Description);
    }

    [Fact]
    public void Service_CreatesRegistryWithRegisteredFactoryService()
    {
        var factoryService = new CountingRegistryFactoryService();
        using var services = CreateServices()
            .AddSingleton<IShebratSettingsRegistryFactoryService>(factoryService)
            .AddShebratSettingsSetup([])
            .BuildServiceProvider();

        var settings = services.GetRequiredService<IShebratSettingsService>();
        _ = settings.Registry;

        Assert.Equal(1, factoryService.CreatedCount);
    }
}