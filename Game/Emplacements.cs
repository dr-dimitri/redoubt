using Godot;
using Redoubt;

internal sealed partial class Models
{
    // Original display miniatures in board coordinates. Their silhouettes, colours and
    // level of wear distinguish the pieces independently of camera rotation.
    private void Emplacement(Kind kind)
    {
        bool nest = kind == Kind.Nest;
        Surface(Finish.Earth);
        Loop("5c4936", 6, Segments * 2, (i, a) =>
        {
            float radius = i switch { 0 => .51f, 1 => .493f, 2 => .433f, 3 => .37f, 4 => .31f, _ => .0001f };
            float h = i switch { 0 => -.053f, 1 => .032f, 2 => .083f, 3 => .076f, _ => .039f };
            radius *= 1 + .047f * Mathf.Cos(a * 7) + .038f * Mathf.Sin(a * 13);
            return new(radius * Mathf.Cos(a), h + .006f * Mathf.Sin(a * 11), -radius * Mathf.Sin(a));
        });
        Surface(Finish.Wood);
        int half = detail ? 6 : 3;
        float width = .72f / (half * 2 + 1);
        for (int i = -half; i <= half; i++)
        {
            float x = i * width;
            float z = Mathf.Sqrt(.158f - x * x);
            Board(new(x, .051f, -z), new(x, .052f, z), width * .955f,
                .032f, i % 3 == 0 ? "7b5b40" : "654731");
        }

        Surface(Finish.Canvas);
        for (int row = 0; row < (nest ? 3 : 1); row++)
        for (int j = -5; j <= 5; j++)
        {
            if (row > 0 && Mathf.Abs(j) > 5 - row || row == 2 && Mathf.Abs(j) < 2)
                continue;
            float a = (j + (row % 2) * .46f) * .478f;
            float seed = j * 7.13f + row * 4.7f;
            float r = .416f - .009f * row + .016f * Mathf.Cos(4 * seed);
            var position = new Vector3(Mathf.Sin(a) * r, .109f + .076f * row
                + .005f * Mathf.Cos(seed), -Mathf.Cos(a) * r);
            Sack(position, -a + .131f * Mathf.Sin(2 * seed), .232f, 1 + .072f * Mathf.Cos(seed),
                ((j + row + 6) % 3) switch { 1 => "857052", 2 => "796749", _ => "a58d68" }, seed);
        }
        Crate(new(-.304f, .059f, .28f), -.42f);
        if (fine)
        {
            Surface(Finish.Earth);
            for (int i = 1; i < 38; i++)
            {
                float t = i * 2.4f, r = .432f + .07f * Mathf.Sin(4.29f * i);
                Oval(r * Mathf.Cos(t), .042f, r * Mathf.Sin(t), .073f, .051f, .051f,
                    i % 2 == 0 ? "5c4936" : "75614b", yaw: t);
            }
        }
        if (nest)
            Shelter();
        else
            Carriage(kind);
    }

