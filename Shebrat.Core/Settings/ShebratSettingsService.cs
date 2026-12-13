using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Shebrat.Core.Settings;

public class ShebratSettingsService : IShebratSettingsService
{
    public ShebratSettingsService(IServiceProvider services, ILogger<ShebratSettingsService> logger)
    {
        logger.LogInformation("Performing Shebrat settings setup");
        Registry = services.GetRequiredService<IShebratSettingsRegistryFactoryService>().CreateRegistry();
        using (var serviceScope = services.CreateScope())
        {
            var setupService = serviceScope.ServiceProvider.GetRequiredService<IShebratSettingsSetupService>();
            _settingsLayerStack = setupService.CreateSettingsLayerStack(Registry);
        }
        logger.LogInformation("Shebrat settings setup complete");
    }
    
    public bool TryGetSettingValue<T>(string key, [MaybeNullWhen(false)] out T value)
    {
        return GetSettingsLayerStack().TryGetSettingValue(key, out value);
    }

    public bool TryGetSettingValueRaw(string key, out JsonNode? rawValue)
    {
        return GetSettingsLayerStack().TryGetSettingValueRaw(key, out rawValue);
    }

    public void FindReadableSettingsKeys(ICollection<string> keys)
    {
        GetSettingsLayerStack().FindReadableSettingsKeys(keys);
    }

    public void SetSettingValue<T>(string key, T value)
    {
        GetSettingsLayerStack().SetSettingValue(key, value);
    }

    public void SetSettingValueRaw(string key, JsonNode? rawValue)
    {
        GetSettingsLayerStack().SetSettingValueRaw(key, rawValue);
    }

    public bool RemoveSettingValue(string key)
    {
        return GetSettingsLayerStack().RemoveSettingValue(key);
    }

    /// <summary>
    /// Whether any writable layer of the stack is persistable
    /// </summary>
    public bool IsPersistable => GetSettingsLayerStack().IsPersistable;

    /// <inheritdoc cref="SettingsLayerStack.IsReadOnly"/>
    public bool IsReadOnly => GetSettingsLayerStack().IsReadOnly;

    /// <inheritdoc cref="SettingsLayerStack.SaveAsync"/>
    public Task SaveAsync(CancellationToken cancellationToken = default)
    {
        return GetSettingsLayerStack().SaveAsync(cancellationToken);
    }

    public List<IPersistableSettingsLayer> GetPersistableLayers()
    {
        return GetSettingsLayerStack().GetPersistableLayers();
    }

    public ISettingsRegistry Registry { get; }

    public SettingsLayerStack GetSettingsLayerStack()
    {
        return _settingsLayerStack;
    }

    private readonly SettingsLayerStack _settingsLayerStack;
}