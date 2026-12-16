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
    // Hold interact_plant (R) at it to move it (ScrollPlanter).
    Move = 2,
}

/* created at 2026-11-05, Thu, 11:40 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
