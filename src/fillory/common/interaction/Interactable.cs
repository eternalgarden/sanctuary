/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using System.Collections.Generic;
using Godot;

namespace Sanctuary.Common.Interaction;

// Marks its parent as interactable. Add it as a child of the thing the player should be
// able to use: a StaticBody3D or Area3D, or the root of a scene with colliders below it.
//
// At runtime it only writes the interactable_* metadata onto its parent (through
// InteractableMetadata) and does nothing else; UseRaycaster reads that metadata and never
// looks for this class. So this node is the inspector-friendly way to write what a .tscn, a
// glTF's extras or code can also write by hand.
//
// [Tool] runs it in the editor too, only for the warnings (the yellow triangle in the scene
// tree). In the editor it writes nothing, so the metadata never gets saved into the scene.
[GlobalClass, Tool]
public partial class Interactable : Node
{
    // Interactable colliders go on this physics layer ("interactable" in Project Settings).
    public const uint PhysicsLayer = 5;

    // Metres, when nothing else is set.
    public const float DefaultRange = 3f;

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

    public override void _Ready()
    {
        if (Engine.IsEditorHint())
            return;
        InteractableMetadata.Write(GetParent(), new InteractableInfo(Kind, Id, Actions, Range));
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

        Node? parent = GetParent();
        if (parent is not null)
        {
            List<CollisionObject3D> colliders = [];
            CollectColliders(parent, colliders);
            if (colliders.Count == 0)
                warnings.Add("No StaticBody3D, Area3D or other collider on the parent or below it: the ray has nothing to hit.");
            else if (!colliders.Exists(c => c.GetCollisionLayerValue((int)PhysicsLayer)))
                warnings.Add($"No collider here is on physics layer {PhysicsLayer} (interactable): the ray ignores them.");
        }
        return [.. warnings];
    }

    static void CollectColliders(Node node, List<CollisionObject3D> into)
    {
        if (node is CollisionObject3D collider)
            into.Add(collider);
        foreach (Node child in node.GetChildren())
            CollectColliders(child, into);
    }
}

/* created at 2026-11-04, Wed, 15:25 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
