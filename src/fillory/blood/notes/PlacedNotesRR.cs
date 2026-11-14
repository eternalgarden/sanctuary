/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using System.Collections.Immutable;
using System.Text.Json.Serialization;
using Rzeka;

namespace Sanctuary.Blood.Notes;

// "Which notes have a place in the world?", answered by the notebook forest from its live
// copy, so it's current however late it's asked. The scroll keeper asks after NotebookOpened.
// Later: per dimension, and without bodies once browsers load lazily.
public class PlacedNotesRequest : Request { }

public class PlacedNotesResponse : Response<PlacedNotesRequest>
{
    // Whole notes, HTML included: too big and unreadable for Eris, which shows the counts.
    [JsonIgnore]
    public ImmutableArray<Note> Notes { get; }

    public int NoteCount => Notes.Length;

    // Notes without a Placement, which nothing shows yet.
    public int UnplacedCount { get; }

    public PlacedNotesResponse(PlacedNotesRequest request, ImmutableArray<Note> notes, int unplacedCount)
        : base(request, true)
    {
        Notes = notes;
        UnplacedCount = unplacedCount;
    }
}

/* created at 2026-11-13, Fri, 18:49 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
