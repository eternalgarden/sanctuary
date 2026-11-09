# Interaction and provenance: design note

Status: **proposal** (2026-11-03). How the player acts on things in the world (use a scroll,
later open a door, talk to a character) and how they learn where any object came from
(scanning for author / source / licence). Needed before scroll port step 1
(`scroll_states.md`). Input ownership is in `input_module.md`; this note follows its rules.

Source reference: `core/interaction/internal/interaction/InteractionRaycaster.cs`,
`core/input/public/matter/RaycastActionEvoked.cs`.

## What Source did

- A **continuous raycaster** cast from the camera **every frame**, at two ranges (long,
  short), as an observable stream.
- `PlayerRaycaster` combined the latest ray with `InputActionEvoked` (Use or Edit), looked
  for an `IInteractible` on the hit GameObject (a MonoBehaviour interface), asked it
  `TryInteractWithActionType(action, out identity)` and published
  `RaycastActionEvoked(InteractibleHit | UninteractibleHit | NothingHit, action, identity)`.
- **Every interactible filtered that broadcast** for its own identity: each scroll in
  Default state, the character conversation starter, `ScrollReplanter`.

## What to change

| Source | Problem | Neo |
|---|---|---|
| Raycast every frame, twice | Work and a stream nobody needs between clicks | Cast **on demand**, when the action is pressed. Continuous only when something needs hover (later: crosshair highlight, replanter preview) |
| `InputActionEvoked` drives it | Neo has no input-action matter (`input_module.md`, *Decided*) | The interaction forest reads its own InputMap actions, gated on `Freewalk` |
| `IInteractible` MonoBehaviour on the hit object | Needs our C# on every interactable; mods can't ship that | A **data contract** read from metadata (see below) |
| Every interactible filters every result | O(interactables) per click | Matter carries `kind`; only the forest owning that kind reacts, and it looks the target up by id |
| Range enum on the interactible, two casts | Two rays per action | One cast at the longest range; the target's `range` is checked against the hit distance |
| "Uninteractible hit" / "nothing hit" broadcast | Nobody used them | Not published |

## The shape

```
InputMap action (Freewalk only)
  └─▶ interaction forest: one raycast from the camera
        ├─ "use":  hit → InteractableInfo.TryRead(collider) ─▶ Interacted(kind, id, action)
        └─ "scan": hit → Provenance.TryResolve(collider)    ─▶ Scanned(provenance, hit point)

scrolls forest:  Weave<Interacted> where kind == "scroll" → its own scroll by id → start editing
doors forest:    Weave<Interacted> where kind == "door"   → … (later)
scanner UI:      Weave<Scanned>                             → shows author / source / licence (later)
```

The interaction forest owns *finding* things. What happens to them belongs to whoever owns
the kind. Forests never reference each other; the contract readers live in `common`.

## Interactables: a data contract

What the interaction forest needs from a collider is data, not behaviour:

```csharp
// common (Sanctuary.Common.Interaction)
public readonly record struct InteractableInfo(
    string Kind,            // "scroll", "door", "character", …
    string Id,              // unique within its kind; a scroll's NoteId, a door's scene-unique name
    InteractionActions Actions,
    float Range);           // metres from the camera

public static class InteractableMetadata
{
    // Walks up from the hit collider to the first node carrying the contract.
    public static bool TryRead(Node hit, out InteractableInfo info, out Node owner);
    public static void Write(Node node, InteractableInfo info);   // for code that spawns them
}
```

Three ways to put the data on a node, one reader for all of them:

- **Node metadata** (`interactable_kind`, `interactable_id`, `interactable_actions`,
  `interactable_range`): set in code (scrolls spawned at runtime) or in a `.tscn`.
- **glTF extras** in a `.glb`: Godot imports node extras as metadata, so an artist (or a mod
  author) can mark a door in Blender without touching Godot. *Verify on 4.7 how extras land
  (key layout) before relying on it.*
- **An optional `[GlobalClass] Interactable` node** with inspector fields, for our own scenes.
  It only writes the same metadata in `_Ready`; nothing ever checks for the class.

Why data, not a component class every forest depends on:

- **Mods.** Future game environments live in the notebook's `mods/`. A mod can't ship our C#
  classes, and we don't want to run scripts from mods. Metadata and glTF extras are plain
  data that a mod scene can carry.
- **Behaviour stays with its owner.** A door's opening, animation and state belong in a
  doors forest; a scroll's editing in the scrolls forest. The interactable is only an
  address.
- The key strings live in one place (`InteractableMetadata`), so "stringly typed" stays contained.

**Physics layer.** Interactables put their collider on a named layer `interactable`
(layer 5; 3 is `scatter_blocker`, 4 is used by the water area). The use ray masks
**world (layer 1) + interactable**: walls still block it (a scroll behind a wall must not
be usable), and a hit on world geometry simply means nothing usable was hit. Grass and
scatter without collision never get in the way.

### Matter (blood, `Sanctuary.Blood.Interaction`)

`InteractionActions` lives in `common/interaction/` next to `InteractableInfo`, because
`common` may not reference `blood`; `Interacted` uses it from there.

```csharp
public class Interacted : Matter
{
    public string Kind { get; }
    public string Id { get; }
    public InteractionActions Action { get; }
    public Vector3 HitPoint { get; }
}
```

