using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Nodes;

namespace Shebrat.Core.Settings;

/// <summary>
/// Resolves settings through multiple layers.
/// </summary>
public class SettingsLayerStack : IReadableSettingsLayerStack, IWritableSettingsLayerStack, ISettingsResolver
{
    public IReadOnlyList<IReadableSettingsLayer> ReadableLayers { get; }
    public IReadOnlyList<IWritableSettingsLayer> WritableLayers { get; }

    public SettingsLayerStack(IEnumerable<IReadableSettingsLayer> layers)
    {
        ReadableLayers = [.. layers];
        var duplicateNames = ReadableLayers.GroupBy(layer => layer.LayerName).Where(group => group.Count() > 1).Select(group => group.Key).ToList();
        if (duplicateNames.Count > 0)
            throw new ArgumentException($"Layer names must be unique: {string.Join(", ", duplicateNames)}", nameof(layers));
        
        WritableLayers = [.. ReadableLayers.OfType<IWritableSettingsLayer>()];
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
        return SettingsUtil.ResolveSettingInStack(key, ReadableLayers);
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

    private bool TryFind(string key, out JsonNode? rawValue)
    {
        return SettingsUtil.TryResolveSettingValueInStack(key, ReadableLayers, out rawValue);
    }

    private IWritableSettingsLayer GetRequiredWritableLayer(string layerName)
    {
        if (TryGetWritableLayer(layerName, out var layer))
            return layer;
        throw new ArgumentException($"There is no writable settings layer named '{layerName}'", nameof(layerName));
    }
}