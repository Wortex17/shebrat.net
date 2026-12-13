namespace Shebrat.Core.Settings;

public interface IShebratSettingsService : IPersistableSettings
{
    SettingsLayerStack GetSettingsLayerStack();

    /// <summary>
    /// Declares the settings that exist, set or not; the same registry the stack resolves with
    /// </summary>
    ISettingsRegistry Registry { get; }

    /// <inheritdoc cref="SettingsLayerStack.GetPersistableLayers"/>
    List<IPersistableSettingsLayer> GetPersistableLayers();
}