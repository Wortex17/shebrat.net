namespace Shebrat.Core.Settings;

public interface IShebratSettingsService : IPersistableSettings
{
    SettingsLayerStack GetSettingsLayerStack();

    /// <inheritdoc cref="SettingsLayerStack.GetPersistableLayers"/>
    List<IPersistableSettingsLayer> GetPersistableLayers();
}