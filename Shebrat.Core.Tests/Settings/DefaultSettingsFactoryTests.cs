using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Shebrat.Core.Settings;
using Shebrat.Core.Settings.Defaults;
using Shebrat.Core.Settings.Persistence;

namespace Shebrat.Core.Tests.Settings;

public class DefaultSettingsFactoryTests
{
    private sealed class NoSettingsPersistorService : ISettingsPersistorService
    {
        public bool TryCreatePersistor(string layerName, [NotNullWhen(true)] out ISettingsPersistor? persistor)
        {
            persistor = null;
            return false;
        }
    }

    private sealed class CallLog
    {
        public List<string> Calls { get; } = [];
    }

    private sealed class FirstFactory(CallLog log) : IDefaultSettingsFactory, IDisposable
    {
        public void SetupDefaultSettings(IWritableSettingsLayer layer)
        {
            log.Calls.Add($"First:{layer.LayerName}");
            layer.SetSettingValue("first", 1);
            layer.SetSettingValue("shared", "first");
        }

        public void Dispose()
        {
            log.Calls.Add("First:Disposed");
        }
    }

    private sealed class SecondFactory(CallLog log) : IDefaultSettingsFactory
    {
        public void SetupDefaultSettings(IWritableSettingsLayer layer)
        {
            log.Calls.Add($"Second:{layer.LayerName}");
            layer.SetSettingValue("shared", "second");
        }
    }

    private sealed class ScopedDependency;

    private sealed class ScopedFactory(ScopedDependency dependency, CallLog log) : IDefaultSettingsFactory
    {
        public void SetupDefaultSettings(IWritableSettingsLayer layer)
        {
            log.Calls.Add($"Scoped:{dependency.GetHashCode()}");
        }
    }

    private sealed class InlineFactory(Action<IWritableSettingsLayer> setup) : IDefaultSettingsFactory
    {
        public void SetupDefaultSettings(IWritableSettingsLayer layer)
        {
            setup(layer);
        }
    }

    private static ServiceProvider BuildServices()
    {
        return new ServiceCollection()
            .AddLogging()
            .AddSingleton<CallLog>()
            .AddSingleton<ISettingsPersistorService, NoSettingsPersistorService>()
            .AddShebratSettingsSetup([])
            .BuildServiceProvider();
    }

    [Fact]
    public void DefaultSetup_FactorySetsUpHostDefault_ThenLocksIt()
    {
        string? layerName = null;
        var factory = new InlineFactory(layer =>
        {
            layerName = layer.LayerName;
            Assert.False(layer.IsReadOnly);
            layer.SetSettingValue("key", 1);
        });

        var stack = DefaultSettingLayerSetup.CreateStack([], null, factory, null, out _, out _);

        Assert.Equal(DefaultSettingLayerNames.HostDefault, layerName);
        Assert.Equal(1, stack.GetOrDefaultSettingValue("key", 0));
        Assert.True(stack.TryGetWritableLayer(DefaultSettingLayerNames.HostDefault, out var hostDefault));
        Assert.True(hostDefault.IsReadOnly);
        Assert.Throws<InvalidOperationException>(() => hostDefault.SetSettingValue("key", 2));
    }

    [Fact]
    public void DefaultSetup_WithoutFactory_LocksEmptyHostDefault()
    {
        var stack = DefaultSettingLayerSetup.CreateStack([], out _);

        Assert.True(stack.TryGetWritableLayer(DefaultSettingLayerNames.HostDefault, out var hostDefault));
        Assert.True(hostDefault.IsReadOnly);
        var keys = new List<string>();
        hostDefault.FindReadableSettingsKeys(keys);
        Assert.Empty(keys);
    }

    [Fact]
    public void DefaultSetup_LaterLayersOverrideDefaults()
    {
        var factory = new InlineFactory(layer => layer.SetSettingValue("key", 1));

        var stack = DefaultSettingLayerSetup.CreateStack(["--setting:key=2"], null, factory, null, out _, out _);

        Assert.Equal(2, stack.GetOrDefaultSettingValue("key", 0));
    }

