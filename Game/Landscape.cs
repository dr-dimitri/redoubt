using Godot;
using Redoubt;
using System;
using System.Collections.Generic;

internal sealed class Landscape(Scenario map)
{
    private readonly Random rng = new(map.IsVillage ? 23 : 1);
    private readonly List<(Transform3D Transform, Color Color)> blocks = [];
    private readonly bool village = map.IsVillage;

    private float Random(float min, float max) => rng.NextSingle() * (max - min) + min;
    private static Vector3 Point(float x, float y, float z) => new(x, y, z);

    public void Build(Node3D root)
    {
        var terrain = new SurfaceTool();
        terrain.Begin(Mesh.PrimitiveType.Triangles);
        const int subdivisions = 5;
        int columns = (map.Board.Width + 12) * subdivisions;
        int rows = (map.Board.Height + 12) * subdivisions;
        for (int j = 0; j <= rows; j++)
        for (int i = 0; i <= columns; i++)
        {
            float x = i / (float)subdivisions - 6;
            float z = j / (float)subdivisions - 6;
            var cell = new Cell(Mathf.RoundToInt(x), Mathf.RoundToInt(z));
            bool inside = cell.X >= 0 && cell.Y >= 0 && cell.X < map.Board.Width && cell.Y < map.Board.Height;
            char tile = inside ? map.Terrain(cell) : '.';
            float height = inside ? map.Elevation(cell) : map.Elevation(new Cell(
                Math.Clamp(cell.X, 0, map.Board.Width - 1), Math.Clamp(cell.Y, 0, map.Board.Height - 1)));
            float radius = new Vector2(x - cell.X, z - cell.Y).Length();
            if (tile == 'O')
                height -= .35f * (1 - Mathf.SmoothStep(.15f, .52f, radius));
            if (tile == '~' && radius > .36f)
                height += .21f;
            float road = village ? Road(x, z, tile) : 0;
            float mud = tile is '~' or 'v' or 'O' ? .85f : 0;
            terrain.SetColor(new Color(road, mud, 0));
            terrain.AddVertex(new Vector3(x, height + Random(-.04f, .04f), z));
            if (j == 0 || i == 0)
                continue;
            int k = j * (columns + 1) + i;
            int top = k - columns - 1;
            terrain.AddIndex(top - 1);
            terrain.AddIndex(top);
            terrain.AddIndex(k);
            terrain.AddIndex(top - 1);
            terrain.AddIndex(k);
            terrain.AddIndex(k - 1);
        }
        terrain.GenerateNormals();
        root.AddChild(new MeshInstance3D
        {
            Mesh = terrain.Commit(),
            MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://Ground.gdshader") }
        });

        for (int y = 0; y < map.Board.Height; y++)
        for (int x = 0; x < map.Board.Width; x++)
        {
            var cell = new Cell(x, y);
            var position = new Vector3(x, map.Elevation(cell), y);
            switch (map.Terrain(cell))
            {
                case '#': House(position); break;
                case 'T': Tree(position); break;
                case '~': Trench(position, cell); break;
                case 'O': Rubble(position, 16); break;
                case '=': Rubble(position, 3); break;
                default:
                    Rubble(position, 5);
                    Grass(position);
                    break;
            }
        }
        var batch = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = new BoxMesh { Material = new StandardMaterial3D { VertexColorUseAsAlbedo = true } },
            InstanceCount = blocks.Count
        };
        for (int i = 0; i < blocks.Count; i++)
        {
            batch.SetInstanceTransform(i, blocks[i].Transform);
            batch.SetInstanceColor(i, blocks[i].Color);
        }
        root.AddChild(new MultiMeshInstance3D { Multimesh = batch });
    }

    private static float Road(float x, float z, char tile)
    {
        float distance = Mathf.Abs(z + x * .515f - 11.35f);
        if (z > 1.65f && z < 5.85f)
            distance = Mathf.Min(distance, Mathf.Abs(x - 11));
        if (z > 6.7f)
            distance = Mathf.Min(distance, Mathf.Abs(x - 15));
        float path = 1 - Mathf.SmoothStep(.29f, .72f, distance);
        return Mathf.Max(path, tile == '=' ? .29f : 0);
    }

    private void Block(Vector3 at, Vector3 size, string color, float yaw = 0, float tilt = 0)
    {
        var basis = Basis.FromEuler(new Vector3(0, yaw, tilt)).ScaledLocal(size);
        blocks.Add((new Transform3D(basis, at), new Color(color).SrgbToLinear() * Random(.7f, 1.05f)));
    }

    private void Grass(Vector3 p)
    {
        int count = village ? 7 : 12;
        for (int i = 0; i < count; i++)
        {
            var tuft = p + Point(Random(-.48f, .48f), .04f, Random(-.48f, .48f));
            Block(tuft, new(.018f, Random(.06f, .2f), .025f), i % 2 == 0 ? "938348" : "606238",
                Random(0, 3), Random(-.5f, .5f));
        }
    }

    private void Rubble(Vector3 p, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float scale = Random(.03f, .1f);
            Block(p + Point(Random(-.48f, .48f), .015f, Random(-.48f, .48f)),
                new(scale, scale * .6f, scale), i % 2 == 0 ? "514239" : "998062", Random(0, 3));
        }
    }

    private void Trench(Vector3 p, Cell cell)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            var neighbor = cell with { X = cell.X + side };
            if (neighbor.X < 0 || neighbor.X >= map.Board.Width || map.Terrain(neighbor) == '~')
                continue;
            for (int n = 0; n < 5; n++)
                Block(p + Point(.37f * side, .11f, n * .2f - .4f), new(.15f, .24f, .185f), "968066");
            Block(p + Point(.28f * side, .1f, 0), new(.045f, .22f, .98f), "664533");
        }
        for (int n = 0; n < 7; n++)
            Block(p + Point(0, .03f, n * .14f - .42f), new(.4f, .035f, .105f), "765640");
    }

    private void Tree(Vector3 p)
    {
        Block(p + Vector3.Up * .64f, new(.135f, 1.4f, .14f), "4a3729", .2f, .09f);
        for (int i = 0; i < 8; i++)
        {
            float yaw = Random(0, Mathf.Tau);
            var tip = p + Point(.22f * Mathf.Cos(yaw), Random(.68f, 1.45f), -.22f * Mathf.Sin(yaw));
            Block(tip, new(.055f, .72f, .06f), "503e32", yaw, -.85f);
            if (village && i % 2 == 0)
                Block(tip + Vector3.Up * .27f, new(.56f, .46f, .52f), "555835", yaw, .4f);
        }
    }

    private void House(Vector3 p)
    {
        bool roof = rng.Next(3) == 0;
        Block(p, new(.98f, .25f, .88f), "685240");
        for (int i = 0; i < 5; i++)
        {
            float x = i * .19f - .38f;
            float h = roof ? .85f : Random(.22f, .9f);
            Block(p + Point(x, h / 2, -.36f), new(.2f, h, .12f), "ae8664");
            if (i != 2)
                Block(p + Point(x, h / 2, .36f), new(.19f, h, .12f), "9b704d");
            if (i == 1 || i == 4)
                Block(p + Point(x, h * .65f, .435f), new(.12f, .2f, .035f), "342a25");
        }
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Block(p + Point(.42f * sign, .35f, 0), new(.09f, .69f, .76f), "946649");
            if (roof)
            {
                for (int tile = 0; tile < 6; tile++)
                    Block(p + Point(sign * (.05f + tile * .09f), 1.09f - tile * .054f, 0),
                        new(.132f, .055f, .98f), "504947", 0, sign * -.48f);
            }
            else
                Block(p + Point(sign * .22f, .34f, 0), new(.08f, .08f, .93f), "483624", sign * .33f, .1f);
        }
        Block(p + Point(-.25f, .67f, -.24f), new(.15f, 1.34f, .15f), "774839");
        Rubble(p + Vector3.Up * .13f, 24);
    }
}
