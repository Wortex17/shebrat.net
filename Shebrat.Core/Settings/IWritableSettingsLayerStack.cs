using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Nodes;

namespace Shebrat.Core.Settings;

public interface IWritableSettingsLayerStack
{
    /// <summary>
    /// The layers used for writing, by priority, lowest priority first
    /// </summary>
    public IReadOnlyList<IWritableSettingsLayer> WritableLayers { get; }

    /// <summary>
    /// The layer written to by the methods that name no layer, or <c>null</c> if they cannot write
    /// </summary>
    IWritableSettingsLayer? DefaultWritableLayer { get; }

    /// <summary>
    /// Sets <paramref name="key"/> in the layer named <paramref name="layerName"/>.
    /// A higher layer that defines the same key still hides the value from readers.
    /// </summary>
    /// <exception cref="ArgumentException">There is no writable layer named <paramref name="layerName"/>, the key is invalid, or the value cannot be stored</exception>
    void SetSettingValueOnLayer<T>(string layerName, string key, T value);

    /// <inheritdoc cref="SetSettingValueOnLayer{T}"/>
    /// <remarks>Stores a copy; later changes of <paramref name="rawValue"/> do not change the setting.</remarks>
    void SetSettingValueRawOnLayer(string layerName, string key, JsonNode? rawValue);

    /// <summary>
    /// Removes <paramref name="key"/> from the layer named <paramref name="layerName"/>, so lower layers can define it again.
    /// </summary>
    /// <returns>Whether the layer had the key</returns>
    /// <exception cref="ArgumentException">There is no writable layer named <paramref name="layerName"/>, or the key is invalid</exception>
    bool RemoveSettingValueOnLayer(string layerName, string key);

    /// <summary>
    /// Gets the writable layer named <paramref name="layerName"/>, eg. to handle optional or read-only layers without exceptions.
    /// </summary>
    /// <returns>False if there is no such layer, or it is not writable</returns>
    bool TryGetWritableLayer(string layerName, [NotNullWhen(true)] out IWritableSettingsLayer? layer);
}