    private void Shelter()
    {
        Surface(Finish.Wood);
        for (int s = -1; s <= 1; s += 2)
        {
            float x = s * .297f;
            Rod(new(x, .061f, .186f), new(x, .39f, .165f), .023f, "51402c");
            Rod(new(x, .065f, .006f), new(x, .396f, -.012f), .022f, "76543a");
            Board(new(x, .363f, -.087f), new(x, .382f, .261f), .043f, .042f, "5b402a");
            if (detail)
                Rod(new(x, .228f, .184f), new(x, .365f, -.012f), .012f, "795736");
        }
        for (int i = 0; i < 5; i++)
        {
            float y = .397f + .0045f * i, z = -.047f + i * .071f;
            Board(new(-.361f - .011f * Mathf.Sin(i), y, z), new(.347f, y, z), .069f, .025f,
                i % 2 == 0 ? "87603e" : "735137");
        }
        Surface(Finish.Canvas);
        for (int i = -1; i <= 1; i++)
            Sack(new(i * .21f, .466f, .161f), i * .12f, .222f, .93f, "8c785a", i);
        Surface(Finish.Paint);
        Box(.201f, .42f, .007f, .108f, .006f, .077f, banner, -.058f);
        if (detail)
            for (int s = -1; s <= 1; s += 2)
            for (int i = 0; i < 5; i++)
            {
                float y = .405f + .0045f * i, z = -.047f + i * .071f;
                Rod(new(s * .297f, y, z), new(s * .297f, y + .007f, z), .005f, "463932");
            }
        section = Group.Turning;
        Surface(Finish.Iron);
        for (int i = 0; i < 3; i++)
        {
            float a = i * Mathf.Tau / 3;
            Rod(new(0, .246f, 0), new(.165f * Mathf.Sin(a), .067f, -.165f * Mathf.Cos(a)),
                .015f, "394039");
        }
        Rod(new(0, .167f, 0), new(0, .292f, 0), .024f, "464641");
        Board(new(0, .291f, .122f), new(0, .291f, -.147f), .083f, .079f, "313632");
        Board(new(0, .333f, .129f), new(0, .333f, -.152f), .091f, .018f, "596059");
        var p = new Vector3(0, .305f, -.118f);
        Profile(p, Vector3.Forward, british ? "424d48" : "464741", [
            new(0, .034f), new(.019f, .044f), new(.33f, .043f), new(.345f, .035f),
            new(.35f, .017f), new(.39f, .017f), new(.396f, .026f),
            new(.423f, .024f), new(.423f, .012f), new(.409f, .0001f)]);
        if (!detail)
            return;
        for (int s = -1; s <= 1; s += 2)
        {
            Rod(new(.042f * s, .263f, .135f), new(.042f * s, .324f, .135f), .013f, "5e3926");
            for (int j = 0; j < 5; j++)
                Rod(new(s * .036f, .285f, j * .045f - .102f), new(s * .046f, .285f, j * .045f - .102f),
                    .005f, "8b8779");
        }
        for (int i = 0; i < (fine ? 15 : 2); i++)
        {
            float a = .02f + (fine ? i / 14f : i) * .303f;
            Rod(p + Vector3.Forward * a, p + Vector3.Forward * (a + .007f),
                .045f, i % 7 == 0 ? "64655b" : "363c3b", fine ? 24 : 12);
        }
        Surface(Finish.Canvas);
        for (int i = 0; i < 15; i++)
        {
            float t = i / 14f;
            Box(.04f + .141f * t, .31f - .184f * t * t, -.06f, .021f, .014f, .058f,
                i % 2 == 0 ? "937745" : "b69358", roll: -Mathf.Atan(2.6f * t));
        }
    }

    private void Wheel(Vector3 hub, float radius, int side, bool heavy)
    {
        var axis = Vector3.Right * side;
        float w = heavy ? .044f : .024f;
        int n = fine ? 64 : detail ? 36 : 18;
        Surface(Finish.Wood);
        Profile(hub, axis, british ? "7a5735" : "604936", [
            new(-w, radius - .031f), new(-w, radius - .009f), new(w, radius - .009f),
            new(w, radius - .031f), new(-w, radius - .031f)], sides: n);
        int spokes = heavy ? 14 : 12;
        for (int i = 0; i < spokes; i++)
        {
            float a = i * Mathf.Tau / spokes;
            var ray = new Vector3(0, Mathf.Cos(a), Mathf.Sin(a));
            var end = hub + ray * (radius - .021f);
            if (detail)
                Board(hub + axis * .01f, end, .021f, heavy ? .029f : .019f, i % 3 == 0 ? "9e7951" : "805e39");
            else
                Box(hub.X, hub.Y + ray.Y * radius * .44f, hub.Z + ray.Z * radius * .44f,
                    .022f, radius * .9f, .018f, "805e39", a);
            if (fine)
                Rod(end, end + axis * (w + .003f), .005f, "837967");
        }
        Surface(Finish.Iron);
        Profile(hub, axis, "423e37", [new(-w, radius - .014f), new(-w - .003f, radius - .005f),
            new(-w, radius), new(w, radius), new(w + .003f, radius - .005f),
            new(w, radius - .014f), new(-w, radius - .014f)], sides: n);
        Profile(hub, axis, steel, [new(-w, .046f), new(w, .048f),
            new(w + .01f, .036f), new(w + .03f, .03f), new(w + .032f, .0001f)]);
        if (!detail)
            return;
        Rod(hub + axis * (w + .029f), hub + axis * (w + .04f), .018f, "85745c");
        if (heavy)
            for (int i = 0; i < 24; i++)
            {
                float angle = i * Mathf.Tau / 24;
                Box(hub.X, hub.Y + radius * Mathf.Cos(angle), hub.Z + radius * Mathf.Sin(angle),
                    w * 2.18f, .013f, .04f, "534839", angle);
            }
    }

