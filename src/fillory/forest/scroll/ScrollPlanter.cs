/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using Sanctuary.Blood.Input;
using Sanctuary.Blood.Notes;
using Sanctuary.Common.Extensions;
using Sanctuary.Common.Interaction;
using Sanctuary.Common.Reactive;

namespace Sanctuary.Forest.Scroll;

// Putting things in the world, as Source's planter (gate mode) and ScrollReplanter did, in one
// place. Owns interact_plant (R) in Freewalk:
//  - tap R: a ghost follows where you look; a click places a new one (Planted).
//  - hold R (HoldSeconds) while looking at an Interactable that allows Move: MoveRequested;
//    whoever owns that kind answers with BeginMoving(node), the node follows where you look,
//    a click puts it down (Moved).
// Escape or R cancels either; a moved node goes back where it was. Holds the Planter input
// lease meanwhile; the player still walks and looks, which is how it's aimed.
//
// It only answers "where?". What a placement means is up to the listeners (ScrollPlanting,
// ScrollReplanting). Written so other kinds could use it; then it leaves the scroll forest.
public partial class ScrollPlanter : Node
{
    static IRzeka rzeka => Ursprung.Rzeka;
    CollectibleDisposable Q { get; set; } = new();

    // How far ahead something can be placed.
    const float MaxDistance = 30f;

    // How far the "what am I holding R at" ray reaches (each target's own Range also applies).
    const float MaxPickDistance = 10f;

    // World geometry (layer 1) only: things stand on the ground, never on each other.
    const uint GroundMask = 1u << 0;

    // Walls block the pick ray, as they block the use ray.
    const uint PickMask = (1u << 0) | (1u << ((int)Interactable.PhysicsLayer - 1));

    // The ray points this many degrees below where the camera looks, so the ghost lands on the
    // ground in front of the player rather than on the horizon (Source's PlanterXAngle).
    [Export(PropertyHint.Range, "0,45,1,suffix:°")]
    public float TiltDegrees { get; set; } = 20f;

    // How long R is held before it means "move" rather than "new".
    [Export(PropertyHint.Range, "0.2,2,0.05,suffix:s")]
    public float HoldSeconds { get; set; } = 0.5f;

    // The scroll's mesh without the scroll (no browser, no collider).
    [Export]
    public PackedScene? GhostScene { get; set; }

    // Where the player chose to place a new one.
    public event Action<Placement>? Planted;

    // R was held at something movable: its owner may answer with BeginMoving.
    public event Action<Interactable>? MoveRequested;

    // A moved node was put down here (it's already there).
    public event Action<Node3D, Placement>? Moved;

    InputMode _mode = InputMode.Disabled;

    // R is down in Freewalk; seconds it has been held. Null when it isn't.
    double? _heldFor;

    // Non-null while placing; disposing it releases the Planter lease.
    CollectibleDisposable? _placing;
    Node3D? _ghost; // placing a new one
    Node3D? _moving; // moving an existing one
    Transform3D _movedFrom;
    Placement? _target;

    public override void _Ready()
    {
        SetPhysicsProcess(false);
        Q += rzeka.Weave<InputModeState>(
            this,
            states =>
                states.Subscribe(onNext: s => _mode = s.Current, onError: err => rzeka.Whisper(err))
        );
    }

    public override void _ExitTree()
    {
        _placing?.Dispose();
        Q.Dispose();
    }

    // Each event acted on is marked handled first: starting or ending changes the mode during
    // this same event (input_module.md).
    public override void _UnhandledInput(InputEvent @event)
    {
        if (_placing is null)
        {
            if (_mode != InputMode.Freewalk)
                return;

            // Pressed: wait to see whether it's a tap or a hold (_PhysicsProcess times it).
            if (@event.IsActionPressed("interact_plant") && _heldFor is null)
            {
                GetViewport().SetInputAsHandled();
                _heldFor = 0;
                SetPhysicsProcess(true);
            }
            // Released before the hold time: a tap, so a new one.
            else if (@event.IsActionReleased("interact_plant") && _heldFor is not null)
            {
                GetViewport().SetInputAsHandled();
                _heldFor = null;
                BeginNew();
            }
            return;
        }

        if (_mode != InputMode.Planter)
            return;

        if (@event.IsActionPressed("interact_plant") || @event.IsActionPressed("ui_cancel"))
        {
            GetViewport().SetInputAsHandled();
            End("cancelled", putBack: true);
        }
        else if (@event.IsActionPressed("interact_use"))
        {
            GetViewport().SetInputAsHandled();
            Place();
        }
    }

    // The physics space is only safe to query during the physics step, so both the hold and
    // the aiming are handled here.
    public override void _PhysicsProcess(double delta)
    {
        if (_heldFor is double held)
        {
            // Anything taking over input (a menu, a scroll) cancels the hold.
            if (_mode != InputMode.Freewalk)
            {
                _heldFor = null;
                SetPhysicsProcess(false);
                return;
            }

            _heldFor = held + delta;
            if (_heldFor >= HoldSeconds)
            {
                _heldFor = null;
                SetPhysicsProcess(false);
                RequestMove();
            }
            return;
        }

        _target = Aim();
        if (_ghost is not null)
        {
            _ghost.Visible = _target is not null;
            if (_target is Placement p)
                _ghost.GlobalTransform = ToTransform(p);
        }
        // A moved node stays where it last was while there's no ground to aim at.
        else if (_moving is not null && _target is Placement p)
        {
            _moving.GlobalTransform = ToTransform(p);
        }
    }

