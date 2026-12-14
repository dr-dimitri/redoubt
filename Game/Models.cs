using Godot;
using Redoubt;
using System.Collections.Generic;
using Side = Redoubt.Side;

// Static structures and aircraft share one vertex-coloured mesh for each type and side.
internal sealed partial class Models
{
    private sealed class Shape
    {
        public readonly Vector3[] Points, Normals;
        public readonly int[] Indices;
        public Shape(PrimitiveMesh primitive)
        {
            using var data = primitive.GetMeshArrays();
            Points = data[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            Normals = data[(int)Mesh.ArrayType.Normal].AsVector3Array();
            Indices = data[(int)Mesh.ArrayType.Index].AsInt32Array();
        }
    }

    private readonly Shape box = new(new BoxMesh());
    private readonly Shape round = new(new SphereMesh { RadialSegments = 12, Rings = 6 });
    private readonly Shape simple = new(new SphereMesh { RadialSegments = 6, Rings = 3 });
    private readonly Dictionary<(Kind?, Side, FigureMesh.Quality, int, Condition, bool), Mesh> cache = [];
    private readonly SurfaceTool tool = new();
    private int index;
    private bool detail, fine, british;
    private readonly ShaderMaterial finish = FieldMaterial();
    private readonly ShaderMaterial gold = FieldMaterial(german:true);
    private readonly ShaderMaterial garrison = FieldMaterial(open:true);
    private string cloth = "", steel = "";

    internal static ShaderMaterial FieldMaterial(bool german=false,bool open=false)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Field.gdshader") };
        material.SetShaderParameter("gold_team",german);
        material.SetShaderParameter("open_windows",open);
        material.SetShaderParameter("wood_map",Workshop.Bake("Timber"));
        material.SetShaderParameter("cloth_map",Workshop.Bake("Linen"));
        return material;
    }

    // A null kind selects an unowned village house. Variant is the facade
    // style for houses and the bit mask of connected edges for barriers.
    public Mesh Get(Kind? type, Side side, FigureMesh.Quality quality, int variant = 0,
        Condition damage = Condition.Intact, bool occupied = false)
    {
        var key = (type, type?.Barrier() == true || type == null ? Side.Blue : side, quality, variant, damage, occupied);
        if (cache.TryGetValue(key, out var existing))
            return existing;
        if (type==Kind.Barracks)
            return cache[key] = Barracks(side,quality,damage);
        // A single surface per LOD. Window glass is folded away by the vertex
        // shader, keeping the opening aligned with Garrison.Window.
        int level = (int)quality;
        string? asset = type switch
        {
            null => $"House{variant}L{level}_{(int)damage}",
            Kind.HQ => $"Staff{level}_{(int)damage}",
            Kind.Airfield => $"Hangar{level}_{(int)damage}",
            Kind.Biplane => $"Biplane{side}{level}",
            Kind.Light or Kind.Field or Kind.Heavy or Kind.Nest when damage!=Condition.Ruin => $"{type}{level}",
            _ => null
        };
        if (asset != null)
            return cache[key] = Workshop.WithMaterial(asset,occupied ? garrison :
                type!=null && side==Side.Gold ? gold : finish);
        british = side == Side.Blue;
        detail = quality != FigureMesh.Quality.Distant;
        fine = quality == FigureMesh.Quality.Fine;
        cloth = british ? "916c44" : "697475";
        steel = british ? "736744" : "465356";
        index = 0;
        tool.Clear();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        tool.SetMaterial(finish);
        tool.SetUV2(Vector2.Zero);
        section = Group.Ground;
        Surface(Finish.Wood);
        switch (type)
        {
            case Kind kind when damage == Condition.Ruin: Remains(kind); break;
            case Kind.Balloon: Balloon(); break;
            case Kind.Wire or Kind.Sandbags: Barrier(type.Value, variant); break;
            default: throw new System.ArgumentException($"Unbekanntes Modell {type}");
        }
        return cache[key] = tool.Commit();
    }

    private void Add(Shape shape, Vector3 at, Vector3 size, string color, Vector3 rotation)
    {
        var basis = Basis.FromEuler(rotation).ScaledLocal(size);
        var normalMatrix = basis.Inverse().Transposed();
        var vertices = shape.Points;
        var normals = shape.Normals;
        tool.SetColor(new Color(color).SrgbToLinear());
        for (int i = 0; i < vertices.Length; i++)
        {
            tool.SetNormal((normalMatrix * normals[i]).Normalized());
            tool.AddVertex(basis * vertices[i] + at);
        }
        foreach (int i in shape.Indices)
            tool.AddIndex(index + i);
        index += vertices.Length;
    }

    private void Box(float x, float y, float z, float w, float h, float d, string color,
        float pitch = 0, float yaw = 0, float roll = 0) =>
        Add(box, new(x, y, z), new(w, h, d), color, new(pitch, yaw, roll));

    private void Oval(float x, float y, float z, float w, float h, float d, string color,
        float pitch = 0, float yaw = 0, float roll = 0) =>
        Add(detail ? round : simple, new(x, y, z), new(w, h, d), color, new(pitch, yaw, roll));
}
