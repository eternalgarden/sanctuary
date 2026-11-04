/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Text.Unicode;
using Sanctuary.Blood.Notes;

namespace Sanctuary.Forest.Notebook;

// A note as stored: the note, plus top-level JSON fields this version doesn't know, kept so a
// save writes them back. Extras is a JSON object's text, or null when there are none.
public sealed record NoteFile(Note Note, string? Extras = null);

// One note = one HTML file: the editor content as <body>, the rest as a JSON block in <head>.
// Opening the file in a browser shows the note.
public static partial class NoteCodec
{
    public const int Schema = 1;

    static readonly string[] KnownFields = ["schema", "id", "createdAt", "elements"];

    static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        // Keeps non-ASCII readable. Every built-in encoder still escapes < > & ' ", so a value
        // can never close the <script> block.
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
    };

    // ───────────────────────────── write

    public static string Write(NoteFile file)
    {
        Note note = file.Note;
        JsonObject root = new()
        {
            ["schema"] = Schema,
            ["id"] = note.Id.ToString(),
            ["createdAt"] = note.CreatedAt,
            ["elements"] = new JsonArray(note.Elements
                .Where(e => e is not Body)
                .Select(e => (JsonNode)EncodeElement(e))
                .ToArray()),
        };
        if (file.Extras is not null)
            foreach ((string key, JsonNode? value) in JsonNode.Parse(file.Extras)!.AsObject())
                if (!root.ContainsKey(key))
                    root[key] = value?.DeepClone();

        string body = note.Get<Body>()?.Html ?? "";
        return
            "<!DOCTYPE html>\n" +
            "<html>\n" +
            "<head>\n" +
            "<meta charset=\"utf-8\" />\n" +
            "<script type=\"application/json\" id=\"sanctuary-note\">\n" +
            root.ToJsonString(Json) + "\n" +
            "</script>\n" +
            "</head>\n" +
            "<body>" + body + "</body>\n" +
            "</html>\n";
    }

    static JsonObject EncodeElement(Element element) => element switch
    {
        Placement p => new JsonObject
        {
            ["kind"] = p.Kind,
            ["position"] = new JsonArray(p.Position.X, p.Position.Y, p.Position.Z),
            ["rotation"] = new JsonArray(p.Rotation.X, p.Rotation.Y, p.Rotation.Z, p.Rotation.W),
        },
        ThemeRef t => new JsonObject { ["kind"] = t.Kind, ["id"] = t.Id },
        UnknownElement u => JsonNode.Parse(u.RawJson)!.AsObject(),
        _ => throw new ArgumentException($"No encoding for element kind '{element.Kind}'."),
    };

    // ───────────────────────────── read

    public static NoteFile Read(string html) => Read(html, out _);

    // Throws NoteFormatException when the file can't be a note. A malformed element doesn't
    // fail the note: it is kept as an UnknownElement (so it survives a save) and reported.
    public static NoteFile Read(string html, out IReadOnlyList<NoteProblem> warnings)
    {
        List<NoteProblem> problems = [];
        warnings = problems;

        Match open = ScriptOpen().Match(html);
        if (!open.Success)
            throw new NoteFormatException(NoteProblemKind.NotANote, "No sanctuary-note block.");
        int jsonStart = open.Index + open.Length;
        int jsonEnd = html.IndexOf("</script>", jsonStart, StringComparison.OrdinalIgnoreCase);
        if (jsonEnd < 0)
            throw new NoteFormatException(NoteProblemKind.Malformed, "The sanctuary-note block is not closed.");

        JsonObject root;
        try
        {
            root = JsonNode.Parse(html[jsonStart..jsonEnd])?.AsObject()
                ?? throw new NoteFormatException(NoteProblemKind.Malformed, "The sanctuary-note block is empty.");
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            throw new NoteFormatException(NoteProblemKind.Malformed, $"The sanctuary-note block is not a JSON object: {e.Message}");
        }

        int schema = Required(root, "schema", n => n.GetValue<int>());
        if (schema > Schema)
            throw new NoteFormatException(NoteProblemKind.NewerSchema, $"Written by a newer Sanctuary (schema {schema}, this one reads {Schema}).");
        if (schema < Schema)
            throw new NoteFormatException(NoteProblemKind.NeedsMigration, $"Schema {schema} needs a migration, and none exists yet.");

        NoteId id = new(Required(root, "id", n => Guid.Parse(n.GetValue<string>())));
        DateTimeOffset createdAt = Required(root, "createdAt", n => n.GetValue<DateTimeOffset>());

        ElementSet elements = ElementSet.Empty;
        foreach (JsonNode? node in root["elements"]?.AsArray() ?? [])
        {
            Element? element = DecodeElement(node, problems);
            if (element is null)
                continue;
            if (elements.Has(element.Kind))
            {
                problems.Add(Warning(NoteProblemKind.DuplicateElement, $"Second element of kind '{element.Kind}' ignored."));
                continue;
            }
            elements = elements.With(element);
        }

        string body = ReadBody(html);
        if (body.Length > 0)
            elements = elements.With(new Body(body));

        JsonObject extras = new();
        foreach ((string key, JsonNode? value) in root)
            if (!KnownFields.Contains(key))
                extras[key] = value?.DeepClone();

        return new NoteFile(
            new Note(id, createdAt, elements),
            extras.Count > 0 ? extras.ToJsonString() : null);
    }

    static Element? DecodeElement(JsonNode? node, List<NoteProblem> problems)
    {
        if (node is not JsonObject obj || obj["kind"]?.GetValueKind() != JsonValueKind.String)
        {
            problems.Add(Warning(NoteProblemKind.ElementDropped, $"Element without a kind dropped: {node?.ToJsonString() ?? "null"}"));
            return null;
        }
        string kind = obj["kind"]!.GetValue<string>();
        try
        {
            return kind switch
            {
                Placement.KindName => new Placement(Vector3Of(obj["position"]), QuaternionOf(obj["rotation"])),
                ThemeRef.KindName => new ThemeRef(obj["id"]!.GetValue<string>()),
                _ => new UnknownElement(kind, obj.ToJsonString()),
            };
        }
        catch (Exception e) when (e is InvalidOperationException or NullReferenceException
                                      or FormatException or ArgumentException or IndexOutOfRangeException)
        {
            problems.Add(Warning(NoteProblemKind.ElementKeptAsUnknown, $"Malformed '{kind}' element kept as unknown: {e.Message}"));
            return new UnknownElement(kind, obj.ToJsonString());
        }
    }

    static Vector3 Vector3Of(JsonNode? node)
    {
        JsonArray a = node!.AsArray();
        if (a.Count != 3)
            throw new FormatException($"expected 3 numbers, got {a.Count}");
        return new Vector3(a[0]!.GetValue<float>(), a[1]!.GetValue<float>(), a[2]!.GetValue<float>());
    }

    static Quaternion QuaternionOf(JsonNode? node)
    {
        JsonArray a = node!.AsArray();
        if (a.Count != 4)
            throw new FormatException($"expected 4 numbers, got {a.Count}");
        return new Quaternion(
            a[0]!.GetValue<float>(), a[1]!.GetValue<float>(), a[2]!.GetValue<float>(), a[3]!.GetValue<float>());
    }

    static string ReadBody(string html)
    {
        Match open = BodyOpen().Match(html);
        if (!open.Success)
            return "";
        int start = open.Index + open.Length;
        int end = html.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase);
        return end >= start ? html[start..end] : "";
    }

    static NoteProblem Warning(NoteProblemKind kind, string message) => new("", kind, message);

    static T Required<T>(JsonObject root, string field, Func<JsonNode, T> read)
    {
        try
        {
            return read(root[field] ?? throw new NoteFormatException(NoteProblemKind.Malformed, $"Missing '{field}'."));
        }
        catch (Exception e) when (e is InvalidOperationException or FormatException)
        {
            throw new NoteFormatException(NoteProblemKind.Malformed, $"'{field}' is invalid: {e.Message}");
        }
    }

    [GeneratedRegex("""<script[^>]*\bid\s*=\s*["']sanctuary-note["'][^>]*>""", RegexOptions.IgnoreCase)]
    private static partial Regex ScriptOpen();

    [GeneratedRegex("<body[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex BodyOpen();
}

/* created at 2026-11-03, Tue, 11:51 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
