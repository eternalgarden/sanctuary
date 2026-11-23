/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using Sanctuary.Blood.Input;
using Sanctuary.Blood.Notes;
using Sanctuary.Common.Extensions;
using Sanctuary.Common.Reactive;

namespace Sanctuary.Forest.Scroll;

// Placing a new scroll, as Source's planter (gate mode) did: press interact_plant in Freewalk,
// a ghost scroll follows where you look, a click places it, Escape or interact_plant again
// cancels. Holds the Planter input lease meanwhile; the player still walks and looks, which
// is how the ghost is aimed. ScrollKeeper creates the note on Planted.
//
// Moving an existing scroll (Source's ScrollReplanter) will reuse this, with the scroll as
// the ghost.
public partial class ScrollPlanter : Node
{
    static IRzeka rzeka => Ursprung.Rzeka;
    CollectibleDisposable Q { get; set; } = new();

    // How far ahead a scroll can be placed.
    const float MaxDistance = 30f;

    // World geometry (layer 1) only: scrolls stand on the ground, never on each other.
    const uint GroundMask = 1u << 0;

    // The ray points this many degrees below where the camera looks, so the ghost lands on the
    // ground in front of the player rather than on the horizon (Source's PlanterXAngle).
    [Export(PropertyHint.Range, "0,45,1,suffix:°")]
    public float TiltDegrees { get; set; } = 20f;

    // The scroll's mesh without the scroll (no browser, no collider): set by ScrollKeeper.
    public PackedScene? GhostScene { get; set; }

    // Where the player chose to place a scroll.
    public event Action<Placement>? Planted;

    InputMode _mode = InputMode.Disabled;

    // Non-null while planting; disposing it releases the Planter lease.
    CollectibleDisposable? _planting;
    Node3D? _ghost;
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
        _planting?.Dispose();
        Q.Dispose();
    }

    // Each event acted on is marked handled first: starting or ending changes the mode during
    // this same event (input_module.md).
    public override void _UnhandledInput(InputEvent @event)
    {
        if (_planting is null)
        {
            if (_mode == InputMode.Freewalk && @event.IsActionPressed("interact_plant"))
            {
                GetViewport().SetInputAsHandled();
                Begin();
            }
            return;
        }

        if (_mode != InputMode.Planter)
            return;

        if (@event.IsActionPressed("interact_plant") || @event.IsActionPressed("ui_cancel"))
        {
            GetViewport().SetInputAsHandled();
            End("cancelled");
        }
        else if (@event.IsActionPressed("interact_use"))
        {
            GetViewport().SetInputAsHandled();
            Plant();
        }
    }

    void Begin()
    {
        if (GhostScene is null)
        {
            PushError("ScrollPlanter: GhostScene isn't set.");
            return;
        }

        CollectibleDisposable planting = new();
        InputModeRequested request = new(InputMode.Planter);
        planting += rzeka.Lease(this, request, () => new InputModeReleased(request.LeaseId));
        _planting = planting;

        _ghost = GhostScene.Instantiate<Node3D>();
        _ghost.Visible = false; // until the ray finds the ground
        MakeGhostly(_ghost);
        AddChild(_ghost);

        SetPhysicsProcess(true);
        Log("planting");
    }

    // A click with nowhere to place (looking at the sky) does nothing: planting goes on.
    void Plant()
    {
        if (_target is not Placement placement)
            return;

        End("planted");
        Planted?.Invoke(placement);
    }

    void End(string why)
    {
        SetPhysicsProcess(false);
        _ghost?.QueueFree();
        _ghost = null;
        _target = null;
        _planting?.Dispose();
        _planting = null;
        Log(why);
    }

    // The physics space is only safe to query during the physics step.
    public override void _PhysicsProcess(double delta)
    {
        _target = Aim();
        if (_ghost is null)
            return;

        _ghost.Visible = _target is not null;
        if (_target is Placement p)
            _ghost.Transform = new Transform3D(new Basis(p.Rotation), p.Position);
    }

    // Where a scroll would stand now: on the ground under the tilted ray, upright, its front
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
