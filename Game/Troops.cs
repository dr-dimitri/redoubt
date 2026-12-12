using Godot;
using Redoubt;
using System.Collections.Generic;
using Side = Redoubt.Side;

internal sealed class Troops
{
    private sealed record Figure(Node3D Root, Node3D Left, Node3D Right);
    private readonly Dictionary<int, Figure> figures = [];
    private readonly Node3D holder = new();
    private double phase;

    public Troops(Node3D parent)
    {
        parent.AddChild(holder);
    }

    private static void Part(Node3D parent, Vector3 position, Vector3 size, string color, bool round = false)
    {
        PrimitiveMesh shape = round ? new SphereMesh { RadialSegments = 12, Rings = 6 } : new BoxMesh();
        shape.Material = new StandardMaterial3D { AlbedoColor = new Color(color) };
        parent.AddChild(new MeshInstance3D { Position = position, Scale = size, Mesh = shape });
    }

    private Figure Create(Side side)
    {
        bool allied = side == Side.Blue;
        string coat = allied ? "908056" : "69716a";
        string helmet = allied ? "6a6240" : "414b48";
        var root = new Node3D();
        holder.AddChild(root);
        var left = new Node3D { Position = new(-.07f, .29f, 0) };
        var right = new Node3D { Position = new(.07f, .29f, 0) };
        foreach (var leg in new[] { left, right })
        {
            root.AddChild(leg);
            Part(leg, new(0, -.12f, 0), new(.107f, .23f, .125f), coat);
            Part(leg, new(0, -.2f, 0), new(.11f, .11f, .13f), "4a4134");
            Part(leg, new(0, -.255f, -.024f), new(.115f, .075f, .17f), "302620");
        }
        Part(root, new(0, .41f, 0), new(.27f, .32f, .19f), coat);
        Part(root, new(0, .34f, 0), new(.29f, .05f, .21f), "44301e");
        Part(root, new(0, .46f, .135f), new(.235f, .24f, .12f), "64543a");
        foreach (int sideSign in new[] { -1, 1 })
        {
            Part(root, new(.17f * sideSign, .44f, -.01f), new(.082f, .24f, .115f), coat);
            Part(root, new(.08f * sideSign, .47f, -.1f), new(.035f, .2f, .025f), "59432b");
            Part(root, new(.085f * sideSign, .33f, -.12f), new(.09f, .08f, .05f), "6b472e");
        }
        Part(root, new(0, .625f, -.02f), new(.195f, .22f, .2f), "bd8863", true);
        Part(root, new(0, .703f, 0), new(.26f, .17f, .27f), helmet, true);
        Part(root, new(0, .693f, 0), allied ? new(.36f, .042f, .36f) : new(.3f, .09f, .315f), helmet, true);
        return new Figure(root, left, right);
    }

    public void Update(Scenario map, Session game, double delta)
    {
        if (!game.Match.Paused && !game.Match.Finished)
            phase += delta * 17;
        var view = game.View;
        foreach (var figure in figures.Values)
            figure.Root.Visible = false;
        int index = 0;
        foreach (var squad in view.Own)
            Place(index++, game.Player, squad.Cell, squad.Rest > 0);
        foreach (var contact in view.Contacts)
            Place(index++, game.Computer, contact.Cell, contact.Rest > 0);

        void Place(int slot, Side side, Cell cell, bool resting)
        {
            if (!figures.TryGetValue(slot, out var figure))
                figures[slot] = figure = Create(side);
            var body = figure.Root;
            body.Visible = true;
            var target = new Vector3(cell.X + (side == Side.Blue ? -.13f : .13f), map.Elevation(cell) + .04f, cell.Y);
            var offset = target - body.Position;
            bool walking = offset.Length() is > .015f and < 1.65f;
            if (walking && !game.Match.Paused)
            {
                body.Rotation = new Vector3(0, Mathf.Atan2(-offset.X, -offset.Z), 0);
                body.Position = body.Position.MoveToward(target, (float)delta * 5);
            }
            else if (!walking)
                body.Position = target;
            float swing = walking ? Mathf.Sin((float)phase) * .57f : 0;
            figure.Left.Rotation = new Vector3(swing, 0, 0);
            figure.Right.Rotation = new Vector3(-swing, 0, 0);
            body.Scale = new Vector3(1, resting ? .67f : 1, 1);
        }
    }
}
