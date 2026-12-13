using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc;
using Shebrat.Core.Settings;
using static Shebrat.SampleClient.ASP.Pages.PageLayout;

namespace Shebrat.SampleClient.ASP.Pages;

public static class SettingsPage
{
    public const string Path = "/settings";
    public const string SavePath = "/settings/save";

    /// <summary>
    /// Lists the layers and how they are stored, then all settings with their values, the layers that define them and their descriptions,
    /// like the CLI sample's <c>settings.list -d</c>,
    /// and offers a form to set one, like <c>settings.set</c>, which posts to <see cref="Post"/>
    /// </summary>
    /// <param name="message">The result of the last form submission</param>
    /// <param name="all">Also lists the declared settings that are not set, like <c>settings.list -a</c></param>
    public static IResult Get(IShebratSettingsService settings, string? message, bool? all)
    {
        var listAll = all ?? false;
        var stack = settings.GetSettingsLayerStack();
        var keySet = new HashSet<string>(StringComparer.Ordinal);
        settings.FindReadableSettingsKeys(keySet);
        if (listAll)
            keySet.UnionWith(settings.Registry.GetDeclarations().Select(declaration => declaration.Key));
        var keys = keySet.Order(StringComparer.Ordinal).ToList();
        var keyLayers = stack.FindReadableSettingsKeyLayers();

        var body = new StringBuilder();
        body.AppendLine($"""<p><a href="{HomePage.Path}">Back to the home page</a></p>""");
        body.AppendLine("<h1>Settings</h1>");
        if (!string.IsNullOrEmpty(message))
            body.AppendLine($"<p><strong>{Encode(message)}</strong></p>");
        AppendSetForm(body, stack);
        AppendLayers(body, stack);
        body.AppendLine("<h2>All settings</h2>");
        body.AppendLine(listAll
            ? $"""<p>Set and declared settings. <a href="{Path}">Show the set settings only</a></p>"""
            : $"""<p>Set settings. <a href="{Path}?all=true">Also show declared settings that are not set</a></p>""");
        if (keys.Count == 0)
        {
            body.AppendLine(listAll ? "<p>No settings are set or declared</p>" : "<p>No settings are set</p>");
        }
        else
        {
            body.AppendLine("<table>");
            body.AppendLine("<thead><tr><th>Key</th><th>Value</th><th>Layers</th><th>Description</th></tr></thead>");
            body.AppendLine("<tbody>");
            foreach (var key in keys)
            {
                var value = settings.TryGetSettingValueRaw(key, out var rawValue) ? ToJson(rawValue) : "(not set)";
                var layerNames = keyLayers.TryGetValue(key, out var layers) ? string.Join(" < ", layers.Select(layer => layer.LayerName)) : "-";
                var description = settings.Registry.TryGetDeclaration(key, out var declaration) ? declaration.Description ?? "-" : "(not declared)";
                body.AppendLine($"<tr><td><code>{Encode(key)}</code></td><td><code>{Encode(value)}</code></td><td>{Encode(layerNames)}</td><td>{Encode(description)}</td></tr>");
            }
            body.AppendLine("</tbody>");
            body.AppendLine("</table>");
        }
        return Render("Settings - Shebrat ASP sample", body.ToString());
    }

    /// <summary>
    /// Sets a setting from the form of the page, like the CLI sample's <c>settings.set</c>, and goes back to the page
    /// </summary>
    /// <param name="chooseLayer">Set when the form's checkbox is checked: only then is <paramref name="layer"/> written to,
    /// otherwise the stack's default writable layer</param>
    /// <param name="layer">The layer to write to</param>
    /// <param name="type"><c>auto</c> (default) reads <paramref name="value"/> as JSON if possible, otherwise as text; <c>str</c> always as text</param>
    public static IResult Post(IShebratSettingsService settings, [FromForm] string? chooseLayer, [FromForm] string? layer, [FromForm] string? type, [FromForm] string? key, [FromForm] string? value)
    {
        var message = SetSetting(settings.GetSettingsLayerStack(), chooseLayer is null ? null : layer, type, key?.Trim(), value ?? "");
        // Redirecting after the post keeps a reload of the page from setting the value again
        return Results.LocalRedirect($"{Path}?message={Uri.EscapeDataString(message)}");
    }

    public static async Task<IResult> PostSave(IShebratSettingsService settings, CancellationToken cancellationToken)
    {
        var message = await SaveSettingsAsync(settings, cancellationToken);
        return Results.LocalRedirect($"{Path}?message={Uri.EscapeDataString(message)}");
    }

    private static async Task<string> SaveSettingsAsync(IShebratSettingsService settings, CancellationToken cancellationToken)
    {
        var layerNames = string.Join(", ", settings.GetPersistableLayers().Select(layer => layer.LayerName));
        if (layerNames.Length == 0)
            return "Nothing was saved: no layer is persistable.";
        try
        {
            await settings.SaveAsync(cancellationToken);
            return $"Saved {layerNames}.";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The other layers are still saved when one fails
            return $"Could not save all of {layerNames}: {exception.Message}";
        }
    }

