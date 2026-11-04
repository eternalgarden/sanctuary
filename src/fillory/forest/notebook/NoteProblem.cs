/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

namespace Sanctuary.Forest.Notebook;

public enum NoteProblemKind
{
    // The file was skipped.
    Unreadable,         // couldn't be read from disk (permissions, IO)
    NotANote,           // no sanctuary-note block: some other html file
    Malformed,          // has the block, but it isn't a valid note
    NewerSchema,        // written by a newer Sanctuary
    NeedsMigration,     // older schema, no migration for it yet
    DuplicateId,        // same id as a file loaded before it (a copy)

    // The note loaded, with something off.
    ElementDropped,     // an element without a kind; can't be kept
    ElementKeptAsUnknown, // a known kind with a bad shape; kept raw, survives a save
    DuplicateElement,   // a second element of the same kind; ignored
}

// Path is relative to the notebook root. The codec doesn't know paths and leaves it empty;
// the notebook fills it in.
public sealed record NoteProblem(string Path, NoteProblemKind Kind, string Message);

public sealed class NoteFormatException(NoteProblemKind kind, string message) : Exception(message)
{
    public NoteProblemKind Kind { get; } = kind;
}

/* created at 2026-11-04, Wed, 08:52 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
