/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using Rzeka;
using Sanctuary.Blood.Notes;

namespace Sanctuary.Blood.Scrolls;

// The editor button on a note being edited was pressed: open the editor UI, or close it.
public class ScrollEditorToggleRequested : Matter
{
    public NoteId NoteId { get; }

    public ScrollEditorToggleRequested(NoteId noteId) => NoteId = noteId;
}

/* created at 2026-12-28, Mon, 21:04 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
