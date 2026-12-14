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
        var scene = GD.Load<PackedScene>("res://Workshop/Models.glb").Instantiate();
        var result = new Dictionary<string,Mesh>();
        try
        {
            foreach (MeshInstance3D node in scene.FindChildren("*","MeshInstance3D",true,false))
            {
                if (node.Mesh?.GetSurfaceCount()!=1 || !node.Transform.IsEqualApprox(Transform3D.Identity))
                    throw new InvalidOperationException($"Ungültiger Blender-Export {node.Name}");
                result.Add(node.Name.ToString(),node.Mesh);
            }
            return result;
        }
        finally { scene.Free(); }
    }

    public static Mesh Get(string name) => Library[name];

    public static Mesh WithMaterial(string name,ShaderMaterial surface)
    {
        var mesh = (Mesh)Get(name).Duplicate();
        mesh.SurfaceSetMaterial(0,surface);
        return mesh;
    }

    public static Texture2D Bake(string name) => GD.Load<Texture2D>($"res://Workshop/{name}.png");
}