    private void Carriage(Kind type)
    {
        bool light = type == Kind.Light, heavy = type == Kind.Heavy;
        float r = light ? .127f : heavy ? .212f : .173f;
        float y = r + .067f;
        float track = light ? .182f : heavy ? .264f : .222f;
        var axis = new Vector3(0, y, -.043f);
        section = Group.Turning;
        Surface(Finish.Iron);
        Rod(axis - Vector3.Right * track, axis + Vector3.Right * track, .032f, "46423b");
        for (int s = -1; s <= 1; s += 2)
        {
            Wheel(axis + Vector3.Right * (s * track), r, s, heavy);
            Surface(Finish.Paint);
            Board(new(s * .082f, y + .021f, -.145f), new(s * .048f, .093f, .461f),
                heavy ? .098f : .063f, heavy ? .102f : .067f, steel);
            if (detail)
            {
                Board(new(s * .113f, y + .054f, -.122f), new(s * .079f, .128f, .407f),
                    .013f, .014f, "878472");
                for (int i = 0; i < 6; i++)
                {
                    var bolt = new Vector3(s * .082f, y + .021f, -.145f)
                        .Lerp(new(s * .048f, .093f, .461f), i / 6f);
                    Rod(bolt, bolt + Vector3.Right * (s * (heavy ? .054f : .037f)), .006f, "767364");
                }
            }
        }
        Board(new(-.135f, .087f, .435f), new(.135f, .087f, .435f), .084f, .05f, "514d40");
        float badge = Mathf.Lerp(.093f, y + .021f, .24f) + (heavy ? .052f : .032f);
        Board(new(0, badge - .008f, .342f), new(0, badge + .009f, .289f), .133f, .012f, banner);
        float pitch = light ? .48f : heavy ? .61f : .21f;
        float width = light ? .044f : heavy ? .088f : .052f;
        float reach = light ? .395f : heavy ? .628f : .665f;
        var center = axis + Vector3.Up * (heavy ? .148f : .111f);
        Vector3 run = new(0, Mathf.Sin(pitch), -Mathf.Cos(pitch));
        Vector3 At(float t) => center + run * t;
        if (type == Kind.Field)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                Box(s * .132f, .35f, -.207f, .147f, .278f, .019f, steel, .14f, s * .077f);
                Box(s * .218f, .348f, -.181f, .072f, .237f, .018f, steel, .14f, s * .56f);
                Box(s * .136f, .49f, -.19f, .157f, .014f, .028f, "858473");
                if (detail)
                    for (int k = 0; k < 5; k++)
                        Rod(new(.186f * s, .25f + k * .05f, -.243f + .007f * k),
                            new(.186f * s, .25f + k * .05f, -.207f + .007f * k), .006f, "a19d87");
            }
        }
        Board(At(-.201f) - Vector3.Up * width, At(.23f) - Vector3.Up * width,
            width * 2.57f, width * 1.49f, steel);
        Rod(center - Vector3.Right * .137f, center + Vector3.Right * .137f, width * .86f, "4f5344");
        Profile(center, run, steel, [new(-.218f, .0001f), new(-.217f, width * 1.08f),
            new(-.203f, width * 1.31f), new(-.136f, width * 1.31f), new(-.124f, width * 1.16f),
            new(.16f, width * 1.09f), new(.185f, width * .92f), new(reach - .049f, width * .7f),
            new(reach - .044f, width * .82f), new(reach, width * .82f),
            new(reach + .002f, width * .47f), new(reach - .102f, width * .42f)]);
        Surface(Finish.Iron);
        Rod(At(reach - .114f), At(reach - .093f), width * .55f, "151516");
        if (!detail)
            return;
        foreach (float t in new[] { -.19f, -.139f, .134f, .163f, reach - .019f })
            Rod(At(t), At(t + .011f), width * (t < 0 ? 1.36f : t < .2f ? 1.15f : .856f),
                t < 0 ? "5d5c4c" : "484c42", Segments);
        for (int s = -1; s <= 1; s += 2)
        {
            Rod(center + Vector3.Right * (s * .139f), center + Vector3.Right * (s * .151f),
                .022f, "a18d68");
            Board(new(s * .119f, y + .002f, -.12f), new(s * .119f, center.Y, -.04f),
                .023f, .086f, steel);
        }
    }
}
