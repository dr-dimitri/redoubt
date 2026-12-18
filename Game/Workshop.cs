using Godot;
using System;
using System.Collections.Generic;

// The Blender file is a library, not a scene to draw. Only named meshes
// survive import. Keep their source materials immutable between teams.
internal static class Workshop
{
    private static readonly Dictionary<string,Mesh> Library = ReadModels();

    private static Dictionary<string,Mesh> ReadModels()
    {
        var result = new Dictionary<string,Mesh>();
        foreach (var library in new[]{"Models","Scenery","Ordnance","Landscape","Copse","Lochnagar","Works","Service","Effects"})
        {
            var scene = GD.Load<PackedScene>($"res://Workshop/{library}.glb").Instantiate();
            try
            {
                foreach (MeshInstance3D node in scene.FindChildren("*","MeshInstance3D",true,false))
                {
                    if (node.Mesh?.GetSurfaceCount()!=1 || !node.Transform.IsEqualApprox(Transform3D.Identity))
                        throw new InvalidOperationException($"Ungültiger Blender-Export {node.Name}");
                    result.Add(node.Name.ToString(),node.Mesh);
                }
            }
            finally { scene.Free(); }
        }
        return result;
    }

    public static Mesh Get(string name) => Library[name];

    public static Mesh WithMaterial(string name,Material surface)
    {
        var mesh = (Mesh)Get(name).Duplicate();
        mesh.SurfaceSetMaterial(0,surface);
        return mesh;
    }

    public static Mesh Fragment(string name) => WithMaterial(name,
        new StandardMaterial3D { VertexColorUseAsAlbedo=true, Roughness=.96f });

    public static Texture2D Bake(string name) => GD.Load<Texture2D>($"res://Workshop/{name}.png");
}
