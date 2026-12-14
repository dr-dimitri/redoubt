using Godot;
using Redoubt;
using System;
using System.Collections.Generic;
using Side = Redoubt.Side;

// The three articulated pieces use the same local coordinates at rest.
// Pivot offsets are applied only once, when writing the vertices.
internal sealed partial class FigureMesh
{
    internal enum Part { Torso, Thigh, Shin }
    internal enum Quality { Distant, Standard, Fine }
    internal static Quality Detail(float span) =>
        span < 3.8f ? Quality.Fine : span < 10 ? Quality.Standard : Quality.Distant;

    internal const float Scale = 1f / 240, Hip = 94, Knee = 49;
    private const float Tau = Mathf.Tau;
    private enum Fabric { Wool, Canvas, Hide, Skin, Metal, Enamel, Grain, Hair }
    private readonly record struct Dye(string Tint, Fabric Type = Fabric.Wool);
    private readonly record struct Ring(float Y, float Width, float Depth, float Z = 0, float X = 0);
    private readonly record struct Section(Vector3 At, float Width, float Depth);
    private readonly Dictionary<(Kind, Side, Quality, Part, int, bool), Mesh> cache = [];
    private readonly ShaderMaterial finish = new() { Shader = GD.Load<Shader>("res://Uniform.gdshader") };
    private readonly SurfaceTool tool = new();
    private enum Region { Legs, Upper, Coat, Head, LeftArm, RightArm, Prop }
    private Region region;
    private int index;
    private float pivot;
    private Quality quality;
    private bool Fine => quality == Quality.Fine;
    private bool Near => quality != Quality.Distant;
    private int Sides => Fine ? 32 : Near ? 16 : 9;

    public FigureMesh()
    {
        finish.SetShaderParameter("portraits", GD.Load<Texture2D>("res://Faces.png"));
        finish.SetShaderParameter("cloth",Workshop.Bake("Linen"));
    }

    public Mesh Get(Kind type, Side side, Quality level, Part part = Part.Torso, int grade = 0, bool bayonet = false)
    {
        bayonet &= type==Kind.Infantry && part==Part.Torso;
        if (part != Part.Torso)
            type = Kind.Infantry;
        var key = (type, side, level, part, type==Kind.Officer ? grade : 0, bayonet);
        if (cache.TryGetValue(key, out var existing))
            return existing;
        quality = level;
        Palette(side == Side.Blue);
        pivot = part switch { Part.Thigh => Hip, Part.Shin => Knee, _ => 0 };
        index = 0;
        tool.Clear();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        tool.SetMaterial(finish);
        region = Region.Legs;
        switch (part)
        {
            case Part.Torso:
                region = Region.Coat;
                Coat();
                region = Region.Head;
                Head();
                region = Region.Upper;
                if (type.SupportRole())
                    Garment(type==Kind.Medic ? "Satchel" : $"Officer{side}G{grade}L");
                else
                    Equipment(type);
                Arms(type==Kind.Medic);
                region = Region.Prop;
                if (type==Kind.Officer)
                    Garment("Sidearm");
                else if (type!=Kind.Medic)
                    CarriedProp(type,bayonet);
                break;
            case Part.Thigh: Trousers(); break;
            case Part.Shin: Boots(); break;
        }
        return cache[key] = tool.Commit();
    }

    // Imported clothing and helmets share the figure's current animation
    // region and use centimetres, like the rest of the articulated torso.
    private void Garment(string style, Transform3D? placement = null)
    {
        string name = style+(int)quality;
        using var arrays = Workshop.Get(name).SurfaceGetArrays(0);
        var points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        var colours = arrays[(int)Mesh.ArrayType.Color].AsColorArray();
        var finishes = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
        var indices = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
        for (int i=0;i<points.Length;i++)
        {
            if (placement is Transform3D pose)
            {
                points[i] = pose * points[i];
                normals[i] = pose.Basis * normals[i];
            }
            tool.SetUV2(region==Region.LeftArm ? new Vector2(ArmWeight(points[i]),0) : Vector2.Zero);
            tool.SetNormal(normals[i]);
            tool.SetUV(new(Mathf.Floor(finishes[i].X),(float)region));
            tool.SetColor(colours[i]);
            tool.AddVertex(points[i]*Scale);
        }
        foreach (int i in indices) tool.AddIndex(index+i);
        index += points.Length;
    }

