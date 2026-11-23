/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using System.Reactive.Subjects;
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

    [Export]
    public PackedScene? ScrollScene { get; set; }

    // The scroll's bare mesh, shown as the planter's ghost.
    [Export]
    public PackedScene? GhostScene { get; set; }

    // A fresh note on a ScrollSpawnPoint starts with this.
    const string DebugBody = "<h1>A scroll</h1><p>Use it, write, then press Escape.</p>";

    // Keyed by the Interactable's Id, which is the note id as text.
    readonly Dictionary<string, Scroll> _scrolls = [];

    // All scrolls live under this, at their note's Placement. A Node3D under a plain Node sits
    // at the world origin, so a scroll's local transform is its world transform.
    Node3D _placed = null!;

    // A planted note goes to the notebook as a change, so it's kept (saved on quit, or when
    // edited) even if nobody writes in it. A Strand: listeners keep mana while this exists.
    readonly Subject<NoteChanged> _planted = new();

    public override void _Ready()
    {
        _placed = new Node3D { Name = "placed_scrolls" };
        AddChild(_placed);

        Q += rzeka.Strand(this, _planted.AsObservable());
        ScrollPlanter planter = new() { Name = "planter", GhostScene = GhostScene };
        planter.Planted += Plant;
        AddChild(planter);

        // A startup step: the player spawns only after it clears, so scrolls never pop in
        // around them. Needs the starting scene (CanScrollsSpawn: its spawn points are in the
        // tree) and an open notebook, then asks the notebook for its placed notes. "Ready"
        // only means placed; browsers load lazily later. Both inputs are [HasState], so this
        // works whichever arrives first.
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
                    // An Ask's response isn't stamped automatically (only the Loom's own
                    // inputs are), so it's stamped here.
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

    public override void _ExitTree()
    {
        Q.Dispose();
        _planted.Dispose();
    }

    // A new, empty note where the player placed it. Not edited straight away: use it to write.
    void Plant(Placement placement)
    {
        Note note = Note.Create(DateTimeOffset.Now).With(new Body("")).With(placement);
        Spawn(note);
        rzeka.Whisper($"scrolls: planted {note.Id}");
        _planted.OnNext(new NoteChanged(note));
    }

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

        foreach (Note note in placed.Notes)
            Spawn(note);

        // An empty notebook (the first run) gets a fresh note on every spawn point. It's only
        // written once edited, so until then each start offers new ones.
        if (_scrolls.Count == 0)
            foreach (Node node in GetTree().GetNodesInGroup(ScrollSpawnPoint.Group))
                if (node is ScrollSpawnPoint point)
                    Spawn(
                        Note.Create(DateTimeOffset.Now)
                            .With(new Body(DebugBody))
                            .With(
                                new Placement(
                                    point.GlobalPosition,
                                    point.GlobalBasis.GetRotationQuaternion()
                                )
                            )
                    );

        rzeka.Whisper($"scrolls: spawned {_scrolls.Count}, {placed.UnplacedCount} notes have no place yet");
        return null;
    }

    void Spawn(Note note)
    {
        Placement placement = note.Get<Placement>()!;
        Scroll scroll = ScrollScene!.Instantiate<Scroll>();
        scroll.Note = note;
        // After its note, so the Remote tree and the logs say which note each scroll is:
        // scroll_3f2a91c4, the start of the id Eris and the Interactable show.
        scroll.Name = $"scroll_{note.Id.ToString()[..8]}";
        // Before AddChild, so the scroll is already in place when its _Ready runs.
        scroll.Transform = new Transform3D(new Basis(placement.Rotation), placement.Position);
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

        bodies[0].AddChild(new Interactable { Name = "Interactable", Kind = ScrollKind, Id = id });
        return true;
    }
}

/* created at 2026-11-11, Wed, 06:27 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
