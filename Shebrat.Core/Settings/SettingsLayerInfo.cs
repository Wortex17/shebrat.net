namespace Shebrat.Core.Settings;

/// <summary>
/// How a layer can be written and stored, as inspected by <see cref="SettingsLayerInspection.Inspect(IReadableSettingsLayer)"/>
/// </summary>
/// <param name="IsReadOnly">See <see cref="IWritableSettings.IsReadOnly"/>; false for layers that are not writable</param>
/// <param name="IsMemoryOnly">See <see cref="IPersistableSettingsLayer.IsMemoryOnly"/>; false for layers that are not persistable</param>
/// <param name="PersistorLocation">Where the persistor stores the layer, eg. a file path; null without a persistor</param>
/// <param name="IsPersistorReadOnly">See <see cref="Persistence.ISettingsPersistor.IsReadOnly"/>; false without a persistor</param>
public readonly record struct SettingsLayerInfo(
    string LayerName,
    bool IsWritable,
    bool IsReadOnly,
    bool IsPersistable,
    bool IsMemoryOnly,
    string? PersistorLocation,
    bool IsPersistorReadOnly);