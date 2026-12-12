using System.Net;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Shebrat.SampleClient.ASP.Pages;

/// <summary>
/// The frame and helpers shared by the sample's HTML pages
/// </summary>
public static class PageLayout
{
    /// <param name="body">The page content as HTML</param>
    public static IResult Render(string title, string body)
    {
        return Results.Content($$"""
            <!DOCTYPE html>
            <html lang="en">
            <head>
            <meta charset="utf-8">
            <title>{{Encode(title)}}</title>
            <style>
            body { font-family: sans-serif; margin: 2rem; }
            table { border-collapse: collapse; }
            th, td { border: 1px solid #ccc; padding: 0.25rem 0.75rem; text-align: left; vertical-align: top; }
            .form-grid th, .form-grid td { border: none; padding: 0.3rem 0.75rem 0.3rem 0; vertical-align: middle; }
            .form-grid th { font-weight: normal; color: #555; }
            .form-grid input:not([type=checkbox]), .form-grid select { font: inherit; padding: 0.2rem 0.4rem; min-width: 18rem; box-sizing: border-box; }
            .form-grid label:has(.choose-layer) + select { min-width: 13rem; }
            .form-grid label:has(.choose-layer:not(:checked)) + select { opacity: 0.4; pointer-events: none; }
            .form-grid button { font: inherit; padding: 0.3rem 1.2rem; }
            </style>
            </head>
            <body>
            {{body}}
            </body>
            </html>
            """, "text/html; charset=utf-8");
    }

    public static string Encode(string text)
    {
        return WebUtility.HtmlEncode(text);
    }

    /// <summary>
    /// Shows a JSON value as text, keeping <c>&lt; &gt; &amp;</c> as they are; pages encode it for HTML anyway
    /// </summary>
    public static string ToJson(JsonNode? rawValue)
    {
        return rawValue?.ToJsonString(DisplayJsonOptions) ?? "null";
    }

    private static readonly JsonSerializerOptions DisplayJsonOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
}