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
    private readonly Shape cylinder = new(new CylinderMesh { Height = 1, RadialSegments = 12, Rings = 1 });
    private readonly Dictionary<(Kind?, Side, FigureMesh.Quality, int, Condition, bool), Mesh> cache = [];
    private readonly SurfaceTool tool = new();
    private int index;
    private bool detail, fine, british;
    private readonly ShaderMaterial finish = new() { Shader = GD.Load<Shader>("res://Field.gdshader") };
    private string cloth = "", steel = "", banner = "";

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
        british = side == Side.Blue;
        detail = quality != FigureMesh.Quality.Distant;
        fine = quality == FigureMesh.Quality.Fine;
        cloth = british ? "916c44" : "697475";
        steel = british ? "736744" : "465356";
        banner = british ? "518fb1" : "c67a38";
        index = 0;
        tool.Clear();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        tool.SetMaterial(finish);
        tool.SetUV2(Vector2.Zero);
        section = Group.Ground;
        Surface(Finish.Wood);
        switch (type)
        {
            case null: Building(false, variant, damage, occupied); break;
            case Kind.HQ: Building(true, british ? 0 : 1, damage); break;
            case Kind kind when damage == Condition.Ruin: Remains(kind); break;
            case Kind.Balloon: Balloon(); break;
            case Kind.Biplane: Biplane(); break;
            case Kind.Airfield: Aerodrome(damage); break;
            case Kind.Wire or Kind.Sandbags: Barrier(type.Value, variant); break;
            default: Emplacement(type.Value); break;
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

    private void Drum(float x, float y, float z, float w, float h, float d, string color,
        float pitch = 0, float roll = 0) =>
        Add(cylinder, new(x, y, z), new(w, h, d), color, new(pitch, 0, roll));
}
