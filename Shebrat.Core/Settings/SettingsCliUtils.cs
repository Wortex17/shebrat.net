using System.Text.Json;
using System.Text.Json.Nodes;

namespace Shebrat.Core.Settings;

public static class SettingsCliUtils
{
    /// <summary>
    /// Reads settings from <paramref name="args"/>, one per option:
    /// <list type="bullet">
    /// <item><c>--setting:ui.scale=1.5</c> or <c>--setting:ui.scale 1.5</c> reads the value as JSON if possible,
    /// eg. <c>5</c>, <c>true</c>, <c>null</c>, <c>[1,2]</c> or <c>{"a":1}</c>, otherwise as text.</item>
    /// <item><c>--setting-str:build.id=123</c> or <c>--setting-str:build.id 123</c> always reads the value as text.</item>
    /// </list>
    /// Arguments it does not know are skipped, as they belong to the client.
    /// </summary>
    /// <remarks>
    /// Shells remove quotes before the program sees them, so use <c>--setting-str:</c> instead of quoting to keep values as text.
    /// <c>null</c> hides the setting of all lower layers. If a key is given more than once, the last value wins.
    /// Option names are case-insensitive, keys are case-sensitive.
    /// </remarks>
    /// <param name="errors">One message per invalid option; the option is skipped</param>
    /// <returns>The values by key, keys compared ordinally</returns>
    public static Dictionary<string, JsonNode?> ReadValues(IReadOnlyList<string> args, out List<string> errors)
    {
        errors = [];
        var values = new Dictionary<string, JsonNode?>(StringComparer.Ordinal);
        for (var index = 0; index < args.Count; index++)
        {
            var arg = args[index];
            string prefix;
            Func<string, JsonNode?> parse;
            if (arg.StartsWith(SettingPrefix, StringComparison.OrdinalIgnoreCase))
                (prefix, parse) = (SettingPrefix, ParseValue);
            else if (arg.StartsWith(TextSettingPrefix, StringComparison.OrdinalIgnoreCase))
                (prefix, parse) = (TextSettingPrefix, text => JsonValue.Create(text));
            else
                continue;

            var separatorIndex = arg.IndexOf('=');
            var key = separatorIndex >= 0 ? arg[prefix.Length..separatorIndex] : arg[prefix.Length..];
            if (string.IsNullOrWhiteSpace(key))
                errors.Add($"{arg} needs a key after {prefix}, eg. {prefix}ui.theme=dark");
            else if (separatorIndex >= 0)
                values[key] = parse(arg[(separatorIndex + 1)..]);
            else if (index + 1 < args.Count)
                values[key] = parse(args[++index]);
            else
                errors.Add($"{arg} needs a value, eg. {arg}=value");
        }
        return values;
    }

    /// <summary>
    /// Parses a command line value as JSON, or as text if it is no valid JSON.
    /// </summary>
    public static JsonNode? ParseValue(string text)
    {
        try
        {
            return JsonNode.Parse(text);
        }
        catch (JsonException)
        {
            return JsonValue.Create(text);
        }
    }

    private const string SettingPrefix = "--setting:";
    private const string TextSettingPrefix = "--setting-str:";
}