/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using Rzeka;
using Sanctuary.Blood.Notes;

namespace Sanctuary.Blood.Scrolls;

// A scroll left editing (Escape or a click off it). Later the notebook saves on this.
public class ScrollEditingEnded : Matter
{
    public NoteId NoteId { get; }

    public ScrollEditingEnded(NoteId noteId) => NoteId = noteId;
}

/* created at 2026-11-11, Wed, 07:23 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