A scroll's interactable is `("scroll", noteId, Use, range)`, written by the scroll when it
spawns. The scrolls forest keeps `Dictionary<NoteId, Scroll>` and calls the scroll directly
(forest-internal). This replaces Source's per-scroll raycast filter.

## Provenance: scanning any object

A planned feature: point at **any** mesh or artwork and learn its author, source and
licence. This is a separate concern from interactables:

- **Anything can be scanned**, including rocks, trees, terrain: not only interactables. The
  scan ray hits everything with collision (and, for objects without collision, see *Open*).
- **Provenance is a fact about the asset, not about the node.** Most art comes from `earth/`
  (third-party); editing every imported scene to tag it is not an option.

So provenance comes from **manifests**, with a per-node override:

```csharp
// common (Sanctuary.Common.Provenance)
public record Provenance(
    string Title, string Author, string? SourceUrl, string? Licence, string? Notes);

public static class ProvenanceResolver
{
    // 1. metadata override on the hit node or an ancestor (or glTF extras)
    // 2. else: nearest ancestor with a SceneFilePath → manifest lookup by that path
    // 3. else: unknown
    public static bool TryResolve(Node hit, out Provenance provenance);
}
```

- **Manifest per asset folder** (e.g. `earth/<pack>/provenance.json`) mapping files or
  globs to a `Provenance`. Written once per pack when it's added, next to its licence file.
  Instanced scenes and imported `.glb` files keep their `SceneFilePath`, so a hit on any
  child mesh finds the asset it came from.
- **Mods ship their own manifest** in their folder under the notebook's `mods/`.
- **Overrides** (metadata `provenance_*`, or glTF extras) for one-off objects and for
  things placed by code.
- First-party work (`moon/`) gets a manifest too, so scanning our own things credits us.

Matter: `Scanned(Provenance?, Vector3 hitPoint)`, published by the interaction forest;
`null` means "unknown origin", which the scanner UI can show as such.

## Input

Following `input_module.md`: no input-action matter; the interaction forest reads its own
InputMap actions in `_UnhandledInput`, only in `Freewalk`, and marks the event handled when
it acts.

- `interact_use`: left mouse button and E (Source's Use).
- `interact_scan`: later, binding to decide.

Using a scroll makes the scroll take the `Scrolls` lease; from then on Freewalk listeners
(including this one) stay quiet. Escape inside the scroll is the scroll's own business
(`input_module.md`, *Escape in a focused scroll*).

## Layering

- `common/interaction/` — `InteractableInfo`, `InteractableMetadata` (read/write), the
  `Interactable` node.
- `common/provenance/` — `Provenance`, `ProvenanceResolver`, manifest loading.
- `blood/interaction/` — `Interacted`, `Scanned`.
- `forest/interaction/` — the forest: listens for the actions, casts, publishes.
- A raycast **fairy** (`IRaycasterFairy`) only once something else needs to query rays
  synchronously (replanter preview, hover). Until then the cast is a few lines in the forest.

## Step 1 scope

**In code (2026-11-04):** `common/interaction/` (`Interactable`, `InteractableMetadata`, `InteractableInfo`), `blood/interaction/Interacted.cs`,
`forest/interaction/UseRaycaster.cs` (a node in `Fillory.tscn`), the `interact_use` action
and layer 5 `interactable`. `Interacted` is published through one Strand, so listeners have
mana while the forest exists. Test object: `sandbox/research_interaction/interactable_box.tscn`.

`interact_use` + interactables + `Interacted`, with scrolls as the only kind. Provenance,
scanning, doors and the fairy come later; the contract is already
shaped for them.

## Open

- **Ray origin**: camera centre (crosshair) in Freewalk, as Source. Any case for the mouse
  position (Freewalk captures the mouse, so probably not)?
- **Use range** for scrolls (Source: long vs short ranges). One default, per-kind override?
- **Scanning objects without collision** (grass, decals, particles, distant meshes): a
  second pass against visual bounds (`VisualInstance3D` AABBs), or only collision for now?
- **Manifest format**: JSON next to each pack's licence; file paths or globs; what fields
  are required (licence and author at least?).
- **Mixed assets**: a scene built from several packs (a house with third-party furniture)
  resolves to the nearest instanced scene, i.e. the piece hit. Good enough?
- **Ids for interactables in static scenes** (doors): scene-unique node name, or an explicit
  id in metadata? Matters once door state is persisted per notebook.
- **glTF extras on 4.7**: confirm the metadata key layout before artists rely on it. Godot
  (4.3+) is believed to import extras as one `extras` dictionary in metadata, not as
  separate entries; if so, `InteractableMetadata.TryRead` must also look inside it.
- **Eris and Godot types.** `Interacted.HitPoint` showed blank in Eris: `Vector3` keeps its
  data in fields, and the dev server only wrote properties. Fixed in the `rzeka` repo with
  `IncludeFields = true` (not committed yet; reaches Neo with the next Rzeka.Dev release).
  Later, when a real case appears: host-supplied JSON converters
  (`EnableDevServer(port, converters)`), with Neo's Godot converters in `common/reactive/`.
  Triggers: a `Color` in matter (its computed `H`/`S`/`V`/`R8`… properties make it noisy),
  wanting a `Node` shown as its path instead of `[JsonIgnore]`, or compact domain ids
  (`NoteId` as a plain guid). The same list could serve crash reporting.
