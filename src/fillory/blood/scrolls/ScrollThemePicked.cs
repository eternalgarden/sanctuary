/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using Rzeka;
using Sanctuary.Blood.Notes;

namespace Sanctuary.Blood.Scrolls;

// A theme was chosen in the editor UI for the note being edited. Its scroll applies it.
public class ScrollThemePicked : Matter
{
    public NoteId NoteId { get; }
    public ThemeRef Theme { get; }

    public ScrollThemePicked(NoteId noteId, ThemeRef theme)
    {
        NoteId = noteId;
        Theme = theme;
    }
}

/* created at 2026-12-28, Mon, 23:25 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
