/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using System.Collections.Generic;
using Godot;

namespace Sanctuary.Common.Interaction;

// Marks its parent collider as interactable. Add it as a direct child of a StaticBody3D,
// Area3D or other CollisionObject3D on physics layer 5. An object made of several parts (a
// door's frame and handle) is one body with several CollisionShape3D children, so it still
// needs only one Interactable.
//
// It's the only marker: the raycaster reads Kind, Id, Actions and Range straight from this
// node and emits Used on it. Code that spawns interactables (scrolls) adds one as a child.
//
// [Tool] runs it in the editor, only for the warnings (the yellow triangle in the scene
// tree). It has no other code that runs, in the editor or in the game.
[GlobalClass, Tool]
public partial class Interactable : Node
{
    // Interactable colliders go on this physics layer ("interactable" in Project Settings).
    public const uint PhysicsLayer = 5;

    // Metres, when nothing else is set.
    public const float DefaultRange = 3f;

    // Emitted when the player uses this thing (UseRaycaster emits it, right after publishing
    // Interacted). For self-contained things like doors, switches and drawers: connect it to
    // the scene's own script in the editor (Node panel → Signals) and react there, with no
    // forest in between. Things that involve other systems (scrolls) react to Interacted in
    // their owning forest instead.
    [Signal]
    public delegate void UsedEventHandler(Vector3 hitPoint);

    string _kind = "";
    string _id = "";

    // "scroll", "door", …: the forest that owns this kind is the one that reacts.
    [Export]
    public string Kind
    {
        get => _kind;
        set { _kind = value; UpdateConfigurationWarnings(); }
    }

    // Unique within its kind. Scrolls get theirs from code, so in a scene this is mostly
    // for things like doors.
    [Export]
    public string Id
    {
        get => _id;
        set { _id = value; UpdateConfigurationWarnings(); }
    }

    // A [Flags] enum shows as checkboxes in the inspector.
    [Export]
    public InteractionActions Actions { get; set; } = InteractionActions.Use;

    // Metres from the camera.
    [Export(PropertyHint.Range, "0.5,10,0.1,suffix:m")]
    public float Range { get; set; } = DefaultRange;

    // The Interactable on the collider the ray hit: one of its direct children, or null.
    public static Interactable? FindOn(Node collider)
    {
        foreach (Node child in collider.GetChildren())
            if (child is Interactable interactable)
                return interactable;
        return null;
    }

    // Re-check when the node is moved under a different parent in the editor. It fires in the
    // game too (once, when the scene is built), where nobody shows warnings, so it's skipped.
    public override void _Notification(int what)
    {
        if (what == NotificationParented && Engine.IsEditorHint())
            UpdateConfigurationWarnings();
    }

    public override string[] _GetConfigurationWarnings()
    {
        List<string> warnings = [];
        if (string.IsNullOrWhiteSpace(Kind))
            warnings.Add("Kind is empty: no forest will react to this.");
        if (string.IsNullOrWhiteSpace(Id))
            warnings.Add("Id is empty: the owning forest can't tell this one apart from others.");

        if (GetParent() is CollisionObject3D body)
        {
            // Changing the body's layer doesn't notify this node, so this one may need the
            // scene reopened to clear.
            if (!body.GetCollisionLayerValue((int)PhysicsLayer))
                warnings.Add($"The parent isn't on physics layer {PhysicsLayer} (interactable): the ray ignores it.");
        }
        else
        {
            warnings.Add("The parent isn't a StaticBody3D, Area3D or other collider: Interactable must be a direct child of the collider the ray hits.");
        }
        return [.. warnings];
    }
}

/* created at 2026-11-04, Wed, 15:25 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
