using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Nodes;

namespace Shebrat.Core.Settings;


public class SettingsLayerStore : IWritableSettingsLayer
{
    public string LayerName { get; }

    public SettingsLayerStore(string layerName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(layerName);
        LayerName = layerName;
    }

    public bool TryGetSettingValue<T>(string key, [MaybeNullWhen(false)] out T value)
    {
        SettingsUtil.ValidateKey(key);
        _settingsRaw.TryGetValue(key, out var rawValue);
        return SettingsUtil.TryConvertRawToTyped(rawValue, key, out value);
    }

    public bool TryGetSettingValueRaw(string key, out JsonNode? rawValue)
    {
        SettingsUtil.ValidateKey(key);
        var isSet = _settingsRaw.TryGetValue(key, out var storedValue);
        rawValue = storedValue?.DeepClone();
        return isSet;
    }

    public void FindReadableSettingsKeys(ICollection<string> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        foreach (var key in _settingsRaw.Keys)
        {
            if (!keys.Contains(key))
                keys.Add(key);
        }
    }

    public void SetSettingValue<T>(string key, T value)
    {
        SettingsUtil.ValidateKey(key);
        _settingsRaw[key] = SettingsUtil.ConvertTypedToRaw(value);
    }

    public void SetSettingValueRaw(string key, JsonNode? rawValue)
    {
        SettingsUtil.ValidateKey(key);
        _settingsRaw[key] = rawValue?.DeepClone();
    }

    public bool RemoveSettingValue(string key)
    {
        SettingsUtil.ValidateKey(key);
        return _settingsRaw.TryRemove(key, out _);
    }

    // Stored nodes are never changed, only replaced, so reading them from several threads is safe
    private readonly ConcurrentDictionary<string, JsonNode?> _settingsRaw = new(StringComparer.Ordinal);
}