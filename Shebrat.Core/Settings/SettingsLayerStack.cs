using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Nodes;

namespace Shebrat.Core.Settings;

/// <summary>
/// Resolves settings through multiple layers.
/// </summary>
public class SettingsLayerStack : IReadableSettingsLayerStack, IWritableSettingsLayerStack, IPersistableSettings, ISettingsResolver
{
    public IReadOnlyList<IReadableSettingsLayer> ReadableLayers { get; }
    public IReadOnlyList<IWritableSettingsLayer> WritableLayers { get; }
    public IWritableSettingsLayer? DefaultWritableLayer { get; }
    public ISettingsRegistry? Registry { get; }

    /// <summary>
    /// Whether any writable layer is persistable
    /// </summary>
    public bool IsPersistable => WritableLayers.OfType<IPersistableSettingsLayer>().Any(layer => layer.IsPersistable);

    /// <summary>
    /// Whether there is no <see cref="DefaultWritableLayer"/> or it is read-only.
    /// The methods naming a layer may still write to other layers.
    /// </summary>
    public bool IsReadOnly => DefaultWritableLayer?.IsReadOnly ?? true;

    /// <param name="layers">The layers by priority, lowest priority first</param>
    /// <param name="defaultWritableLayerName">
    /// The layer that <see cref="SetSettingValue{T}"/>, <see cref="SetSettingValueRaw"/> and <see cref="RemoveSettingValue"/> write to.
    /// Without one, only the methods naming a layer can write.
    /// </param>
    /// <param name="registry">Tells whether a resolved setting is declared</param>
    /// <exception cref="ArgumentException">The layer names are not unique, or there is no writable layer named <paramref name="defaultWritableLayerName"/></exception>
    public SettingsLayerStack(IEnumerable<IReadableSettingsLayer> layers, string? defaultWritableLayerName = null, ISettingsRegistry? registry = null)
    {
        Registry = registry;
        ReadableLayers = [.. layers];
        var duplicateNames = ReadableLayers.GroupBy(layer => layer.LayerName).Where(group => group.Count() > 1).Select(group => group.Key).ToList();
        if (duplicateNames.Count > 0)
            throw new ArgumentException($"Layer names must be unique: {string.Join(", ", duplicateNames)}", nameof(layers));
        
        WritableLayers = [.. ReadableLayers.OfType<IWritableSettingsLayer>()];

        if (defaultWritableLayerName is null)
            return;
        if (!TryGetWritableLayer(defaultWritableLayerName, out var defaultWritableLayer))
            throw new ArgumentException($"There is no writable settings layer named '{defaultWritableLayerName}' to write to by default", nameof(defaultWritableLayerName));
        DefaultWritableLayer = defaultWritableLayer;
    }

    public bool TryGetSettingValue<T>(string key, [MaybeNullWhen(false)] out T value)
    {
        if (TryFind(key, out var rawValue))
            return SettingsUtil.TryConvertRawToTyped(rawValue, key, out value);
        value = default;
        return false;
    }

    public bool TryGetSettingValueRaw(string key, out JsonNode? rawValue)
    {
        return TryFind(key, out rawValue);
    }

    public void FindReadableSettingsKeys(ICollection<string> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        // Every layer skips the keys already added, so the result holds each key once
        foreach (var layer in ReadableLayers)
            layer.FindReadableSettingsKeys(keys);
    }

