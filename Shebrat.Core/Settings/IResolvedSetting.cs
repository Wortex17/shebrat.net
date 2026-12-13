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
    /// The declaration of the setting at the time it was resolved
    /// </summary>
    SettingDeclaration? Declaration { get; }

    /// <summary>
    /// Whether the setting was declared when it was resolved, set or not
    /// </summary>
    [MemberNotNullWhen(true, nameof(Declaration))]
    bool IsDeclared { get; }

    /// <summary>
    /// Gets the resolved value as <typeparamref name="T"/>.
    /// </summary>
    /// <returns>False if there is no value, or it is <c>null</c></returns>
    /// <exception cref="InvalidOperationException">The value cannot be read as <typeparamref name="T"/></exception>
    bool TryGetValue<T>([MaybeNullWhen(false)] out T value);

    /// <summary>
    /// Gets a copy of the resolved JSON value.
    /// </summary>
    /// <returns>True if any layer defines the setting.</returns>
    bool TryGetValueRaw(out JsonNode? rawValue);
}