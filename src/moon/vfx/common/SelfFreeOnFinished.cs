/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

namespace Sanctuary.Vfx;

public partial class SelfFreeOnFinished : GpuParticles3D
{
    public override void _Ready()
    {
        Finished += QueueFree;
    }
}

/* created at 2026-11-09, Mon, 15:41 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
