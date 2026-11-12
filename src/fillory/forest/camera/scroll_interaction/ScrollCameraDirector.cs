/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using Rzeka;
using Sanctuary.Blood.Scrolls;
using Sanctuary.Common.Framing;
using Sanctuary.Common.Reactive;

namespace Sanctuary.Forest.Camera.ScrollInteraction;

// Frames the note being edited: on ScrollEditingStarted the camera blends to face it
// head-on (pixel-perfect, see ScrollFramingSolver), on ScrollEditingEnded it blends back to
// the player. It knows the scroll only through the matter's ScrollFrame.
public partial class ScrollCameraDirector : Node
{
    static IRzeka rzeka => Ursprung.Rzeka;
    CollectibleDisposable Q { get; set; } = new();

    [Export]
    public CameraBlendSettings BlendSettings { get; set; } = new();

    Camera3D _focusCamera = null!;
    ScrollCameraMover _mover = null!;

    public override void _Ready()
    {
        // Under a plain Node, so its transform is its own (nothing above it moves it).
        _focusCamera = new Camera3D { Name = "focus_camera" };
        // Layer 11 is "grass_walk_traces", which only the grass's trace capture should see.
        _focusCamera.SetCullMaskValue(11, false);
        AddChild(_focusCamera);
        _mover = new ScrollCameraMover(_focusCamera, this);

        Q += rzeka.Weave<ScrollEditingStarted>(
            this,
            started => started.Subscribe(onNext: Frame, onError: err => rzeka.Whisper(err))
        );

        Q += rzeka.Weave<ScrollEditingEnded>(
            this,
            ended =>
                ended.Subscribe(
                    onNext: _ => _mover.BlendBackToPlayer(BlendSettings),
                    onError: err => rzeka.Whisper(err)
                )
        );
    }

    public override void _ExitTree() => Q.Dispose();

    void Frame(ScrollEditingStarted started)
    {
        // The current camera is the player's, unless a blend-out is still running.
        Camera3D? current = GetViewport().GetCamera3D();
        if (current is null)
            return;

        Transform3D pose = ScrollFramingSolver.SolvePose(started.Frame, current.Fov);
        _mover.BlendToNote(current, pose, BlendSettings);
    }
}

/* created at 2026-11-11, Wed, 07:50 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
