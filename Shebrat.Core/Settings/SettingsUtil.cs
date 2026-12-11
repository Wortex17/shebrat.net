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

    public static bool TryConvertRawToTyped<T>(JsonNode? rawValue, string key, string layerName, [MaybeNullWhen(false)] out T value)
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
                $"The setting '{key}' of layer '{layerName}' cannot be read as {typeof(T).Name}: {rawValue.ToJsonString()}", exception);
        }
        return value is not null;
    }

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        // Names are easier to edit in settings files than numbers. Numbers are still read
        Converters = { new JsonStringEnumConverter() },
    };
}