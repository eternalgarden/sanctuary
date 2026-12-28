/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using Sanctuary.Common.Framing;

namespace Sanctuary.Tests;

// The editor UI trusts SolveScreenRect instead of measuring the note on screen, so it's
// checked against the measurement: the note's corners projected through SolvePose's camera.
public sealed class ScrollFramingSolverTests
{
    [Theory]
    [InlineData(1920, 1080, 1f, 75f)]
    [InlineData(2560, 1080, 0.9f, 60f)]
    [InlineData(1280, 1024, 0.8f, 90f)]
    public void Screen_rect_is_where_the_camera_sees_the_note(float w, float h, float fill, float fov)
    {
        Basis turned = new(new Vector3(0.3f, 1f, 0.1f).Normalized(), 0.8f);
        Vector2 size = new(1.40625f, 2.25f);
        ScrollFrame frame = new(new Transform3D(turned, new Vector3(4, 1, -7)), size, fill);
        Transform3D toCamera = ScrollFramingSolver.SolvePose(frame, fov).AffineInverse();

        // Fractions of the screen from its top left; fov is vertical (Godot's KeepHeight).
        Vector2 Project(float x, float y)
        {
            Vector3 p = toCamera * (frame.Centre * new Vector3(x * size.X, y * size.Y, 0));
            float half = -p.Z * Mathf.Tan(Mathf.DegToRad(fov) / 2);
            return new Vector2(0.5f + p.X / (2 * half * w / h), 0.5f - p.Y / (2 * half));
        }

        Rect2 rect = ScrollFramingSolver.SolveScreenRect(frame, new Vector2(w, h));

        Vector2 topLeft = Project(-0.5f, 0.5f);
        Vector2 bottomRight = Project(0.5f, -0.5f);
        Assert.Equal(topLeft.X, rect.Position.X, 1e-4f);
        Assert.Equal(topLeft.Y, rect.Position.Y, 1e-4f);
        Assert.Equal(bottomRight.X, rect.End.X, 1e-4f);
        Assert.Equal(bottomRight.Y, rect.End.Y, 1e-4f);
    }
}

/* created at 2026-12-28, Mon, 21:04 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
