/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using Sanctuary.Blood.Notes;

namespace Sanctuary.Forest.Notebook;

// Thrown by the codec for a file it has to skip; the notebook turns it into a NoteProblem.
public sealed class NoteFormatException(NoteProblemKind kind, string message) : Exception(message)
{
    public NoteProblemKind Kind { get; } = kind;
}

/* created at 2026-11-14, Sat, 12:33 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
