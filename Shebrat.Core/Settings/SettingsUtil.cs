using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Shebrat.Core.Settings;

internal static class SettingsUtil
{
    public static void ValidateKey(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
    }

    public static JsonNode? ConvertTypedToRaw<T>(T value)
    {
        return JsonSerializer.SerializeToNode(value, SerializerOptions);
    }

    public static bool TryConvertRawToTyped<T>(JsonNode? rawValue, string key, [MaybeNullWhen(false)] out T value)
    {
        value = default;
        if (rawValue is null)
            return false;
        try
        {
            value = rawValue.Deserialize<T>(SerializerOptions);
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            throw new InvalidOperationException(
                $"The setting '{key}' cannot be read as {typeof(T).Name}: {rawValue.ToJsonString()}", exception);
        }
        return value is not null;
    }

    /// <param name="registry">Gives the declaration of the setting, if any</param>
    public static IResolvedSetting ResolveSettingInStack(string key, IEnumerable<IReadableSettingsLayer> layers, ISettingsRegistry? registry = null)
    {
        ValidateKey(key);
        List<ResolvedSettingLayer> trace = [];
        JsonNode? resolvedValue = null;
        foreach (var layer in layers)
        {
            if (!layer.TryGetSettingValueRaw(key, out var rawValue))
                continue;
            // Redefine is the only instruction for now: the value replaces all lower ones, even if it is null
            trace.Add(new ResolvedSettingLayer(layer, SettingLayerInstruction.Redefine));
            resolvedValue = rawValue;
        }
        SettingDeclaration? declaration = null;
        registry?.TryGetDeclaration(key, out declaration);
        return new ResolvedSetting(key, trace.AsReadOnly(), resolvedValue, declaration);
    }
    
    /// <summary>
    /// Fast path resolve for a queried setting
    /// </summary>
    /// <param name="key"></param>
    /// <param name="layers"></param>
    /// <returns>The final value of a setting</returns>
    public static bool TryResolveSettingValueInStack(string key, IReadOnlyList<IReadableSettingsLayer> layers, out JsonNode? rawValue)
    {
        // Fast path, gives the same result as Resolve:
        // while every layer only redefines with,
        // the highest layer that has the key decides, even if its value is null
        ValidateKey(key);
        for (var index = layers.Count - 1; index >= 0; index--)
        {
            var layer = layers[index];
            if (layer.TryGetSettingValueRaw(key, out rawValue))
                return true;
        }
        rawValue = null;
        return false;
    }

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        // Names are easier to edit in settings files than numbers. Numbers are still read
        Converters = { new JsonStringEnumConverter() },
    };
}