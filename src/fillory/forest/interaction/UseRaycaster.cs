/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using System.Reactive.Linq;
using System.Reactive.Subjects;
using Godot;
using Rzeka;
using Sanctuary.Blood.Input;
using Sanctuary.Blood.Interaction;
using Sanctuary.Common.Interaction;
using Sanctuary.Common.Reactive;

namespace Sanctuary.Forest.Interaction;

// In Freewalk, pressing interact_use casts one ray from the centre of the screen. A hit on an
// interactable in range publishes Interacted. Nothing is cast between presses.
public partial class UseRaycaster : Node
{
    static IRzeka rzeka => Ursprung.Rzeka;
    CollectibleDisposable Q { get; set; } = new();

    // Longest reach of any interactable; each one's own Range is checked against the hit.
    const float MaxRange = 10f;

    // Walls (layer 1) block the ray, so nothing behind them can be used.
    const uint Mask = (1u << 0) | (1u << ((int)Interactable.PhysicsLayer - 1));

    // A Strand rather than a Pluck per press: the source is registered once, so listeners
    // have mana as long as this forest exists (API-Pluck, "recurring" plucking).
    readonly Subject<Interacted> _interacted = new();

    InputMode _mode = InputMode.Disabled;
    bool _castPending;

    public override void _Ready()
    {
        Q += rzeka.Strand(this, _interacted.AsObservable());

        Q += rzeka.Weave<InputModeState>(
            this,
            states =>
                states.Subscribe(
                    onNext: s => _mode = s.Current,
                    onError: err => rzeka.Whisper(err)
                )
        );
    }

    public override void _ExitTree()
    {
        Q.Dispose();
        _interacted.Dispose();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_mode != InputMode.Freewalk || !@event.IsActionPressed("interact_use"))
            return;

        GetViewport().SetInputAsHandled();
        // The physics space is only safe to query during the physics step, so the cast waits
        // for the next one (at most one physics tick, ~16 ms).
        _castPending = true;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_castPending)
            return;
        _castPending = false;
        Cast();
    }

    void Cast()
    {
        Camera3D? camera = GetViewport().GetCamera3D();
        if (camera is null)
        {
            Log("no camera");
            return;
        }

        Vector2 centre = GetViewport().GetVisibleRect().Size / 2;
        Vector3 from = camera.ProjectRayOrigin(centre);
        Vector3 to = from + camera.ProjectRayNormal(centre) * MaxRange;

        // Starts inside the player's own capsule; HitFromInside is false by default, so the
        // ray leaves it without a hit.
        PhysicsRayQueryParameters3D query = PhysicsRayQueryParameters3D.Create(from, to, Mask);
        query.CollideWithAreas = true;
        Godot.Collections.Dictionary hit = camera.GetWorld3D().DirectSpaceState.IntersectRay(query);

        if (hit.Count == 0)
        {
            Log("nothing hit");
            return;
        }

        Node collider = hit["collider"].As<Node>();
        Vector3 point = hit["position"].AsVector3();
        float distance = from.DistanceTo(point);

        Interactable? target = Interactable.FindOn(collider);
        if (target is null)
        {
            Log($"hit {collider.Name}, not interactable, {distance:F2} m");
            return;
        }

        string what = $"{target.Kind} '{target.Id}' ({target.GetParent().Name})";
        if (!target.Actions.HasFlag(InteractionActions.Use))
        {
            Log($"hit {what}, it can't be used");
            return;
        }
        if (distance > target.Range)
        {
            Log($"hit {what}, too far: {distance:F2} m > {target.Range:F2} m");
            return;
        }

        Log($"use {what}, {distance:F2} m");

        // Matter first, so everyone listening on the river sees the use, then the thing's own
        // signal for its self-contained reaction (a door opening). Only a common node is
        // touched here, never another forest.
        _interacted.OnNext(new Interacted(target.Kind, target.Id, InteractionActions.Use, point));
        target.EmitSignal(Interactable.SignalName.Used, point);
    }

    // Slice 3 is checked by reading this, so it goes to the Godot output as well as to Eris.
    void Log(string message)
    {
        rzeka.Whisper($"interact_use: {message}");
        if (OS.IsDebugBuild())
            GD.Print($"[interact_use] {message}");
    }
}

/* created at 2026-11-04, Wed, 14:39 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
