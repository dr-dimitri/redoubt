using Godot;
using System;

internal sealed partial class Models
{
    // Vertex channels shared with Field.gdshader. One cached surface per side and LOD.
    private enum Finish { Wood, Canvas, Paint, Iron, Earth, Cord, Wicker, Roundel, Cross,
        WingBlue, WingGold, BodyBlue, BodyGold, Rudder, Grass,
        Brick, Plaster, Slate, Zinc, Siding, Window, Shard, Lamp }
    private enum Group { Ground, Turning, Aloft, Cable, Airframe, Propeller, Windsock, Pennant }
    private Group section;
    private void Surface(Finish material) => tool.SetUV(new((float)material, (float)section));
    private int Segments => fine ? 32 : detail ? 16 : 9;
    private static float Flat(float n, float power) => Mathf.Sign(n) * Mathf.Pow(Mathf.Abs(n), power);

    private void Loop(string color, int rows, int count, Func<int, float, Vector3> sample, bool burlap = false)
    {
        var points = new Vector3[rows * count];
        for (int j = 0; j < rows; j++)
        for (int i = 0; i < count; i++)
            points[j * count + i] = sample(j, i * Mathf.Tau / count);
        tool.SetColor(new Color(color).SrgbToLinear());
        for (int j = 0; j < rows; j++)
        for (int i = 0; i < count; i++)
        {
            int k = j * count + i, a = j * count + (i + 1) % count;
            int b = j * count + (i + count - 1) % count;
            var along = points[j + 1 < rows ? k + count : k] - points[j > 0 ? k - count : k];
            var normal = (points[a] - points[b]).Cross(along).Normalized();
            if (burlap)
                tool.SetUV2(new((float)j / (rows - 1), Mathf.Cos(i * Mathf.Tau / count)));
            tool.SetNormal(normal.LengthSquared() < .5f ? Vector3.Up : normal);
            tool.AddVertex(points[k]);
            if (j == 0)
                continue;
            tool.AddIndex(index + k - count);
            tool.AddIndex(index + k);
            tool.AddIndex(index + a);
            tool.AddIndex(index + k - count);
            tool.AddIndex(index + a);
            tool.AddIndex(index + a - count);
        }
        if (burlap)
            tool.SetUV2(Vector2.Zero);
        index += points.Length;
    }

    private readonly record struct Slice(float Z, float X, float Y = 0);
    private void Profile(Vector3 origin, Vector3 axis, string color, Slice[] rings,
        float power = 1, int sides = 0)
    {
        axis = axis.Normalized();
        var u = axis.Cross(Mathf.Abs(axis.Y) < .96f ? Vector3.Up : Vector3.Back).Normalized();
        var v = axis.Cross(u);
        Loop(color, rings.Length, sides > 0 ? sides : Segments, (j, a) =>
        {
            var r = rings[j];
            return origin + axis * r.Z + u * (Flat(Mathf.Cos(a), power) * r.X)
                + v * (Flat(Mathf.Sin(a), power) * (r.Y == 0 ? r.X : r.Y));
        });
    }

    private void Rod(Vector3 start, Vector3 end, float radius, string color, int sides = 0)
    {
        var delta = end - start;
        int n = sides > 0 ? sides : fine ? 10 : detail ? 7 : 5;
        float len = delta.Length();
        Profile(start, delta, color, [new(0, .0001f), new(0, radius),
            new(len, radius), new(len, .0001f)], sides: n);
    }

    private void Board(Vector3 a, Vector3 b, float width, float height, string tint)
    {
        float length = (b - a).Length(), x = width * .5f, y = height * .5f;
        float edge = Mathf.Min(.005f, length * .12f);
        Profile(a, b - a, tint, [new(0, .0001f), new(0, x * .91f, y * .92f),
            new(edge, x, y), new(length - edge, x, y),
            new(length, x * .94f, y * .95f), new(length, .0001f)], .22f, fine ? 16 : 8);
    }

    private void Sack(Vector3 center, float yaw, float length, float size, string dye, float seed)
    {
        var turn = Basis.FromEuler(new(.045f * Mathf.Cos(7 * seed), yaw, .085f * Mathf.Sin(seed)));
        var rows = fine ? 15 : detail ? 9 : 5;
        Loop(dye, rows, fine ? 20 : detail ? 12 : 7, (i, a) =>
        {
            float t = i * 2f / (rows - 1) - 1;
            float w = Mathf.Pow(Mathf.Max(.000001f, 1 - t * t * t * t), .32f);
            float pressure = Mathf.Sin(16 * t + 6 * a + seed) * t * t;
            float cloth = 1 + .142f * pressure + .061f * Mathf.Cos(a * 3 + t * 5 + seed);
            float y = .046f * Flat(Mathf.Cos(a), .63f) * w * cloth - .003f * Mathf.Cos(7 * t + seed);
            float z = .074f * Flat(Mathf.Sin(a), .65f) * w * (1 + .073f * pressure)
                + .007f * Mathf.Sin(4 * t + seed);
            return center + turn * new Vector3(t * length / 2, size * y, size * z);
        }, burlap: true);
    }

    private void Crate(Vector3 p, float yaw)
    {
        Vector3 At(float x, float y, float z) => p + new Vector3(x, y, z).Rotated(Vector3.Up, yaw);
        Surface(Finish.Wood);
        Box(p.X, p.Y + .053f, p.Z, .18f, .106f, .124f, "795635", yaw: yaw);
        if (!detail)
            return;
        for (int i = -1; i <= 1; i++)
            Board(At(-.093f, .111f, .041f * i), At(.093f, .111f, .041f * i),
                .039f, .011f, i == 0 ? "ab8258" : "967446");
        Surface(Finish.Iron);
        foreach (float x in new[] { -.062f, .062f })
        {
            var at = At(x, .059f, 0);
            Box(at.X, at.Y, at.Z, .012f, .12f, .13f, "504736", yaw: yaw);
        }
    }
}
