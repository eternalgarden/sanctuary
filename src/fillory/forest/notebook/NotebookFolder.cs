/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using System.Text.Json;
using System.Text.Json.Nodes;
using Sanctuary.Blood.Notes;

namespace Sanctuary.Forest.Notebook;

public sealed record NotebookInfo(string Name, DateTimeOffset CreatedAt);

public enum NotebookProblemKind
{
    NotANotebook,       // Open: no marker file in the folder
    MarkerUnreadable,   // Open: the marker exists but can't be read or parsed
    NewerSchema,        // Open: written by a newer Sanctuary
    FolderNotEmpty,     // Create: a new notebook needs an empty folder
    NameMissing,        // Create: blank name
}

public sealed class NotebookException(NotebookProblemKind kind, string message) : Exception(message)
{
    public NotebookProblemKind Kind { get; } = kind;
}

public sealed record OpenedNotebook(
    string Root,
    NotebookInfo Info,
    IReadOnlyDictionary<NoteId, NoteFile> Notes,
    // Where each note was read from, relative to Root. Filenames are cosmetic: identity is the id.
    IReadOnlyDictionary<NoteId, string> Paths,
    IReadOnlyList<NoteProblem> Skipped,
    IReadOnlyList<NoteProblem> Warnings);

// The notebook on disk. Plain .NET (no engine), so it can be tested outside Godot.
// Opening only reads: it never changes, moves or re-ids a file.
public static class NotebookFolder
{
    public const string MarkerFile = "sanctuary.json";
    public const string NotesDir = "notes";
    public const int Schema = 1;

    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    // Makes a new notebook in an empty (or not yet existing) folder.
    public static OpenedNotebook Create(string root, string name, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new NotebookException(NotebookProblemKind.NameMissing, "A notebook needs a name.");
        if (Directory.Exists(root) && Directory.EnumerateFileSystemEntries(root).Any())
            throw new NotebookException(NotebookProblemKind.FolderNotEmpty, $"'{root}' is not empty; a new notebook needs an empty folder.");

        Directory.CreateDirectory(Path.Combine(root, NotesDir));
        JsonObject marker = new()
        {
            ["schema"] = Schema,
            ["name"] = name.Trim(),
            ["createdAt"] = now,
        };
        File.WriteAllText(Path.Combine(root, MarkerFile), marker.ToJsonString(Json) + "\n");
        return Open(root);
    }

    public static OpenedNotebook Open(string root)
    {
        NotebookInfo info = ReadMarker(root);

        Dictionary<NoteId, NoteFile> notes = [];
        Dictionary<NoteId, string> paths = [];
        List<NoteProblem> skipped = [];
        List<NoteProblem> warnings = [];

        string notesDir = Path.Combine(root, NotesDir);
        IEnumerable<string> files = Directory.Exists(notesDir)
            ? Directory.EnumerateFiles(notesDir, "*.html", SearchOption.AllDirectories)
            : [];

        // Sorted, so "the first of two duplicates" is the same on every machine.
        foreach (string file in files.Select(f => Path.GetRelativePath(root, f)).Order(StringComparer.Ordinal))
        {
            NoteFile note;
            IReadOnlyList<NoteProblem> noteWarnings;
            try
            {
                note = NoteCodec.Read(File.ReadAllText(Path.Combine(root, file)), out noteWarnings);
            }
            catch (NoteFormatException e)
            {
                skipped.Add(new NoteProblem(file, e.Kind, e.Message));
                continue;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                skipped.Add(new NoteProblem(file, NoteProblemKind.Unreadable, e.Message));
                continue;
            }

            NoteId id = note.Note.Id;
            if (paths.TryGetValue(id, out string? first))
            {
                skipped.Add(new NoteProblem(file, NoteProblemKind.DuplicateId, $"Same id as '{first}' ({id}); only that one was loaded."));
                continue;
            }
            notes[id] = note;
            paths[id] = file;
            warnings.AddRange(noteWarnings.Select(w => w with { Path = file }));
        }

        return new OpenedNotebook(root, info, notes, paths, skipped, warnings);
    }

    static NotebookInfo ReadMarker(string root)
    {
        string path = Path.Combine(root, MarkerFile);
        if (!File.Exists(path))
            throw new NotebookException(NotebookProblemKind.NotANotebook, $"'{root}' is not a notebook (no {MarkerFile}).");

        try
        {
            JsonObject marker = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            int schema = marker["schema"]!.GetValue<int>();
            if (schema > Schema)
                throw new NotebookException(NotebookProblemKind.NewerSchema, $"Written by a newer Sanctuary (notebook schema {schema}, this one reads {Schema}).");
            return new NotebookInfo(
                marker["name"]!.GetValue<string>(),
                marker["createdAt"]!.GetValue<DateTimeOffset>());
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException
                                      or NullReferenceException or FormatException or IOException)
        {
            throw new NotebookException(NotebookProblemKind.MarkerUnreadable, $"{MarkerFile} is unreadable: {e.Message}");
        }
    }
}

/* created at 2026-11-04, Wed, 08:25 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
