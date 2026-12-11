/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using System.Reactive.Subjects;
using Sanctuary.Blood.Notes;
using Sanctuary.Common.Injection;
using Sanctuary.Common.Interaction;

namespace Sanctuary.Forest.Scroll;

// Moving a scroll (Source's ScrollReplanter): when R is held at a scroll, has the planter move
// it; when it's put down, gives its note the new Placement and tells the notebook
// (NoteChanged), so the new spot is saved. Built by ScrollsInstaller.
public sealed class ScrollReplanting(ScrollPlanter planter, ScrollKeeper keeper, IRzeka rzeka)
    : IInitializable,
        IDisposable
{
    CollectibleDisposable Q { get; set; } = new();

    // A Strand: listeners keep mana while this exists.
    readonly Subject<NoteChanged> _moved = new();

    public void Initialize()
    {
        Q += rzeka.Strand(this, _moved.AsObservable());
        planter.MoveRequested += OnMoveRequested;
        planter.Moved += OnMoved;
    }

    public void Dispose()
    {
        planter.MoveRequested -= OnMoveRequested;
        planter.Moved -= OnMoved;
        Q.Dispose();
        _moved.Dispose();
    }

    // Other kinds that allow Move aren't ours; the planter logs that nobody took them.
    void OnMoveRequested(Interactable target)
    {
        if (target.Kind == ScrollKeeper.ScrollKind && keeper.TryGet(target.Id, out Scroll? scroll))
            planter.BeginMoving(scroll);
    }

    // The scroll's own note changes too, so its later edits keep the new place instead of
    // writing the old one back.
    void OnMoved(Node3D node, Placement placement)
    {
        if (node is not Scroll scroll)
            return;

        scroll.Note = scroll.Note.With(placement);
        rzeka.Whisper($"scrolls: moved {scroll.Note.Id}");
        _moved.OnNext(new NoteChanged(scroll.Note));
    }
}

/* created at 2026-11-23, Mon, 17:40 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
