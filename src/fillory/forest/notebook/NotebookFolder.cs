/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Sanctuary.Blood.Notes;

namespace Sanctuary.Forest.Notebook;

public sealed record NotebookInfo(string Name, DateTimeOffset CreatedAt);

public enum NotebookProblemKind
{
    NotANotebook, // Open: no marker file in the folder
    MarkerUnreadable, // Open: the marker exists but can't be read or parsed
    NewerSchema, // Open: written by a newer Sanctuary
    FolderNotEmpty, // Create: a new notebook needs an empty folder
    NameMissing, // Create: blank name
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
    IReadOnlyList<NoteProblem> Warnings
);

// The notebook on disk. Plain .NET (no engine), so it can be tested outside Godot.
// Opening only reads: it never changes, moves or re-ids a file.
public static partial class NotebookFolder
{
    public const string MarkerFile = "sanctuary.json";
    public const string NotesDir = "notes";
    public const int Schema = 1;

    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    // Makes a new notebook in an empty (or not yet existing) folder.
    public static OpenedNotebook Create(string root, string name, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new NotebookException(
                NotebookProblemKind.NameMissing,
                "A notebook needs a name."
            );
        if (Directory.Exists(root) && Directory.EnumerateFileSystemEntries(root).Any())
            throw new NotebookException(
                NotebookProblemKind.FolderNotEmpty,
                $"'{root}' is not empty; a new notebook needs an empty folder."
            );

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
        foreach (
            string file in files
                .Select(f => Path.GetRelativePath(root, f))
                .Order(StringComparer.Ordinal)
        )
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
                skipped.Add(
                    new NoteProblem(
                        file,
                        NoteProblemKind.DuplicateId,
                        $"Same id as '{first}' ({id}); only that one was loaded."
                    )
                );
                continue;
            }
            notes[id] = note;
            paths[id] = file;
            warnings.AddRange(noteWarnings.Select(w => w with { Path = file }));
        }

        return new OpenedNotebook(root, info, notes, paths, skipped, warnings);
    }

    // Writes one note and returns the path it was written to, relative to root.
    // An existing note (path known from Open or an earlier save) keeps its path: filenames are
    // cosmetic and only change through RenameNote. A new note (path null) gets
    // notes/<year>/<yyMMdd>_<first-words>.html, with -2, -3, … on a clash.
    // Atomic: a temp file in the same folder, flushed to disk, then renamed over the target,
    // so a crash leaves either the old note or the new one, never half of one.
    public static string SaveNote(string root, NoteFile file, string? path)
    {
        path ??= NewNotePath(root, file.Note);
        string full = Path.Combine(root, path);
        string dir = Path.GetDirectoryName(full)!;
        Directory.CreateDirectory(dir);

        // Not *.html, so Open never mistakes a leftover temp file for a note.
        string temp = Path.Combine(dir, $".{Path.GetFileName(full)}.{Guid.NewGuid():N}.tmp");
        try
        {
            using (FileStream stream = new(temp, FileMode.CreateNew, System.IO.FileAccess.Write))
            {
                byte[] bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(
                    NoteCodec.Write(file)
                );
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temp, full, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp))
                File.Delete(temp);
        }
        return path;
    }

    // Renames a note's file to <yyMMdd>_<name>.html in the folder it's in, and returns the new
    // path, relative to root. Null when another file has that name already, or when nothing of
    // the name can be used; never overwrites.
    public static string? RenameNote(string root, Note note, string path, string name)
    {
        const int maxLength = 80;
        string safe = Unsafe().Replace(name.Normalize(NormalizationForm.FormC), "_").Trim('_');
        safe = FirstTextElements(safe, maxLength);
        if (safe.Length == 0)
            return null;

        string target = Path.Combine(
            Path.GetDirectoryName(path)!,
            $"{note.CreatedAt:yyMMdd}_{safe}.html"
        );
        if (target == path)
            return path;

        // Changing only upper/lowercase: on Windows and macOS the "other" file is this one.
        bool sameButCase = string.Equals(target, path, StringComparison.OrdinalIgnoreCase);
        if (!sameButCase && File.Exists(Path.Combine(root, target)))
            return null;

        File.Move(Path.Combine(root, path), Path.Combine(root, target));
        return target;
    }

    static string NewNotePath(string root, Note note)
    {
        DateTimeOffset at = note.CreatedAt;
        string dir = Path.Combine(NotesDir, at.Year.ToString("D4"));
        string stem = $"{at:yyMMdd}_{Slug(note.Get<Body>()?.Html ?? "")}";

        string path = Path.Combine(dir, stem + ".html");
        for (int n = 2; File.Exists(Path.Combine(root, path)); n++)
            path = Path.Combine(dir, $"{stem}_{n}.html");
        return path;
    }

    // The first few words of the note's text, for a human browsing the folder. Letters and
    // digits of any script are kept, so it stays readable in Polish; everything else is a
    // separator, which also keeps out characters Windows forbids in filenames.
    //
    // Walkthrough, for the body "<p>Zażółć <b>gęślą</b> jaźń 🌊 &amp; more</p>":
    //   1. tags → spaces       " Zażółć  gęślą  jaźń 🌊 &amp; more "
    //   2. entities decoded    " Zażółć  gęślą  jaźń 🌊 & more "
    //   3. NFC + lowercase     " zażółć  gęślą  jaźń 🌊 & more "
    //   4. split on non-words  ["", "zażółć", "gęślą", "jaźń", "more", ""]
    //   5. join with '_'       "zażółć_gęślą_jaźń_more"
    static string Slug(string html)
    {
        // Filenames stay short: at most 5 words, and the slug never grows past 40 characters.
        const int maxWords = 5,
            maxLength = 40;

        // 1. Remove the HTML tags. Each tag becomes a space rather than nothing, so
        //    "<p>one</p><p>two</p>" reads as "one two" and not as the single word "onetwo".
        string text = Tag().Replace(html, " ");

        // 2. Turn HTML entities back into the characters they stand for: "&amp;" → "&",
        //    "&nbsp;" → a no-break space, "&#261;" → "ą". This runs after step 1 on purpose:
        //    text the user typed as "&lt;b&gt;" decodes to "<b>" only now, too late to be
        //    mistaken for a tag and removed.
        text = WebUtility.HtmlDecode(text);

        // 3. Unicode can write "ż" two ways: as one character (precomposed), or as "z" followed
        //    by a separate combining dot. Both look identical, but without this step the same
        //    words could give two different filenames, and the two-character form would use up
        //    more of the length limit. FormC (NFC) merges every such pair into the single
        //    precomposed character whenever one exists.
        text = text.Normalize(NormalizationForm.FormC);

        // Lowercase with the invariant culture, not the machine's: under a Turkish locale,
        // ToLower() turns "I" into a dotless "ı", so the same note would get a different
        // filename on a different computer.
        text = text.ToLowerInvariant();

        // 4. Split wherever there is a run of characters that are neither a letter (\p{L}, any
        //    script: Latin, Polish, Cyrillic, Japanese…), a mark (\p{M}) nor a digit (\p{N}).
        //    Marks are the accents and vowel signs that sit on a letter and have no
        //    precomposed form: Hebrew vowel points, Arabic short vowels, the vowel signs of
        //    Hindi and Thai. They belong to the word, so "हिन्दी" stays whole. Spaces,
        //    punctuation, emoji and the characters Windows forbids in filenames
        //    (\ / : * ? " < > |) are all separators, so none of them reaches the filename.
        //    Text that starts or ends with a separator yields empty strings at the ends of
        //    the array; they are skipped below.
        string[] parts = NonWord().Split(text);

        // 5. Glue the words together with '_', stopping at the first word that would break a limit.
        StringBuilder slug = new();
        int words = 0;
        foreach (string word in parts)
        {
            // Empty strings from step 4, not real words.
            if (word.Length == 0)
                continue;

            // The first word has the whole limit to itself. Every later word also needs one
            // character for the '_' in front of it.
            int room = slug.Length == 0 ? maxLength : maxLength - slug.Length - 1;

            // A first word too long for the limit is cut instead of dropped. Chinese, Japanese
            // and Thai put no spaces between words, so a whole sentence up to the next
            // punctuation arrives here as one "word"; so does a long pasted link.
            if (slug.Length == 0 && word.Length > room)
            {
                slug.Append(FirstTextElements(word, room));
                break;
            }

            // Stop at the word cap, or before a later word that doesn't fit. Later words are
            // never cut, so a name doesn't end in half a word when it doesn't have to.
            if (words == maxWords || word.Length > room)
                break;

            // A '_' goes between words, never before the first.
            if (slug.Length > 0)
                slug.Append('_');
            slug.Append(word);
            words++;
        }

        // When nothing is left (an empty note, or one with only emoji or punctuation), use
        // "note", so the filename is "261104_note.html" and not "261104_.html".
        return slug.Length > 0 ? slug.ToString() : "note";
    }

    // The longest start of `word` that fits in `maxLength` UTF-16 units, cut only between
    // whole user-visible characters. A "text element" is one such character together with
    // its marks: "हि" is "ह" plus a vowel sign, and cutting between the two would leave a
    // broken letter at the end of the filename. StringInfo walks the word one text element
    // at a time, and the loop stops before the first element that doesn't fit.
    static string FirstTextElements(string word, int maxLength)
    {
        TextElementEnumerator elements = StringInfo.GetTextElementEnumerator(word);
        int end = 0;
        while (elements.MoveNext())
        {
            int next = elements.ElementIndex + elements.GetTextElement().Length;
            if (next > maxLength)
                break;
            end = next;
        }
        return word[..end];
    }

    // An HTML tag: "<", then any characters except ">", then ">". This matches <p>, </b> and
    // <a href="…">. It isn't a full HTML parser (a ">" inside an attribute value ends the
    // match early), but the slug only needs to look right, so that is good enough.
    [GeneratedRegex("<[^>]*>")]
    private static partial Regex Tag();

    // One or more characters in a row that are neither a letter (\p{L}), a mark (\p{M}) nor a
    // digit (\p{N}). [^…] means "not one of these". The "+" makes a whole run, such as " 🌊 & ",
    // count as a single separator, so the slug never gets a double "__".
    [GeneratedRegex(@"[^\p{L}\p{M}\p{N}]+")]
    private static partial Regex NonWord();

    // Like NonWord, but keeps '_' and '-', which a chosen name may contain.
    [GeneratedRegex(@"[^\p{L}\p{M}\p{N}_-]+")]
    private static partial Regex Unsafe();

    static NotebookInfo ReadMarker(string root)
    {
        string path = Path.Combine(root, MarkerFile);
        if (!File.Exists(path))
            throw new NotebookException(
                NotebookProblemKind.NotANotebook,
                $"'{root}' is not a notebook (no {MarkerFile})."
            );

        try
        {
            JsonObject marker = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            int schema = marker["schema"]!.GetValue<int>();
            if (schema > Schema)
                throw new NotebookException(
                    NotebookProblemKind.NewerSchema,
                    $"Written by a newer Sanctuary (notebook schema {schema}, this one reads {Schema})."
                );
            return new NotebookInfo(
                marker["name"]!.GetValue<string>(),
                marker["createdAt"]!.GetValue<DateTimeOffset>()
            );
        }
        catch (Exception e)
            when (e
                    is JsonException
                        or InvalidOperationException
                        or NullReferenceException
                        or FormatException
                        or IOException
            )
        {
            throw new NotebookException(
                NotebookProblemKind.MarkerUnreadable,
                $"{MarkerFile} is unreadable: {e.Message}"
            );
        }
    }
}

/* created at 2026-11-04, Wed, 08:25 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
