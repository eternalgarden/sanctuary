/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using Godot;
using Rzeka;
using Sanctuary.Common.Interaction;

namespace Sanctuary.Blood.Interaction;

// The player acted on an interactable. Published by the interaction forest; the forest that
// owns Kind filters on it once and looks the thing up by Id. Nobody subscribes per object.
public class Interacted : Matter
{
    public string Kind { get; }
    public string Id { get; }
    public InteractionActions Action { get; }
    public Vector3 HitPoint { get; }

    public Interacted(string kind, string id, InteractionActions action, Vector3 hitPoint)
    {
        Kind = kind;
        Id = id;
        Action = action;
        HitPoint = hitPoint;
    }
}

/* created at 2026-11-04, Wed, 14:39 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
