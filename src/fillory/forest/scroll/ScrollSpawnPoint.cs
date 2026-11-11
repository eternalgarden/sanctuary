/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using Godot;

namespace Sanctuary.Forest.Scroll;

// Drop one into a level: a scroll appears here, its front facing the marker's forward (-Z).
// ScrollSpawner finds it through the group once the starting scene is attached. Temporary:
// once scrolls come from the notebook, each note keeps its own position.
[GlobalClass]
public partial class ScrollSpawnPoint : Marker3D
{
    public const string Group = "scroll_spawn";

    public override void _EnterTree() => AddToGroup(Group);
}

/* created at 2026-11-11, Wed, 06:27 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
