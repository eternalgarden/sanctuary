/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using Rzeka;

namespace Sanctuary.Blood.Notes;

// The user wants to see a note's file in the system's file manager.
public class NoteFileShowRequested : Matter
{
    public NoteId NoteId { get; }

    public NoteFileShowRequested(NoteId noteId) => NoteId = noteId;
}

/* created at 2026-12-30, Wed, 17:11 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
