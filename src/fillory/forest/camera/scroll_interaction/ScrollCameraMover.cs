/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

namespace Sanctuary.Forest.Camera.ScrollInteraction;

// Blends a second, "focus" camera between the player's camera and a note. The player's
// camera is never moved: blending in starts the focus camera exactly on top of it, and
// blending out ends on it and makes it current again.
public sealed class ScrollCameraMover
{
    readonly Camera3D _focusCamera;
    readonly Node _host; // Todo: we need this for createtween, later replace with di
    Camera3D? _worldCamera;
    Tween? _activeTween;

    public ScrollCameraMover(Camera3D focus, Node host)
    {
        _focusCamera = focus;
        _host = host;
    }

    // world: the camera that's current now (the player's), the one blended back to later.
    public void BlendToNote(Camera3D world, Transform3D target, CameraBlendSettings s)
    {
        KillActive();
        // A blend-in during a blend-out starts from where the focus camera is now.
        // Otherwise, overlap the focus camera perfectly on top of the world camera.
        if (!_focusCamera.Current)
        {
            _worldCamera = world;
            _focusCamera.GlobalTransform = world.GlobalTransform;
            _focusCamera.Fov = world.Fov;
            _focusCamera.Near = world.Near;
            _focusCamera.Far = world.Far;
            _focusCamera.MakeCurrent();
        }

        Transform3D from = _focusCamera.GlobalTransform;
        Blend(() => from, () => target, s.BlendInSeconds, s, onDone: null);
    }

    public void BlendBackToPlayer(CameraBlendSettings s)
    {
        Camera3D? world = _worldCamera;
        if (world is null || !GodotObject.IsInstanceValid(world))
            return;

        KillActive();
        Transform3D from = _focusCamera.GlobalTransform;
        // Read live: the player can move and look again as soon as editing ends.
        Blend(() => from, () => world.GlobalTransform, s.BlendOutSeconds, s, onDone: world.MakeCurrent);
    }

    void KillActive()
    {
        if (GodotObject.IsInstanceValid(_activeTween))
            _activeTween!.Kill();
        _activeTween = null;
    }

    void Blend(
        Func<Transform3D> from,
        Func<Transform3D> to,
        float seconds,
        CameraBlendSettings s,
        Action? onDone
    )
    {
        _activeTween = _host.CreateTween();
        _activeTween.SetTrans(s.Transition).SetEase(s.Ease);

        // InterpolateWith does position lerp + rotation slerp in one call, so the
        // camera arcs cleanly instead of skewing the way a componentwise basis tween
        // would.
        _activeTween.TweenMethod(
            Callable.From<float>(t => _focusCamera.GlobalTransform = from().InterpolateWith(to(), t)),
            0.0f,
            1.0f,
            seconds
        );

        if (onDone != null)
            _activeTween.TweenCallback(Callable.From(onDone));
    }
}

/* created at 2026-06-14, Sun, 12:47 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
