/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using Godot;

namespace Sanctuary.Common.Interaction;

// How an InteractableInfo is stored on a node: as interactable_* metadata, so a .tscn, a
// glTF's extras or code that spawns things can all mark interactables, without our C# on
// the node. This is the only place that knows the key strings.
public static class InteractableMetadata
{
    const string KindKey = "interactable_kind";
    const string IdKey = "interactable_id";
    const string ActionsKey = "interactable_actions";
    const string RangeKey = "interactable_range";

    public static void Write(Node node, InteractableInfo info)
    {
        node.SetMeta(KindKey, info.Kind);
        node.SetMeta(IdKey, info.Id);
        node.SetMeta(ActionsKey, (int)info.Actions);
        node.SetMeta(RangeKey, info.Range);
    }

    // Walks up from the hit node (usually a collider deep inside a scene) to the first node
    // that carries a kind. `owner` is that node. Missing actions mean Use, missing range
    // means Interactable.DefaultRange, so hand-written metadata only needs the kind and the id.
    public static bool TryRead(Node hit, out InteractableInfo info, out Node owner)
    {
        for (Node? node = hit; node is not null; node = node.GetParent())
        {
            if (!node.HasMeta(KindKey))
                continue;

            info = new InteractableInfo(
                node.GetMeta(KindKey).AsString(),
                node.GetMeta(IdKey, "").AsString(),
                (InteractionActions)node.GetMeta(ActionsKey, (int)InteractionActions.Use).AsInt32(),
                node.GetMeta(RangeKey, Interactable.DefaultRange).AsSingle());
            owner = node;
            return true;
        }

        info = default;
        owner = null!;
        return false;
    }
}

/* created at 2026-11-04, Wed, 14:39 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
