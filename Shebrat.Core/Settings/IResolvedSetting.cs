using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Nodes;

namespace Shebrat.Core.Settings;

/// <summary>
/// The value of a setting at the time it was resolved, and a trace of the layers that define it.
/// </summary>
public interface IResolvedSetting
{
    string Key { get; }

    /// <summary>
    /// Contains every layer the redefines the value of the setting, from lowest to highest priority.
    /// </summary>
    IReadOnlyList<ResolvedSettingLayer> Layers { get; }

    /// <summary>
    /// Gets the resolved value as <typeparamref name="T"/>.
    /// </summary>
    /// <returns>False if there is no value, or it is <c>null</c></returns>
    /// <exception cref="InvalidOperationException">The value cannot be read as <typeparamref name="T"/></exception>
    bool TryGetValue<T>([MaybeNullWhen(false)] out T value);

    /// <summary>
    /// Gets a copy of the resolved JSON value.
    /// </summary>
    /// <returns>True if any layer defines the setting, even as <c>null</c>.</returns>
    bool TryGetValueRaw(out JsonNode? rawValue);
}