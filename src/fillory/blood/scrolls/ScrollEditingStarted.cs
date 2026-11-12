/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using Sanctuary.Blood.Notes;
using Sanctuary.Common.Framing;

namespace Sanctuary.Blood.Scrolls;

// A scroll went into editing: it holds the Scrolls input lease until ScrollEditingEnded.
// The camera frames it from Frame.
public class ScrollEditingStarted : Matter
{
    public NoteId NoteId { get; }
    public ScrollFrame Frame { get; }

    public ScrollEditingStarted(NoteId noteId, ScrollFrame frame)
    {
        NoteId = noteId;
        Frame = frame;
    }
}

/* created at 2026-11-11, Wed, 07:23 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
