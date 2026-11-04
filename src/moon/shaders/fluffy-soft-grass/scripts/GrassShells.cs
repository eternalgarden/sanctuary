/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

namespace Sanctuary.Shaders;

[Tool]
public partial class GrassShells : MultiMeshInstance3D
{
    [Export]
    int LayerCount { get; set; } = 32;

    float pileHeight = 0.08f;

    [Export(PropertyHint.Range, "0.05,0.6")]
    float PileHeight
    {
        get => pileHeight;
        set
        {
            pileHeight = value;
            SetInstanceShaderParameter("pile_height", value);
            ExtraCullMargin = value;
        }
    }

    [Export]
    ShaderMaterial? GrassMaterial { get; set; }

    [Export(PropertyHint.Layers3DRender)]
    uint VisualLayers { get; set; }

    MeshInstance3D? meshInstance;

    public override void _Ready()
    {
        meshInstance = GetParentOrNull<MeshInstance3D>();
        if (meshInstance is not null)
        {
            if (meshInstance.Layers > 0)
            {
                VisualLayers = meshInstance.Layers;
            }
        }
        BuildShells();
    }

    public override void _Notification(int what)
    {
        switch (what)
        {
            case (int)NotificationParented:
            case (int)NotificationEditorPostSave:
                UpdateConfigurationWarnings();
                BuildShells();
                break;
        }
    }

    public override void _ExitTree()
    {
        if (meshInstance is null)
            return;

        meshInstance.Layers = VisualLayers;
    }

    void BuildShells()
    {
        if (GetParentOrNull<Node>() is null || meshInstance is null || GrassMaterial is null)
            return;

        // TODO: Grass on only one material slot, not the whole mesh. Each Blender material
        // slot is a separate surface. Export a surface name (Mesh.SurfaceGetName survives slot
        // reordering), copy only that surface into a new ArrayMesh (SurfaceGetArrays +
        // AddSurfaceFromArrays) for the MultiMesh, and hide just that surface on the parent
        // with SetSurfaceOverrideMaterial instead of Layers = 0, which hides every surface.
        // Overriding it with GrassMaterial itself makes the parent the floor sheet, since a
        // non-instanced mesh is INSTANCE_ID 0.
        MultiMesh multiMesh = new()
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = meshInstance.Mesh,
            InstanceCount = LayerCount,
        };

        for (int i = 0; i < LayerCount; i++)
        {
            multiMesh.SetInstanceTransform(i, Transform3D.Identity);
        }

        // Disabling all visible layers for this mesh because we replace it with fluff grass
        meshInstance.Layers = 0;

        SetInstanceShaderParameter("instance_count", LayerCount);
        SetInstanceShaderParameter("pile_height", PileHeight);
        MaterialOverride = GrassMaterial;
        ExtraCullMargin = PileHeight;

        Multimesh = multiMesh;
    }

    // The MultiMesh is derived data rebuilt in _Ready, so keep it out of the .tscn.
    // Otherwise every rebuild serializes a fresh sub_resource (new IDs, inlined mesh copy).
    public override void _ValidateProperty(Godot.Collections.Dictionary property)
    {
        if (property["name"].AsStringName() == MultiMeshInstance3D.PropertyName.Multimesh)
        {
            var usage = property["usage"].As<PropertyUsageFlags>();
            property["usage"] = (int)(usage & ~PropertyUsageFlags.Storage);
        }
    }

    public override string[] _GetConfigurationWarnings()
    {
        MeshInstance3D? meshInstance = GetParentOrNull<MeshInstance3D>();

        List<string> complaints = [];
        if (GetParentOrNull<Node>() is null)
        {
            complaints.Add("GrassShells cannot be a root Node.");
        }

        if (meshInstance is null)
        {
            complaints.Add(
                $"Parent of GrassShells tool needs to be of type MeshInstance3D to operate."
            );
        }

        if (GrassMaterial is null)
        {
            complaints.Add("GrassMaterial is not set.");
        }

        return [.. complaints];
    }
}

/* created at 2026-10-28, Wed, 09:16 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
