using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Nodes;

namespace Shebrat.Core.Settings;

/// <summary>
/// Settings by key, eg. <c>ui.theme</c>.
/// Keys are case-sensitive.
/// </summary>
public interface IReadableSettings
{
    /// <summary>
    /// Gets the value of <paramref name="key"/> as <typeparamref name="T"/>.
    /// </summary>
    /// <returns>False if there is no value, or it is <c>null</c></returns>
    /// <exception cref="InvalidOperationException">The value cannot be read as <typeparamref name="T"/></exception>
    bool TryGet<T>(string key, [MaybeNullWhen(false)] out T value);

    /// <summary>
    /// Gets a copy of the stored JSON value of <paramref name="key"/>
    /// </summary>
    /// <returns>True if the key is set.</returns>
    bool TryGetRaw(string key, out JsonNode? rawValue);
}