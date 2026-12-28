/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using System.Diagnostics.CodeAnalysis;
using Sanctuary.Blood.Interaction;
using Sanctuary.Blood.Notes;
using Sanctuary.Blood.Startup;
using Sanctuary.Common.Extensions;
using Sanctuary.Common.Interaction;
using Sanctuary.Common.Reactive;

namespace Sanctuary.Forest.Scroll;

// The scroll forest's one node. Once the starting scene is in the tree and the notebook is
// open, it spawns a scroll for every note that has a place in the world, and routes uses of
// scrolls to them: one Weave for all scrolls, then a lookup by id (interaction.md).
public partial class ScrollKeeper : Node
{
    static IRzeka rzeka => Ursprung.Rzeka;
    CollectibleDisposable Q { get; set; } = new();

    // The Interactable kind this forest reacts to.
    public const string ScrollKind = "scroll";

    // How far a scroll floats above the ground, in metres.
    const float GroundOffset = 0.15f;

    [Export]
    public PackedScene? ScrollScene { get; set; }

    // Keyed by the Interactable's Id, which is the note id as text.
    readonly Dictionary<string, Scroll> _scrolls = [];

    // All scrolls live under this, at their note's Placement. A Node3D under a plain Node sits
    // at the world origin, so a scroll's local transform is its world transform.
    Node3D _placed = null!;

    public override void _Ready()
    {
        _placed = new Node3D { Name = "placed_scrolls" };
        AddChild(_placed);

        // A startup step: the player spawns only after it clears, so scrolls never pop in
        // around them. Needs the starting scene (CanScrollsSpawn: the world they stand in) and
        // an open notebook, then asks the notebook for its placed notes. "Ready"
        // only means placed; browsers load lazily later. Both inputs are [HasState], so this
        // works whichever arrives first.
        // Future:
        // This will be changing as at some point we obviously won't be spawning all notes existing
        // in the notebook at once.
        Q += rzeka.Loom<FilloryLoadState, NotebookOpened, StartupStepReached>(
            this,
            (states, opened) =>
                states
                    .Where(s => s.LoadInfo.CanScrollsSpawn)
                    .CombineLatestMatter(opened)
                    .Take(1)
                    .SelectMany(t =>
                        rzeka.Ask<PlacedNotesRequest, PlacedNotesResponse>(
                            this,
                            new PlacedNotesRequest().WithCircumstances(t.Item2)
                        )
                    )
                    .Select(placed =>
                        (
                            SpawnAll(placed) is string problem
                                ? new StartupStepReached(StartupStep.ScrollsPlaced, false, problem)
                                : new StartupStepReached(StartupStep.ScrollsPlaced, true)
                        ).WithCircumstances(placed)
                    )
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

    // Null when it went fine, otherwise what went wrong (shown on the startup screen).
    string? SpawnAll(PlacedNotesResponse placed)
    {
        if (ScrollScene is null)
            return "ScrollKeeper: ScrollScene isn't set.";

        // An empty notebook spawns nothing: new scrolls are planted (ScrollPlanter).
        foreach (Note note in placed.Notes)
            Spawn(note);

        rzeka.Whisper($"scrolls: spawned {_scrolls.Count}, {placed.UnplacedCount} notes have no place yet");
        return null;
    }

    // The scroll with this Interactable Id (the note id as text), if it's still here.
    public bool TryGet(string id, [NotNullWhen(true)] out Scroll? scroll) =>
        _scrolls.TryGetValue(id, out scroll) && IsInstanceValid(scroll);

    // Where a scroll with this Placement stands; ScrollPlanter uses it for its ghost and for
    // moving. The Placement itself stays on the ground, so changing GroundOffset moves every
    // note, including saved ones.
    public static Transform3D StandAt(Placement placement) =>
        new(new Basis(placement.Rotation), placement.Position + Vector3.Up * GroundOffset);

    // Also used by ScrollPlanting for a freshly planted note.
    public void Spawn(Note note)
    {
        Placement placement = note.Get<Placement>()!;
        Scroll scroll = ScrollScene!.Instantiate<Scroll>();
        scroll.Note = note;
        // After its note, so the Remote tree and the logs say which note each scroll is:
        // scroll_3f2a91c4, the start of the id Eris and the Interactable show.
        scroll.Name = $"scroll_{note.Id.ToString()[..8]}";
        // Before AddChild, so the scroll is already in place when its _Ready runs.
        scroll.Transform = StandAt(placement);
        _placed.AddChild(scroll);

        string id = note.Id.ToString();
        if (MarkInteractable(scroll, id))
            _scrolls[id] = scroll;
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

        bodies[0]
            .AddChild(
                new Interactable
                {
                    Name = "Interactable",
                    Kind = ScrollKind,
                    Id = id,
                    Actions = InteractionActions.Use | InteractionActions.Move,
                }
            );
        return true;
    }
}

/* created at 2026-11-11, Wed, 06:27 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
