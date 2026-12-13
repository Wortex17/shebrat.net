using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Nodes;

namespace Shebrat.Core.Settings;

public class ResolvedSetting(string key, IReadOnlyList<ResolvedSettingLayer> layers, JsonNode? resolvedValue, SettingDeclaration? declaration = null)
    : IResolvedSetting
{
    public string Key { get; } = key;
    public IReadOnlyList<ResolvedSettingLayer> Layers { get; } = layers;
    public SettingDeclaration? Declaration { get; } = declaration;

    [MemberNotNullWhen(true, nameof(Declaration))]
    public bool IsDeclared => Declaration is not null;

    public bool TryGetValue<T>([MaybeNullWhen(false)] out T value)
    {
        if (Layers.Count == 0)
        {
            value = default;
            return false;
        }
        lock (_valueLock)
            return SettingsUtil.TryConvertRawToTyped(resolvedValue, Key, out value);
    }

    public bool TryGetValueRaw(out JsonNode? rawValue)
    {
        if (Layers.Count == 0)
        {
            rawValue = null;
            return false;
        }
        lock (_valueLock)
            rawValue = resolvedValue?.DeepClone();
        return true;
    }
    
    // JsonNode is not safe for concurrent reads, but resolved settings may be shared
    private readonly Lock _valueLock = new();
}