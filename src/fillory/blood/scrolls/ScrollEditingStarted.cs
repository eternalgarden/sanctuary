/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using Rzeka;
using Sanctuary.Blood.Notes;

namespace Sanctuary.Blood.Scrolls;

// A scroll went into editing: it holds the Scrolls input lease until ScrollEditingEnded.
// The camera will frame it from here (a ScrollFrame joins this then).
public class ScrollEditingStarted : Matter
{
    public NoteId NoteId { get; }

    public ScrollEditingStarted(NoteId noteId) => NoteId = noteId;
}

/* created at 2026-11-11, Wed, 07:23 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
