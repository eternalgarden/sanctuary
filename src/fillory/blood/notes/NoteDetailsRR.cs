/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using Rzeka;

namespace Sanctuary.Blood.Notes;

// What the editor UI shows about a note besides its content. Answered by the notebook
// forest, the only one that knows files. Unsuccessful when the notebook has no such note.
public class NoteDetailsRequest : Request
{
    public NoteId NoteId { get; }

    public NoteDetailsRequest(NoteId noteId) => NoteId = noteId;
}

public class NoteDetailsResponse : Response<NoteDetailsRequest>
{
    public DateTimeOffset CreatedAt { get; }

    // Without the extension. Null until the note is saved for the first time.
    public string? FileName { get; }

    // As stored on the note; null when it has none.
    public ThemeRef? Theme { get; }

    public NoteDetailsResponse(NoteDetailsRequest request)
        : base(request, false) { }

    public NoteDetailsResponse(
        NoteDetailsRequest request,
        DateTimeOffset createdAt,
        string? fileName,
        ThemeRef? theme
    )
        : base(request, true)
    {
        CreatedAt = createdAt;
        FileName = fileName;
        Theme = theme;
    }
}

/* created at 2026-12-28, Mon, 21:04 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
