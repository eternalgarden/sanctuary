/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using Godot;
using Rzeka;
using Sanctuary.Blood.Interaction;
using Sanctuary.Blood.Notes;
using Sanctuary.Blood.Startup;
using Sanctuary.Common.Extensions;
using Sanctuary.Common.Interaction;
using Sanctuary.Common.Reactive;

namespace Sanctuary.Forest.Scroll;

// The scroll forest's one node. Puts a scroll on every ScrollSpawnPoint once the starting
// scene is in the tree, and routes uses of scrolls to them: one Weave for all scrolls, then a
// lookup by id (interaction.md). Made-up notes for now; they come from the notebook later.
public partial class ScrollKeeper : Node
{
    static IRzeka rzeka => Ursprung.Rzeka;
    CollectibleDisposable Q { get; set; } = new();

    // The Interactable kind this forest reacts to.
    public const string ScrollKind = "scroll";

    [Export]
    public PackedScene? ScrollScene { get; set; }

    // Every spawned scroll starts with this until notes come from the notebook.
    const string DebugBody = "<h1>A scroll</h1><p>Use it, write, then press Escape.</p>";

    // Keyed by the Interactable's Id, which is the note id as text.
    readonly Dictionary<string, Scroll> _scrolls = [];

    public override void _Ready()
    {
        // CanPlayerSpawn means the starting scene is attached, so its spawn points are in the
        // tree. FilloryLoadState is [HasState], so this also works if it already happened.
        Q += rzeka.Weave<FilloryLoadState>(
            this,
            states =>
                states
                    .Where(s => s.LoadInfo.CanPlayerSpawn)
                    .Take(1)
                    .Subscribe(onNext: _ => SpawnAll(), onError: err => rzeka.Whisper(err))
        );

        Q += rzeka.Weave<Interacted>(
            this,
            uses =>
                uses.Where(u => u.Kind == ScrollKind && u.Action == InteractionActions.Use)
                    .Subscribe(onNext: OnUsed, onError: err => rzeka.Whisper(err))
        );
    }

    public override void _ExitTree() => Q.Dispose();

    void OnUsed(Interacted use)
    {
        if (_scrolls.TryGetValue(use.Id, out Scroll? scroll) && IsInstanceValid(scroll))
            scroll.BeginEditing(use);
        else
            rzeka.Whisper($"scrolls: used '{use.Id}', which isn't one of ours");
    }

    void SpawnAll()
    {
        if (ScrollScene is null)
        {
            GD.PushError("ScrollKeeper: ScrollScene isn't set.");
            return;
        }

        foreach (Node node in GetTree().GetNodesInGroup(ScrollSpawnPoint.Group))
        {
            if (node is not ScrollSpawnPoint point)
                continue;

            Scroll scroll = ScrollScene.Instantiate<Scroll>();
            scroll.Note = Note.Create(DateTimeOffset.Now).With(new Body(DebugBody));
            string id = scroll.NoteId.ToString();
            // A child of the point, so it takes the point's position and facing.
            point.AddChild(scroll);
            if (MarkInteractable(scroll, id))
                _scrolls[id] = scroll;
        }

        rzeka.Whisper($"scrolls: spawned {_scrolls.Count}");
    }

    // The collider comes with the scroll scene; the Interactable is added here because its Id
    // is the note's, which a scene file can't know.
    static bool MarkInteractable(Scroll scroll, string id)
    {
        List<CollisionObject3D> bodies = scroll.GetAllNodesOfType<CollisionObject3D>();
        if (bodies.Count == 0)
        {
            GD.PushError($"ScrollKeeper: '{scroll.Name}' has no collider, so it can't be used.");
            return false;
        }

        bodies[0].AddChild(new Interactable { Name = "Interactable", Kind = ScrollKind, Id = id });
        return true;
    }
}

/* created at 2026-11-11, Wed, 06:27 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
