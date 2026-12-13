using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Nodes;
using Shebrat.Core.Settings.Persistence;

namespace Shebrat.Core.Settings;


public class SettingsLayerStore : IPersistableSettingsLayer
{
    public string LayerName { get; }
    /// <summary>
    /// Whether the layer has a persistor that is not read-only, and is not <see cref="IsMemoryOnly"/>
    /// </summary>
    public bool IsPersistable => _persistor is not null && !IsMemoryOnly && !_persistor.IsReadOnly;

    /// <inheritdoc />
    public bool IsMemoryOnly { get; set; }

    public ISettingsPersistor? Persistor => _persistor;

    /// <inheritdoc />
    public bool IsReadOnly { get; set; }

    /// <param name="persistor">Stores the layer. The settings it has stored are loaded right away. Without one, the layer is not persistable.</param>
    /// <exception cref="IOException">The stored settings cannot be read</exception>
    /// <exception cref="UnauthorizedAccessException">The stored settings may not be read</exception>
    /// <exception cref="InvalidDataException">The stored settings are malformed</exception>
    public SettingsLayerStore(string layerName, ISettingsPersistor? persistor = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(layerName);
        LayerName = layerName;
        _persistor = persistor;
        if (persistor is null)
            return;
        foreach (var (key, rawValue) in persistor.Load())
            _settingsRaw[key] = rawValue;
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
        ThrowIfReadOnly();
        _settingsRaw[key] = SettingsUtil.ConvertTypedToRaw(value);
    }

    public void SetSettingValueRaw(string key, JsonNode? rawValue)
    {
        SettingsUtil.ValidateKey(key);
        ThrowIfReadOnly();
        _settingsRaw[key] = rawValue?.DeepClone();
    }

    public bool RemoveSettingValue(string key)
    {
        SettingsUtil.ValidateKey(key);
        ThrowIfReadOnly();
        return _settingsRaw.TryRemove(key, out _);
    }

    public Task SaveAsync(CancellationToken cancellationToken = default)
    {
        if (_persistor is null)
            throw new InvalidOperationException($"The settings layer '{LayerName}' is not persistable");
        if (IsMemoryOnly)
            throw new InvalidOperationException($"The settings layer '{LayerName}' is memory-only");
        if (_persistor.IsReadOnly)
            throw new InvalidOperationException($"The stored settings of the layer '{LayerName}' are read-only");
        return SaveAsync(_persistor, cancellationToken);
    }

    private void ThrowIfReadOnly()
    {
        if (IsReadOnly)
            throw new InvalidOperationException($"The settings layer '{LayerName}' is read-only");
    }

    private async Task SaveAsync(ISettingsPersistor persistor, CancellationToken cancellationToken)
    {
        // Saves run one after another; otherwise an earlier save finishing last would overwrite the file with older settings
        await _saveLock.WaitAsync(cancellationToken);
        try
        {
            // The snapshot can share the stored nodes, as they are never changed
            var settings = new Dictionary<string, JsonNode?>(_settingsRaw, StringComparer.Ordinal);
            await persistor.SaveAsync(settings, cancellationToken);
        }
        finally
        {
            _saveLock.Release();
        }
    }

    // Stored nodes are never changed, only replaced, so reading them from several threads is safe
    private readonly ConcurrentDictionary<string, JsonNode?> _settingsRaw = new(StringComparer.Ordinal);
    private readonly ISettingsPersistor? _persistor;
    private readonly SemaphoreSlim _saveLock = new(1, 1);
}