using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Nodes;

namespace Shebrat.Core.Settings;

/// <summary>
/// Resolves settings through multiple layers.
/// </summary>
public class SettingsLayerStack : IReadableSettings, ISettingsResolver
{
    /// <summary>
    /// The layers by priority, lowest first, eg. <c>Default</c> to <c>HostOverrides</c>
    /// </summary>
    public IReadOnlyList<IReadableSettingsLayer> Layers { get; }

    public SettingsLayerStack(IEnumerable<IReadableSettingsLayer> layers)
    {
        Layers = [.. layers];
        var duplicateNames = Layers.GroupBy(layer => layer.LayerName).Where(group => group.Count() > 1).Select(group => group.Key).ToList();
        if (duplicateNames.Count > 0)
            throw new ArgumentException($"Layer names must be unique: {string.Join(", ", duplicateNames)}", nameof(layers));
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

    public IResolvedSetting Resolve(string key)
    {
        return SettingsUtil.ResolveSettingInStack(key, Layers);
    }
    
    private bool TryFind(string key, out JsonNode? rawValue)
    {
        return SettingsUtil.TryResolveSettingValueInStack(key, Layers, out rawValue);
    }
}