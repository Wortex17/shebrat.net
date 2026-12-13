using System.Text.Json.Nodes;

namespace Shebrat.Core.Settings;

public interface IWritableSettings : IReadableSettings
{
    /// <summary>
    /// Whether the settings may not be set or removed; writing them throws an <see cref="InvalidOperationException"/>
    /// </summary>
    bool IsReadOnly { get; }

    /// <summary>
    /// Sets <paramref name="key"/> to <paramref name="value"/>, stored as JSON.
    /// </summary>
    /// <remarks><c>null</c>/<c>default</c> is kept as a value</remarks>
    /// <exception cref="ArgumentException">The value cannot be stored, eg. <see cref="double.NaN"/></exception>
    /// <exception cref="InvalidOperationException">The settings are read-only</exception>
    void SetSettingValue<T>(string key, T value);

    /// <inheritdoc cref="SetSettingValue{T}"/>
    /// <remarks>Stores a copy; later changes of <paramref name="rawValue"/> do not change the setting.</remarks>
    void SetSettingValueRaw(string key, JsonNode? rawValue);

    /// <returns>Whether the key was set</returns>
    /// <exception cref="InvalidOperationException">The settings are read-only</exception>
    bool RemoveSettingValue(string key);
}