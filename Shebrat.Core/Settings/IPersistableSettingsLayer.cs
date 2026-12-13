using Shebrat.Core.Settings.Persistence;

namespace Shebrat.Core.Settings;

public interface IPersistableSettingsLayer : IPersistableSettings, IWritableSettingsLayer
{
    /// <summary>
    /// Whether the layer keeps its settings in memory only, so it is not persistable even with a persistor.
    /// The stored settings are still loaded on creation.
    /// </summary>
    bool IsMemoryOnly { get; }

    /// <summary>
    /// Stores the layer; without one, the layer is not persistable
    /// </summary>
    ISettingsPersistor? Persistor { get; }
}