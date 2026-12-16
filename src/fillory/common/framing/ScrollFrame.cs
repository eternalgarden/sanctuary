/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

namespace Sanctuary.Common.Framing;

// Where a note is and how much of the screen it should fill when framed: what the camera
// needs to frame it, and the scroll to size its browser. Plain data in common (like
// InteractionActions), so matter in blood can carry it.
//
// Centre: the note plane's centre, its basis orthonormal (+Z is the front, +Y up).
// Size: width and height in metres, scale included.
// ScreenFill: the fraction of the screen's height the note fills when framed.
public readonly record struct ScrollFrame(Transform3D Centre, Vector2 Size, float ScreenFill)
{
    // From the mesh the note is shown on: the plane is the mesh's local XY.
    public static ScrollFrame Of(MeshInstance3D mesh, float screenFill)
    {
        Transform3D xf = mesh.GlobalTransform;
        Aabb box = mesh.GetAabb();

        // The pivot is at the bottom edge, so the local AABB centre through xf is the real
        // world centre for any pivot.
        Vector3 centre = xf * box.GetCenter();
        Vector2 size = new(box.Size.X * xf.Basis.X.Length(), box.Size.Y * xf.Basis.Y.Length());
        return new ScrollFrame(new Transform3D(xf.Basis.Orthonormalized(), centre), size, screenFill);
    }
}

/* created at 2026-11-11, Wed, 07:50 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
