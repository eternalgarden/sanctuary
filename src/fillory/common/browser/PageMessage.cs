/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using System.Text.Json;

namespace Sanctuary.Common.Browser;

// One message from a page (IBrowser.Message): the preload shim sends every window.On… call
// as JSON {name, args}, args being the call's arguments as an array. Parsed here, at the
// edge, so the rest of the code never touches raw JSON strings. The page → Godot half of
// Source's web methods (IWebListener).
public sealed record PageMessage(string Name, JsonElement Args)
{
    public static bool TryParse(string json, out PageMessage message)
    {
        message = new PageMessage("", default);
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;
            if (!root.TryGetProperty("name", out JsonElement name) || name.GetString() is not { } n)
                return false;
            // Clone: the document's memory is freed when it's disposed.
            JsonElement args = root.TryGetProperty("args", out JsonElement a) ? a.Clone() : default;
            message = new PageMessage(n, args);
            return true;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            return false;
        }
    }

    // The argument at index as a string, or null when it's missing or not a string.
    public string? StringArg(int index) =>
        Args.ValueKind == JsonValueKind.Array
        && index < Args.GetArrayLength()
        && Args[index].ValueKind == JsonValueKind.String
            ? Args[index].GetString()
            : null;
}

/* created at 2026-11-12, Thu, 14:33 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
