/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using Godot;
using Rzeka;
using Sanctuary.Blood.Startup;
using Sanctuary.Common.Extensions;
using Sanctuary.Common.Interaction;
using Sanctuary.Common.Reactive;

namespace Sanctuary.Forest.Scroll;

// Slice 4a: puts one scroll on every ScrollSpawnPoint once the starting scene is in the tree,
// and marks it interactable. Made-up ids, no note and no browser yet: this only makes the
// scroll exist and be usable (UseRaycaster logs the use).
public partial class ScrollSpawner : Node
{
    static IRzeka rzeka => Ursprung.Rzeka;
    CollectibleDisposable Q { get; set; } = new();

    // The Interactable kind the scrolls forest reacts to.
    public const string ScrollKind = "scroll";

    [Export]
    public PackedScene? ScrollScene { get; set; }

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
    }

    public override void _ExitTree() => Q.Dispose();

    void SpawnAll()
    {
        if (ScrollScene is null)
        {
            GD.PushError("ScrollSpawner: ScrollScene isn't set.");
            return;
        }

        int count = 0;
        foreach (Node node in GetTree().GetNodesInGroup(ScrollSpawnPoint.Group))
        {
            if (node is not ScrollSpawnPoint point)
                continue;

            // A child of the point, so it takes the point's position and facing.
            Node3D scroll = ScrollScene.Instantiate<Node3D>();
            point.AddChild(scroll);
            count++;
            MarkInteractable(scroll, $"debug-{count}");
        }

        rzeka.Whisper($"scrolls: spawned {count}");
    }

    // The collider comes with the scroll scene; the Interactable is added here because its Id
    // will come from the note (a NoteId), which a scene file can't know.
    static void MarkInteractable(Node3D scroll, string id)
    {
        List<CollisionObject3D> bodies = scroll.GetAllNodesOfType<CollisionObject3D>();
        if (bodies.Count == 0)
        {
            GD.PushError($"ScrollSpawner: '{scroll.Name}' has no collider, so it can't be used.");
            return;
        }

        bodies[0].AddChild(new Interactable { Name = "Interactable", Kind = ScrollKind, Id = id });
    }
}

/* created at 2026-11-11, Wed, 06:27 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
