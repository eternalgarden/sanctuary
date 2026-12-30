/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using Rzeka;

namespace Sanctuary.Blood.Notes;

// Renames a note's file. Only cosmetic: the note itself has no name, its identity is its id.
// Answered by the notebook forest.
public class RenameNoteRequest : Request
{
    public NoteId NoteId { get; }

    // What goes after the date; the notebook replaces what can't be in a filename.
    public string Name { get; }

    public RenameNoteRequest(NoteId noteId, string name)
    {
        NoteId = noteId;
        Name = name;
    }
}

public class RenameNoteResponse : Response<RenameNoteRequest>
{
    // The whole new name (date included), without the extension. Null when it failed.
    public string? FileName { get; }

    // Why it failed, to show to the user.
    public string? Error { get; }

    RenameNoteResponse(RenameNoteRequest request, string? fileName, string? error)
        : base(request, error is null)
    {
        FileName = fileName;
        Error = error;
    }

    public static RenameNoteResponse Renamed(RenameNoteRequest request, string fileName) =>
        new(request, fileName, null);

    public static RenameNoteResponse Failed(RenameNoteRequest request, string error) =>
        new(request, null, error);
}

/* created at 2026-12-30, Wed, 17:11 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
