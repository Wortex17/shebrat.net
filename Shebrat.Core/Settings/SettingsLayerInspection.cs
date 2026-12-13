namespace Shebrat.Core.Settings;

public static class SettingsLayerInspection
{
    /// <summary>
    /// Inspects how each layer can be written and stored, eg. to show it to people.
    /// The flags may change later, so the result is a snapshot.
    /// </summary>
    /// <param name="layers">The layers in the order to list them, eg. <see cref="IReadableSettingsLayerStack.ReadableLayers"/></param>
    public static List<SettingsLayerInfo> Inspect(IEnumerable<IReadableSettingsLayer> layers)
    {
        ArgumentNullException.ThrowIfNull(layers);
        return [.. layers.Select(Inspect)];
    }

    public static SettingsLayerInfo Inspect(IReadableSettingsLayer layer)
    {
        ArgumentNullException.ThrowIfNull(layer);
        var persistableLayer = layer as IPersistableSettingsLayer;
        var persistor = persistableLayer?.Persistor;
        return new SettingsLayerInfo(
            layer.LayerName,
            layer is IWritableSettingsLayer,
            layer is IWritableSettingsLayer { IsReadOnly: true },
            persistableLayer?.IsPersistable ?? false,
            persistableLayer?.IsMemoryOnly ?? false,
            persistor?.Location,
            persistor?.IsReadOnly ?? false);
    }
}