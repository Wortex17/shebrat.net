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
        if (TryFind(key, out var rawValue, out var layer))
            return SettingsUtil.TryConvertRawToTyped(rawValue, key, layer.LayerName, out value);
        value = default;
        return false;
    }

    public bool TryGetSettingValueRaw(string key, out JsonNode? rawValue)
    {
        return TryFind(key, out rawValue, out _);
    }

    public IResolvedSetting Resolve(string key)
    {
        SettingsUtil.ValidateKey(key);
        List<ResolvedSettingLayer> trace = [];
        JsonNode? resolvedValue = null;
        foreach (var layer in Layers)
        {
            if (!layer.TryGetSettingValueRaw(key, out var rawValue))
                continue;
            // Redefine is the only instruction for now: the value replaces all lower ones, even if it is null
            trace.Add(new ResolvedSettingLayer(layer, SettingLayerInstruction.Redefine));
            resolvedValue = rawValue;
        }
        return new ResolvedSetting(key, trace.AsReadOnly(), resolvedValue);
    }
    
    private bool TryFind(string key, out JsonNode? rawValue, [NotNullWhen(true)] out IReadableSettingsLayer? layer)
    {
        // Fast path, must give the same result as Resolve: while every layer redefines,
        // the highest layer that has the key decides, even if its value is null
        SettingsUtil.ValidateKey(key);
        for (var index = Layers.Count - 1; index >= 0; index--)
        {
            layer = Layers[index];
            if (layer.TryGetSettingValueRaw(key, out rawValue))
                return true;
        }
        rawValue = null;
        layer = null;
        return false;
    }
}