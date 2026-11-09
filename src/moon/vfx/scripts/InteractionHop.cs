/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using Godot;

namespace Sanctuary.Vfx;

// Makes a thing hop when it's used. Add it as a child of the object (it moves its parent, or
// Target if set), then connect the object's Interactable → Used signal to Hop (Node panel →
// Signals). Works on anything; nothing in code knows which objects hop.
[GlobalClass]
public partial class InteractionHop : Node
{
    // What hops. Empty means the parent.
    [Export]
    public Node3D? Target { get; set; }

    [Export(PropertyHint.Range, "0.01,1,0.01,suffix:m")]
    public float Height { get; set; } = 0.15f;

    [Export(PropertyHint.Range, "0.05,1,0.01,suffix:s")]
    public float RiseTime { get; set; } = 0.12f;

    [Export(PropertyHint.Range, "0.05,2,0.01,suffix:s")]
    public float FallTime { get; set; } = 0.35f;

    Node3D? _target;
    Vector3 _rest;
    Tween? _tween;

    public override void _Ready()
    {
        _target = Target ?? GetParent() as Node3D;
        if (_target is null)
            GD.PushWarning($"{GetPath()}: InteractionHop has no Target and its parent isn't a Node3D, so nothing will hop.");
        else
            _rest = _target.Position;
    }

    // Takes the hit point so it can be connected straight to Interactable.Used; the hop
    // itself doesn't need it.
    public void Hop(Vector3 hitPoint)
    {
        if (_target is null)
            return;

        // A second use mid-hop restarts it from the resting place instead of stacking hops.
        _tween?.Kill();
        _target.Position = _rest;

        _tween = _target.CreateTween();
        _tween.TweenProperty(_target, "position", _rest + Vector3.Up * Height, RiseTime)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        _tween.TweenProperty(_target, "position", _rest, FallTime)
            .SetTrans(Tween.TransitionType.Bounce).SetEase(Tween.EaseType.Out);
    }
}

/* created at 2026-11-09, Mon, 12:53 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
