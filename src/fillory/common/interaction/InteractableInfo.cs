/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using System;

namespace Sanctuary.Common.Interaction;

// What the player can do to an interactable. Grows as kinds arrive: Talk, Open, …
[Flags]
public enum InteractionActions
{
    None = 0,
    Use = 1,
}

// The address of something the player can act on. Behaviour stays with whoever owns the kind
// (scrolls, later doors); this is only enough to find the owner and the thing.
//   Kind  — "scroll", "door", …; the owning forest filters on it
//   Id    — unique within its kind (a scroll's NoteId as text)
//   Range — metres from the camera; a hit further away does nothing
public readonly record struct InteractableInfo(string Kind, string Id, InteractionActions Actions, float Range);

/* created at 2026-11-05, Thu, 11:40 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
