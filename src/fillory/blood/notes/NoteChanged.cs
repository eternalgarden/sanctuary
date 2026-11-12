/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using Rzeka;

namespace Sanctuary.Blood.Notes;

// A note's content changed: the whole note as it is now. Published by the scroll that shows
// it (per keystroke while editing); the notebook forest keeps its own copy and decides when
// to save (note_persistence.md, "Data flow").
public class NoteChanged : Matter
{
    public Note Note { get; }

    public NoteChanged(Note note) => Note = note;
}

/* created at 2026-11-12, Thu, 14:33 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
