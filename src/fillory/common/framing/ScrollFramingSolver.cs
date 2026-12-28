/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

/*
 * Magic basically, thank you Language.
 *
 * Figuring out for this to work in Unity with ortho camera tricks (which wouldn't work
 * in Godot) took me about two weeks.
 */

namespace Sanctuary.Common.Framing;

// Three separate concerns with different lifetimes, one method each:
//  - SolveCefSize: computed ONCE, when the scroll builds its browser (it's built at this
//    size and never resized — a live software-OSR resize crashes CEF). Depends on the note
//    aspect, the screen fill and the viewport height.
//  - SolvePose: recomputed EACH time a note is focused. Depends on the note transform,
//    the camera fov and the screen fill.
//  - SolveScreenRect: where the note ends up on screen in that pose, for UI laid out around
//    it. Recomputed when the window's aspect changes.
// The screen fill is the only shared input; it rides in the ScrollFrame, so the scroll (which
// sized its browser for it), the camera (which frames it) and the editor UI (which sits
// around it) can't disagree. All keep
// perspective (no ortho/dolly): a screen-parallel plane has constant depth, so it projects
// with uniform scale and is pixel-perfect once the browser resolution matches its on-screen
// size.
//
// Pure maths, used by two forests (scroll and camera), hence common. Scale is already
// taken out by ScrollFrame.Of: the frame's basis is orthonormal and its size is in metres.
public static class ScrollFramingSolver
{
    // Head-on pose: sit `distance` in front of the note's centre, looking down its normal.
    // Distance is derived so the note fills ScreenFill of the screen vertically:
    // visibleHeight = 2*d*tan(fovY/2), the note fills f when height/visibleHeight = f.
    public static Transform3D SolvePose(ScrollFrame frame, float fovYDegrees)
    {
        Vector3 centre = frame.Centre.Origin;
        Vector3 normal = frame.Centre.Basis.Z; // front faces +Z; use -Z if the camera lands behind
        Vector3 up = frame.Centre.Basis.Y;

        float fovY = Mathf.DegToRad(fovYDegrees);
        float distance = frame.Size.Y / (2f * frame.ScreenFill * Mathf.Tan(fovY * 0.5f));

        Vector3 camPos = centre + normal * distance;
        return new Transform3D(Basis.Identity, camPos).LookingAt(centre, up);
    }

    // Pixel-perfect browser resolution: the note occupies `ScreenFill * viewportHeight`
    // screen px tall, so render at that many px (width keeps the note's aspect) for
    // 1 texel = 1 screen pixel.
    public static Vector2I SolveCefSize(ScrollFrame frame, int viewportHeightPx)
    {
        float aspect = frame.Size.X / frame.Size.Y; // width / height

        int cefH = Mathf.RoundToInt(frame.ScreenFill * viewportHeightPx);
        int cefW = Mathf.RoundToInt(cefH * aspect);
        return new Vector2I(cefW, cefH);
    }

    // The note's rectangle on screen once SolvePose's pose is reached, as fractions of the
    // screen from its top left (0..1; X goes outside that when the window is narrower than
    // the note). Source measured this by projecting the mesh's vertices after the camera
    // arrived; here the pose always centres the note at a known height, so it's known up front.
    public static Rect2 SolveScreenRect(ScrollFrame frame, Vector2 viewport)
    {
        float noteAspect = frame.Size.X / frame.Size.Y;
        float viewportAspect = viewport.X / viewport.Y;

        Vector2 size = new(frame.ScreenFill * noteAspect / viewportAspect, frame.ScreenFill);
        return new Rect2((Vector2.One - size) / 2, size);
    }
}

/* created at 2026-06-14, Sun, 12:47 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