    private static float S(float x, float power) => Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), power);
    private static float Smooth(float a, float b, float x) => Mathf.SmoothStep(a, b, x);
    private static float G(float x) => Mathf.Exp(-x * x);

    // Closed loops with continuous normals, shared vertices and clockwise winding.
    // The projected UVs on the head are attached to the mesh and rotate with it.
    private void Shell(Dye dye, int n, int rows, Func<int, float, Vector3> sample, bool face = false)
    {
        var tint = new Color(dye.Tint).SrgbToLinear();
        tool.SetUV(new Vector2((float)dye.Type, (float)region));
        var vertices = new Vector3[n * rows];
        for (int j = 0; j < rows; j++)
        for (int i = 0; i < n; i++)
            vertices[j * n + i] = sample(j, Tau * i / n);

        for (int j = 0; j < rows; j++)
        for (int i = 0; i < n; i++)
        {
            int k = j * n + i, a = j * n + (i + 1) % n, b = j * n + (i + n - 1) % n;
            var v = vertices[k];
            var left = (v - vertices[b]).Normalized();
            var right = (vertices[a] - v).Normalized();
            var below = j > 0 ? (v - vertices[k - n]).Normalized() : Vector3.Zero;
            var above = j + 1 < rows ? (vertices[k + n] - v).Normalized() : Vector3.Zero;
            var normal = (below + above).Cross(left + right).Normalized();
            if (normal.LengthSquared() < .5f)
                normal = Vector3.Up;
            float shading = .98f + .4f * Mathf.Min(0, normal.Dot(below - above));
            if (dye.Type == Fabric.Skin && !face)
                shading *= .83f - .22f * G((v.Y - 156) / 3.2f);
            var color = tint * shading;
            color.A = face ? Smooth(.23f, .72f, Mathf.Cos(Tau * i / n)) *
                Smooth(153, 155, v.Y) * (1 - Smooth(171, 174, v.Y)) : 0;
            tool.SetColor(color);
            tool.SetUV2(face ? new Vector2(v.X, v.Y - 165) :
                region is Region.LeftArm or Region.RightArm ? new Vector2(ArmWeight(v), 0) : Vector2.Zero);
            tool.SetNormal(normal);
            tool.AddVertex((v - Vector3.Up * pivot) * Scale);
            if (j == 0)
                continue;
            tool.AddIndex(index + k - n);
            tool.AddIndex(index + a - n);
            tool.AddIndex(index + a);
            tool.AddIndex(index + k - n);
            tool.AddIndex(index + a);
            tool.AddIndex(index + k);
        }
        index += vertices.Length;
    }

    private void Loft(Dye color, Ring[] rings, float power = 1,
        Func<Vector3, float, Vector3>? shape = null, int sides = 0, bool face = false)
    {
        Shell(color, sides > 0 ? sides : Sides, rings.Length, (j, angle) =>
        {
            var r = rings[j];
            var v = new Vector3(r.X + S(Mathf.Sin(angle), power) * r.Width,
                r.Y, r.Z - S(Mathf.Cos(angle), power) * r.Depth);
            return shape == null ? v : shape(v, angle);
        }, face);
    }

    // Sweep an elliptical or flattened cross-section along a space curve.
    private void Sweep(Dye color, Vector3 across, Section[] path, int sides = 8, float power = 1)
    {
        var axes = new (Vector3 X, Vector3 Z)[path.Length];
        for (int i = 0; i < path.Length; i++)
        {
            var here = path[i].At;
            var before = i == 0 ? Vector3.Zero : (here - path[i - 1].At).Normalized();
            var after = i == path.Length - 1 ? Vector3.Zero : (path[i + 1].At - here).Normalized();
            var forward = (before + after).Normalized();
            if (Mathf.Abs(forward.Dot(across)) > .99f)
                across = Mathf.Abs(forward.Y) < .9f ? Vector3.Up : Vector3.Right;
            var depth = across.Cross(forward).Normalized();
            across = forward.Cross(depth).Normalized();
            axes[i] = (across * path[i].Width, depth * path[i].Depth);
        }
        Shell(color, sides, path.Length, (i, a) =>
        {
            var v = axes[i].X * S(Mathf.Sin(a), power) - axes[i].Z * S(Mathf.Cos(a), power);
            if (Near && color.Type == Fabric.Wool && path.Length > 10)
            {
                float t = (float)i / (path.Length - 1);
                float bend = G((t - .55f) / .22f);
                v *= 1 + .091f * bend * Mathf.Sin(a * 3 + t * 38) + .036f * Mathf.Cos(a * 7 - t * 5);
            }
            return path[i].At + v;
        });
    }

    private void Cord(Dye dye, float radius, params Vector3[] points) =>
        Sweep(dye, Vector3.Right, Array.ConvertAll(points, p => new Section(p, radius, radius)), Fine ? 7 : 5);

    private void Strap(Dye dye, float width, float depth, Vector3 axis, params Vector3[] points) =>
        Sweep(dye, axis, Array.ConvertAll(points, p => new Section(p, width * .5f, depth * .5f)), 8, .33f);

    private void Stud(Dye color, Vector3 at, float radius, Vector3 direction)
    {
        var axis = Mathf.Abs(direction.X) < .9f ? Vector3.Right : Vector3.Up;
        Sweep(color, axis, [new(at, radius, radius),
            new(at + direction * radius * .44f, radius * .86f, radius * .86f),
            new(at + direction * radius * .63f, .035f, .035f)], Fine ? 10 : 6);
    }

    private void Buckle(Vector3 at, float width, float height, Dye dye)
    {
        var x = Vector3.Right * (width * .5f);
        var y = Vector3.Up * (height * .5f);
        float r = Mathf.Min(width * .066f, .29f);
        Cord(dye, r, at - x - y, at - x + y, at + x + y, at + x - y, at - x - y);
        if (Fine)
            Cord(dye, r * .8f, at - y, at + y);
    }
}
