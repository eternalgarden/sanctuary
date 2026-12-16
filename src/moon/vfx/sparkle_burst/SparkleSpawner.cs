/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

namespace Sanctuary.Vfx;

public partial class SparkleSpawner : Node3D
{
    [Export]
    public PackedScene? SparkleScene { get; set; }

    public void SpawnSparkles(Vector3 hitPoint)
    {
        if (SparkleScene is null)
            return;

        var fx = SparkleScene.Instantiate<GpuParticles3D>();
        GetTree().CurrentScene.AddChild(fx);

        var light = new OmniLight3D
        {
            LightEnergy = 1f,
            OmniRange = 2f,
            LightColor = new Color(1f, 0.9f, 0.6f),
        };
        fx.AddChild(light);

        var tween = light.CreateTween();
        tween
            .TweenProperty(light, "light_energy", 0f, 0.3f)
            .SetEase(Tween.EaseType.Out)
            .SetTrans(Tween.TransitionType.Quad);
        tween.TweenCallback(Callable.From(light.QueueFree));

        fx.GlobalPosition = GlobalPosition; // after AddChild so it's in the tree
        fx.Emitting = true;
    }
}

/* created at 2026-11-09, Mon, 15:50 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
