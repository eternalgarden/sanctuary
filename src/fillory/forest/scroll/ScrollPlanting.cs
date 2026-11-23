/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using System.Reactive.Subjects;
using Sanctuary.Blood.Notes;
using Sanctuary.Common.Injection;

namespace Sanctuary.Forest.Scroll;

// Turns a place chosen with the planter into a new note: creates it (empty), has the keeper
// spawn its scroll, and tells the notebook (NoteChanged) so it's kept even if nobody writes
// in it. Not edited straight away: use the scroll to write. Built by ScrollsInstaller.
public sealed class ScrollPlanting(ScrollPlanter planter, ScrollKeeper keeper, IRzeka rzeka)
    : IInitializable,
        IDisposable
{
    CollectibleDisposable Q { get; set; } = new();

    // A Strand: listeners keep mana while this exists.
    readonly Subject<NoteChanged> _planted = new();

    public void Initialize()
    {
        Q += rzeka.Strand(this, _planted.AsObservable());
        planter.Planted += Plant;
    }

    public void Dispose()
    {
        planter.Planted -= Plant;
        Q.Dispose();
        _planted.Dispose();
    }

    void Plant(Placement placement)
    {
        Note note = Note.Create(DateTimeOffset.Now).With(new Body("")).With(placement);
        keeper.Spawn(note);
        rzeka.Whisper($"scrolls: planted {note.Id}");
        _planted.OnNext(new NoteChanged(note));
    }
}

/* created at 2026-11-23, Mon, 17:30 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
