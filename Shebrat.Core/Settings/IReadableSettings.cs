using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Nodes;

namespace Shebrat.Core.Settings;

/// <summary>
/// Settings by key, eg. <c>ui.theme</c>.
/// </summary>
public interface IReadableSettings
{
    /// <summary>
    /// Gets the value of <paramref name="key"/> as <typeparamref name="T"/>.
    /// </summary>
    /// <returns>False if there is no value, or it is <c>null</c></returns>
    /// <exception cref="InvalidOperationException">The value cannot be read as <typeparamref name="T"/></exception>
    bool TryGetSettingValue<T>(string key, [MaybeNullWhen(false)] out T value);

    /// <summary>
    /// Gets a copy of the stored JSON value of <paramref name="key"/>
    /// </summary>
    /// <returns>True if the key is set.</returns>
    bool TryGetSettingValueRaw(string key, out JsonNode? rawValue);

    /// <summary>
    /// Adds the keys of all settings that are set to <paramref name="keys"/>.
    /// Keys already in <paramref name="keys"/> are not added again.
    /// </summary>
    /// <remarks>The keys are a snapshot, in no particular order.</remarks>
    void FindReadableSettingsKeys(ICollection<string> keys);
}