    // ───────────────────────────── starting

    void BeginNew()
    {
        if (GhostScene is null)
        {
            PushError("ScrollPlanter: GhostScene isn't set.");
            return;
        }

        _ghost = GhostScene.Instantiate<Node3D>();
        _ghost.Visible = false; // until the ray finds the ground
        MakeGhostly(_ghost);
        AddChild(_ghost);
        TakeLease();
        Log("planting");
    }

    // Called by the owner of the thing R was held at, from MoveRequested.
    public void BeginMoving(Node3D node)
    {
        if (_placing is not null)
            return;

        _moving = node;
        _movedFrom = node.GlobalTransform;
        TakeLease();
        Log($"moving {node.Name}");
    }

    void TakeLease()
    {
        CollectibleDisposable placing = new();
        InputModeRequested request = new(InputMode.Planter);
        placing += rzeka.Lease(this, request, () => new InputModeReleased(request.LeaseId));
        _placing = placing;
        SetPhysicsProcess(true);
    }

    // What R is being held at: the crosshair ray, as the use ray casts it. Only something
    // that allows Move and is within its own range counts.
    void RequestMove()
    {
        Camera3D? camera = GetViewport().GetCamera3D();
        if (camera is null)
            return;

        Vector2 centre = GetViewport().GetVisibleRect().Size / 2;
        Vector3 from = camera.ProjectRayOrigin(centre);
        Vector3 to = from + camera.ProjectRayNormal(centre) * MaxPickDistance;
        PhysicsRayQueryParameters3D query = PhysicsRayQueryParameters3D.Create(from, to, PickMask);
        query.CollideWithAreas = true;
        Godot.Collections.Dictionary hit = camera.GetWorld3D().DirectSpaceState.IntersectRay(query);

        Interactable? target = hit.Count > 0 ? Interactable.FindOn(hit["collider"].As<Node>()) : null;
        if (
            target is null
            || !target.Actions.HasFlag(InteractionActions.Move)
            || from.DistanceTo(hit["position"].AsVector3()) > target.Range
        )
        {
            Log("held R, but nothing movable is in reach");
            return;
        }

        MoveRequested?.Invoke(target);
        if (_placing is null)
            Log($"held R at {target.Kind} '{target.Id}', but nobody moves those");
    }

    // ───────────────────────────── ending

    // A click with nowhere to place (looking at the sky) does nothing: placing goes on.
    void Place()
    {
        if (_target is not Placement placement)
            return;

        Node3D? moved = _moving;
        End(moved is null ? "planted" : $"moved {moved.Name}", putBack: false);

        if (moved is null)
            Planted?.Invoke(placement);
        else
            Moved?.Invoke(moved, placement);
    }

    void End(string why, bool putBack)
    {
        SetPhysicsProcess(false);
        if (putBack && _moving is not null && IsInstanceValid(_moving))
            _moving.GlobalTransform = _movedFrom;
        _moving = null;
        _ghost?.QueueFree();
        _ghost = null;
        _target = null;
        _placing?.Dispose();
        _placing = null;
        Log(why);
    }

    // ───────────────────────────── aiming

    // Where something would stand now: on the ground under the tilted ray, upright, its front
    // (+Z) facing the player. Null when the ray finds no ground in range.
    Placement? Aim()
    {
        Camera3D? camera = GetViewport().GetCamera3D();
        if (camera is null)
            return null;

        Basis view = camera.GlobalBasis;
        Vector3 forward = -view.Z;
        // Rotating about the camera's right axis; negative tilts down.
        Vector3 direction = forward.Rotated(view.X.Normalized(), -Mathf.DegToRad(TiltDegrees));
        Vector3 from = camera.GlobalPosition;

        // Starts inside the player's capsule; HitFromInside is off, so the ray leaves it.
        PhysicsRayQueryParameters3D query = PhysicsRayQueryParameters3D.Create(
            from,
            from + direction * MaxDistance,
            GroundMask
        );
        Godot.Collections.Dictionary hit = camera.GetWorld3D().DirectSpaceState.IntersectRay(query);
        if (hit.Count == 0)
            return null;

        // Upright whatever the camera's pitch: only the horizontal part of the view counts.
        Vector3 flat = new(forward.X, 0, forward.Z);
        if (flat.LengthSquared() < 1e-6f)
            return null;

        // LookingAt points -Z along the view, so the front (+Z) faces back at the player.
        Basis facing = Basis.LookingAt(flat.Normalized(), Vector3.Up);
        return new Placement(hit["position"].AsVector3(), facing.GetRotationQuaternion());
    }

    static Transform3D ToTransform(Placement p) => new(new Basis(p.Rotation), p.Position);

    static void MakeGhostly(Node3D ghost)
    {
        StandardMaterial3D ghostly = new()
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            AlbedoColor = new Color(1, 1, 1, 0.35f),
        };
        foreach (MeshInstance3D mesh in ghost.GetAllNodesOfType<MeshInstance3D>())
            mesh.MaterialOverride = ghostly;
    }

    void Log(string message)
    {
        rzeka.Whisper($"planter: {message}");
        if (OS.IsDebugBuild())
            Print($"[planter] {message}");
    }
}

/* created at 2026-11-17, Tue, 17:41 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