    /// <returns>What happened, for the page</returns>
    private static string SetSetting(SettingsLayerStack stack, string? layerName, string? type, string? key, string value)
    {
        if (string.IsNullOrEmpty(key))
            return "Nothing was set: a key is needed.";
        Func<string, JsonNode?>? parseValue = type switch
        {
            null or "" or "auto" => SettingsCliUtils.ParseValue,
            "str" => text => JsonValue.Create(text),
            _ => null,
        };
        if (parseValue is null)
            return $"Nothing was set: unknown type '{type}'. Use auto or str.";

        var useDefaultLayer = string.IsNullOrEmpty(layerName);
        IWritableSettingsLayer? targetLayer;
        if (useDefaultLayer)
        {
            targetLayer = stack.DefaultWritableLayer;
            if (targetLayer is null)
                return "Nothing was set: there is no default layer to write to. Choose a layer.";
        }
        else if (!stack.TryGetWritableLayer(layerName!, out targetLayer))
        {
            return $"Nothing was set: there is no writable layer named '{layerName}'.";
        }
        if (targetLayer.IsReadOnly)
            return $"Nothing was set: the layer {targetLayer.LayerName} is read-only.";

        var rawValue = parseValue(value);
        if (useDefaultLayer)
            stack.SetSettingValueRaw(key, rawValue);
        else
            stack.SetSettingValueRawOnLayer(layerName!, key, rawValue);
        var result = $"Set {key} = {ToJson(rawValue)} in {targetLayer.LayerName}.";
        if (!ReferenceEquals(stack.Resolve(key).Layers[^1].Layer, targetLayer))
            result += " Note: a higher layer defines this key as well and hides this value.";
        return result;
    }

    private static void AppendLayers(StringBuilder body, SettingsLayerStack stack)
    {
        body.AppendLine("<h2>Layers</h2>");
        body.AppendLine("<p>Lowest priority first</p>");
        body.AppendLine("<table>");
        body.AppendLine("<thead><tr><th>Layer</th><th>Writable</th><th>Read-only</th><th>Memory-only</th><th>Persistable</th><th>Read-only storage</th><th>Storage</th></tr></thead>");
        body.AppendLine("<tbody>");
        foreach (var layer in SettingsLayerInspection.Inspect(stack.ReadableLayers))
        {
            var readOnlyStorage = layer.PersistorLocation is null ? "-" : YesNo(layer.IsPersistorReadOnly);
            var storage = layer.PersistorLocation is null ? "-" : $"<code>{Encode(layer.PersistorLocation)}</code>";
            body.AppendLine($"<tr><td>{Encode(layer.LayerName)}</td><td>{YesNo(layer.IsWritable)}</td><td>{YesNo(layer.IsReadOnly)}</td><td>{YesNo(layer.IsMemoryOnly)}</td><td>{YesNo(layer.IsPersistable)}</td><td>{readOnlyStorage}</td><td>{storage}</td></tr>");
        }
        body.AppendLine("</tbody>");
        body.AppendLine("</table>");
        body.AppendLine($"""<form method="post" action="{SavePath}"><p><button type="submit">Save</button> the persistable layers, so their settings are loaded on the next start</p></form>""");
    }

    private static string YesNo(bool value)
    {
        return value ? "yes" : "no";
    }

    /// <summary>
    /// A form like the CLI sample's <c>settings.set</c>, posting to <see cref="Post"/>
    /// </summary>
    private static void AppendSetForm(StringBuilder body, SettingsLayerStack stack)
    {
        body.AppendLine("<h2>Set a setting</h2>");
        body.AppendLine($"""<form method="post" action="{Path}">""");
        body.AppendLine("""<table class="form-grid">""");
        // Without a default layer, a layer has to be chosen
        var hasDefault = stack.DefaultWritableLayer is not null;
        body.AppendLine($"""<tr><th><label for="layer">Layer</label></th><td><label><input type="checkbox" name="chooseLayer" class="choose-layer"{(hasDefault ? "" : " checked")}> Choose</label> <select id="layer" name="layer">""");
        if (hasDefault)
            body.AppendLine("""<option value="" selected>Default</option>""");
        foreach (var writableLayer in stack.WritableLayers.Where(layer => !layer.IsReadOnly))
            body.AppendLine($"""<option value="{Encode(writableLayer.LayerName)}">{Encode(writableLayer.LayerName)}</option>""");
        body.AppendLine("</select></td></tr>");
        body.AppendLine("""
            <tr><th><label for="type">Type</label></th><td><select id="type" name="type">
            <option value="auto" selected>auto: JSON if possible, otherwise text</option>
            <option value="str">str: always text</option>
            </select></td></tr>
            <tr><th><label for="key">Key</label></th><td><input id="key" name="key" required></td></tr>
            <tr><th><label for="value">Value</label></th><td><input id="value" name="value"></td></tr>
            <tr><th></th><td><button type="submit">Set</button></td></tr>
            </table>
            </form>
            """);
    }
}