    [Fact]
    public void FactoryService_Register_ReturnsFalseForRegisteredFactory()
    {
        var service = new ShebratDefaultSettingsFactoryService();

        Assert.True(service.RegisterDefaultSettingsFactory<FirstFactory>());
        Assert.False(service.RegisterDefaultSettingsFactory<FirstFactory>());
        Assert.True(service.RegisterDefaultSettingsFactory<SecondFactory>());
    }

    [Fact]
    public void FactoryService_CreatesFactoriesWithServices_InRegistrationOrder_AndDisposesThem()
    {
        var log = new CallLog();
        using var services = new ServiceCollection().AddSingleton(log).BuildServiceProvider();
        var service = new ShebratDefaultSettingsFactoryService();
        service.RegisterDefaultSettingsFactory<FirstFactory>();
        service.RegisterDefaultSettingsFactory<SecondFactory>();
        var layer = new SettingsLayerStore("Defaults");

        service.SetupDefaultSettings(services, layer);

        Assert.Equal(["First:Defaults", "First:Disposed", "Second:Defaults"], log.Calls);
        Assert.Equal(1, layer.GetOrDefaultSettingValue("first", 0));
        Assert.Equal("second", layer.GetOrDefaultSettingValue("shared", ""));
    }

    [Fact]
    public void FactoryService_WithoutFactories_LeavesLayerEmpty()
    {
        using var services = new ServiceCollection().BuildServiceProvider();
        var layer = new SettingsLayerStore("Defaults");

        new ShebratDefaultSettingsFactoryService().SetupDefaultSettings(services, layer);

        var keys = new List<string>();
        layer.FindReadableSettingsKeys(keys);
        Assert.Empty(keys);
    }

    [Fact]
    public void FactoryService_Register_AfterSetup_Throws()
    {
        using var services = new ServiceCollection().BuildServiceProvider();
        var service = new ShebratDefaultSettingsFactoryService();
        service.SetupDefaultSettings(services, new SettingsLayerStore("Defaults"));

        Assert.Throws<InvalidOperationException>(() => service.RegisterDefaultSettingsFactory<FirstFactory>());
    }

    [Fact]
    public void RegisteredFactory_WithoutFactoryService_SetsUpNothing()
    {
        using var services = new ServiceCollection().BuildServiceProvider();
        var layer = new SettingsLayerStore("Defaults");

        new RegisteredDefaultSettingsFactory(services).SetupDefaultSettings(layer);

        var keys = new List<string>();
        layer.FindReadableSettingsKeys(keys);
        Assert.Empty(keys);
    }

    [Fact]
    public void Service_SetsUpDefaults_FromRegisteredFactories()
    {
        using var services = BuildServices();
        services.GetRequiredService<IShebratDefaultSettingsFactoryService>().RegisterDefaultSettingsFactory<FirstFactory>();

        var settings = services.GetRequiredService<IShebratSettingsService>();

        Assert.Equal(1, settings.GetOrDefaultSettingValue("first", 0));
        Assert.True(settings.GetSettingsLayerStack().TryGetWritableLayer(DefaultSettingLayerNames.HostDefault, out var hostDefault));
        Assert.True(hostDefault.IsReadOnly);
        Assert.Equal(1, hostDefault.GetOrDefaultSettingValue("first", 0));
    }

    [Fact]
    public void Service_CreatesFactoriesInSetupScope()
    {
        using var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<CallLog>()
            .AddScoped<ScopedDependency>()
            .AddSingleton<ISettingsPersistorService, NoSettingsPersistorService>()
            .AddShebratSettingsSetup([])
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        services.GetRequiredService<IShebratDefaultSettingsFactoryService>().RegisterDefaultSettingsFactory<ScopedFactory>();

        _ = services.GetRequiredService<IShebratSettingsService>();

        Assert.StartsWith("Scoped:", Assert.Single(services.GetRequiredService<CallLog>().Calls));
    }

    [Fact]
    public void Service_Register_AfterSettingsAreSetUp_Throws()
    {
        using var services = BuildServices();
        _ = services.GetRequiredService<IShebratSettingsService>();

        Assert.Throws<InvalidOperationException>(() =>
            services.GetRequiredService<IShebratDefaultSettingsFactoryService>().RegisterDefaultSettingsFactory<FirstFactory>());
    }
}