    /// <inheritdoc />
    public Dictionary<string, List<IReadableSettingsLayer>> FindReadableSettingsKeyLayers()
    {
        var keyLayers = new Dictionary<string, List<IReadableSettingsLayer>>(StringComparer.Ordinal);
        var layerKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var layer in ReadableLayers)
        {
            layerKeys.Clear();
            layer.FindReadableSettingsKeys(layerKeys);
            foreach (var key in layerKeys)
            {
                if (!keyLayers.TryGetValue(key, out var layers))
                    keyLayers[key] = layers = [];
                layers.Add(layer);
            }
        }
        return keyLayers;
    }

    public IResolvedSetting Resolve(string key)
    {
        return SettingsUtil.ResolveSettingInStack(key, ReadableLayers, Registry);
    }
    
    /// <summary>
    /// Sets <paramref name="key"/> in the <see cref="DefaultWritableLayer"/>.
    /// A higher layer that defines the same key still hides the value from readers.
    /// </summary>
    /// <exception cref="InvalidOperationException">The stack has no <see cref="DefaultWritableLayer"/></exception>
    /// <exception cref="ArgumentException">The key is invalid, or the value cannot be stored</exception>
    public void SetSettingValue<T>(string key, T value)
    {
        GetRequiredDefaultWritableLayer().SetSettingValue(key, value);
    }

    /// <inheritdoc cref="SetSettingValue{T}"/>
    /// <remarks>Stores a copy; later changes of <paramref name="rawValue"/> do not change the setting.</remarks>
    public void SetSettingValueRaw(string key, JsonNode? rawValue)
    {
        GetRequiredDefaultWritableLayer().SetSettingValueRaw(key, rawValue);
    }

    /// <summary>
    /// Removes <paramref name="key"/> from the <see cref="DefaultWritableLayer"/>, so lower layers can define it again.
    /// </summary>
    /// <returns>Whether the layer had the key</returns>
    /// <exception cref="InvalidOperationException">The stack has no <see cref="DefaultWritableLayer"/></exception>
    /// <exception cref="ArgumentException">The key is invalid</exception>
    public bool RemoveSettingValue(string key)
    {
        return GetRequiredDefaultWritableLayer().RemoveSettingValue(key);
    }

    /// <inheritdoc />
    public void SetSettingValueOnLayer<T>(string layerName, string key, T value)
    {
        GetRequiredWritableLayer(layerName).SetSettingValue(key, value);
    }

    /// <inheritdoc />
    public void SetSettingValueRawOnLayer(string layerName, string key, JsonNode? rawValue)
    {
        GetRequiredWritableLayer(layerName).SetSettingValueRaw(key, rawValue);
    }

    /// <inheritdoc />
    public bool RemoveSettingValueOnLayer(string layerName, string key)
    {
        return GetRequiredWritableLayer(layerName).RemoveSettingValue(key);
    }

    /// <inheritdoc />
    public bool TryGetWritableLayer(string layerName, [NotNullWhen(true)] out IWritableSettingsLayer? layer)
    {
        ArgumentNullException.ThrowIfNull(layerName);
        layer = WritableLayers.FirstOrDefault(writableLayer => writableLayer.LayerName == layerName);
        return layer is not null;
    }

    /// <summary>
    /// Gets the writable layers that are persistable right now, which <see cref="SaveAsync"/> saves
    /// </summary>
    public List<IPersistableSettingsLayer> GetPersistableLayers()
    {
        return [.. WritableLayers.OfType<IPersistableSettingsLayer>().Where(layer => layer.IsPersistable)];
    }

    /// <summary>
    /// Saves all writable layers that are persistable.
    /// A layer failing to save does not keep the others from being saved; the first failure is thrown.
    /// </summary>
    /// <exception cref="InvalidOperationException">No writable layer is persistable, see <see cref="IsPersistable"/></exception>
    public Task SaveAsync(CancellationToken cancellationToken = default)
    {
        var persistableLayers = GetPersistableLayers();
        if (persistableLayers.Count == 0)
            throw new InvalidOperationException("The settings layer stack has no persistable writable layer");
        return Task.WhenAll(persistableLayers.Select(layer => layer.SaveAsync(cancellationToken)));
    }

    private bool TryFind(string key, out JsonNode? rawValue)
    {
        return SettingsUtil.TryResolveSettingValueInStack(key, ReadableLayers, out rawValue);
    }

    private IWritableSettingsLayer GetRequiredDefaultWritableLayer()
    {
        return DefaultWritableLayer
               ?? throw new InvalidOperationException("The settings layer stack has no default writable layer. Write to a named layer instead.");
    }

    private IWritableSettingsLayer GetRequiredWritableLayer(string layerName)
    {
        if (TryGetWritableLayer(layerName, out var layer))
            return layer;
        throw new ArgumentException($"There is no writable settings layer named '{layerName}'", nameof(layerName));
    }
}