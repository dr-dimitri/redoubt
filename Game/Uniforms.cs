using Godot;
using Redoubt;

internal sealed partial class FigureMesh
{
    private bool british;
    private Dye wool, seam, web, trim, buttons, coatEdge;
    private static readonly Dye Boot = new("3b3028", Fabric.Hide);
    private static readonly Dye Sole = new("231f1c", Fabric.Hide);
    private static readonly Dye Bag = new("897255", Fabric.Canvas);
    private static readonly Dye Yarn = new("ae9775", Fabric.Canvas);

    private void Palette(bool allied)
    {
        british = allied;
        wool = new(british ? "826341" : "636c64");
        seam = new(british ? "57422f" : "494b45");
        coatEdge = new(british ? "8a6c4a" : "74746a");
        trim = new(british ? "684c32" : "4c554a");
        web = british ? new("c3a475", Fabric.Canvas) : new("473329", Fabric.Hide);
        buttons = new(british ? "b3985c" : "928a74", Fabric.Metal);
    }

    private Vector3 Drape(Vector3 p, float a)
    {
        float hem = british ? 86 : 45;
        float fall = 1 - Smooth(hem, 113, p.Y);
        float folds = Mathf.Cos(a * 7 + .016f * p.Y) + .47f * Mathf.Cos(a * 13 + p.Y * .027f);
        float tension = G((p.Y - 117) / 8) * Mathf.Sin(p.Y * 1.25f + 2.5f * Mathf.Sin(3 * a));
        float width = 1 + (Fine ? .071f : .037f) * fall * folds + .037f * tension;
        if (!british)
        {
            // Centre vent and the two long pleats either side of the back seam.
            float fromBack = Mathf.Abs(a - Mathf.Pi);
            width -= fall * (.19f * G(fromBack / .092f) + .11f * G((fromBack - .53f) / .12f));
            p.Y += 1.6f * fall * Mathf.Sin(a + .57f);
        }
        p.X *= width;
        p.Z *= width;
        p.Y += fall * (.76f * Mathf.Cos(4 * a) + .68f * Mathf.Sin(3 * a));
        return p;
    }

    private void Coat(Kind type)
    {
        float hem = british ? 86 : 45;
        float w = british ? 21.8f : 26.4f, depth = british ? 14.8f : 17.7f;
        if (type == Kind.Infantry)
            Garment(british ? "Khaki" : "Grey");
        else
            Loft(wool, [new(hem, w - .77f, depth - .9f), new(hem + .39f, w, depth),
                new(hem + 1.46f, w - .04f, depth), new(british ? 91 : 61, british ? 21.4f : 25.6f, british ? 14.5f : 16.8f),
                new(british ? 95 : 81, british ? 21.03f : 23.2f, 14.9f), new(99, 20.43f, 14.1f),
                new(105, 18.6f, 13.26f), new(110, 17.05f, 12.02f), new(113, 16.6f, 11.84f),
                new(115.3f, 17.28f, 12.37f), new(117, 18.43f, 13.02f),
                new(118, 18.56f, 13.49f), new(119.1f, 18.22f, 12.97f),
                new(120.3f, 18.34f, 13.34f), new(125, 19.04f, 13.51f),
                new(132, 20.4f, 14.32f, -.57f), new(137, 21.38f, 13.18f, -.9f),
                new(141, 21.32f, 11.32f, -.9f), new(143.8f, 19.53f, 9.84f, -.61f),
                new(146, 14.46f, 8.44f, -.51f), new(148, 8.64f, 7.18f, -.7f),
                new(148.6f, 4.12f, 4.32f, -.5f)], .85f, Drape, Fine ? 48 : Sides);
        Loft(trim, [new(145, 9.92f, 8.64f, -.84f), new(150.7f, 7.96f, 7.57f, -.83f),
            new(151.3f, 7.27f, 7.22f, -.77f), new(151.26f, 5.39f, 5.58f, -.72f)]);
        Loft(web, [new(110, 17.49f, 12.45f), new(110.3f, 18.03f, 13.14f),
            new(114.9f, 18.07f, 13.21f), new(115.25f, 17.68f, 12.59f)], .82f);
        if (!Near)
            return;
        // Front overlap, lapels, fastening line and stitched hem.
        Strap(wool, 3.27f, .8f, Vector3.Right, new(1, hem + .8f, -depth - .6f),
            new(.86f, 96, -14.68f), new(.72f, 109.9f, -12.35f),
            new(.72f, 115.3f, -12.94f), new(.55f, 120, -13.6f), new(.47f, 131, -15.08f),
            new(.32f, 138, -14.09f), new(.18f, 146, -9.74f));
        Cord(seam, .19f, new(-.66f, hem + 1, -depth - .98f), new(-1, 96, -15),
            new(-1, 109.9f, -12.82f), new(-1, 115, -13.2f), new(-1.23f, 132, -15.38f),
            new(-1.3f, 138, -14.48f), new(-1.43f, 145, -10.34f));
        foreach (var (y, z) in new (float, float)[] { (143, -12.54f), (136.25f, -15.1f),
                     (129.5f, -15.6f), (122.75f, -14.51f), (116.6f, -13.97f),
                     (106, -13.8f), (99, -14.82f), (92, -15.29f), (85, -15.8f), (78, -16.23f) })
            if (!british || y >= 106)
                Stud(buttons, new(.64f, y, z), british ? .88f : 1.03f, Vector3.Forward);
        Buckle(new(.45f, 112.6f, -13.9f), 5.72f, 4.89f, buttons);
        if (!british)
        {
            Strap(buttons, 5.38f, .48f, Vector3.Right, new(.45f, 110.49f, -13.69f), new(.45f, 114.71f, -13.69f));
            Stud(Edge, new(.45f, 112.6f, -14.11f), 1.36f, Vector3.Forward);
        }
        foreach (int side in new[] { -1, 1 })
        {
            Sweep(trim, Vector3.Right, [
                new(new(4.24f * side, 150.16f, -7.49f), 3.93f, .78f),
                new(new(5.42f * side, 147.12f, -9.13f), 5.37f, .87f),
                new(new(6.78f * side, 145.23f, -10.87f), 4.57f, .91f),
                new(new(8.72f * side, 141.86f, -11.82f), .53f, .46f)], 10, .46f);
            if (Fine)
                Cord(seam, .19f, new(.3f * side, 148.57f, -9.47f),
                    new(3.21f * side, 145.98f, -11.34f), new(8.44f * side, 142.05f, -12.15f));
            Strap(wool, 4.32f, .85f, Vector3.Back, new(8 * side, 148.37f, 0),
                new(17 * side, 145.9f, -.3f), new(21 * side, 144.08f, -.45f));
            Stud(buttons, new(9.9f * side, 148.2f, -.13f), .81f, Vector3.Up);
            if (british)
            {
                Pocket(side, 124.77f, 8.06f, -14.56f, 10.91f, 12.3f);
                Pocket(side, 88.71f, 9.84f, -13.8f, 13.02f, 16.07f);
            }
            else
                Strap(trim, 3.27f, 1.17f, Vector3.Right, new(17.7f * side, 94.7f, -9.7f),
                    new(13.45f * side, 106, -10.24f));
            if (!Fine)
                continue;
            Cord(coatEdge, .18f, new(side * w, hem + 1, 0), new(side * 20.8f, 97, 0),
                new(side * 17.25f, 110, 0));
        }
        if (Fine)
        {
            Loft(coatEdge, [new(hem + .5f, w + .13f, depth + .1f),
                new(hem + 1.01f, w + .1f, depth + .12f)], .85f, Drape, 48);
            Cord(seam, .22f, new(0, 98, 14.43f), new(0, 110, 12.3f),
                new(0, 132, 13.86f), new(0, 146, 8));
            if (!british)
            {
                var vent = new Dye("363631");
                Loft(vent, [new(hem + 1, 2.46f, .66f, 16.8f), new(60, 1.81f, .56f, 16.44f),
                    new(75, .94f, .49f, 15.54f), new(88, .2f, .37f, 14.93f)], sides: 8);
            }
        }
    }

    private void Pocket(int side, float bottom, float center, float z, float w, float h)
    {
        float x = center * side, top = bottom + h;
        Vector3 Fit(Vector3 v, float a)
        {
            v.Z += .39f * (v.X * side - center) + .015f * (v.Y - bottom) + .16f * Mathf.Cos(a * 3);
            return v;
        }
        Loft(wool, [new(bottom, w * .39f, .74f, z, x), new(bottom + 1.62f, w * .5f, 1.46f, z, x),
            new(top, w * .5f, 1.2f, z, x)], .29f, Fit, 12);
        Loft(trim, [new(top - 4.01f, w * .34f, 1.4f, z - .56f, x),
            new(top - 2.89f, w * .52f, 1.49f, z - .62f, x),
            new(top + .4f, w * .52f, 1.27f, z - .67f, x)], .29f, Fit, 12);
        Stud(buttons, new(x, top - 2.61f, z - 2.06f), .84f, Vector3.Forward);
    }

    private void Equipment(Kind type)
    {
        float height = british ? 115 : 111;
        float top = british ? 131 : 137;
        float half = british ? 12.27f : 15.18f;
        var pack = type == Kind.Flame ? new Dye("634838", Fabric.Hide) : Bag;
        if (type != Kind.Infantry)
            Loft(pack, [new(height, half - 2.48f, 3.32f, 17), new(height + 1.41f, half, 5.49f, 17.16f),
                new(top - 3, half, 5.36f, 17.48f), new(top, half - .5f, 4.27f, 17.31f),
                new(top + .37f, half - 1.7f, .01f, 17.01f)], .32f);
        if (type == Kind.Pioneer)
        {
            // A worn spade strapped diagonally across the pack, visible from the game camera.
            var oak = new Dye("a1784c", Fabric.Grain);
            var blade = new Dye("797d79", Fabric.Metal);
            Cord(oak, 1.53f, new(-14, 102, 25.2f), new(10, 136, 25.3f));
            Cord(oak, 1.29f, new(-14, 102, 25), new(-21, 100, 25), new(-14, 95, 25), new(-14, 102, 25));
            Sweep(blade, new Vector3(.8f, -.6f, 0), [
                new(new(6, 130, 25), 1.91f, 1.71f), new(new(9, 134, 25), 2.12f, 1.61f),
                new(new(10, 135, 25), 7.72f, 1.08f), new(new(17, 145, 25), 7.12f, .82f),
                new(new(20, 149, 25), 4.12f, .53f), new(new(21, 150, 25), .31f, .14f)], 12, .48f);
            Strap(web, 3.21f, 1, Vector3.Up, new(-8, 118, 23), new(-3, 118, 27.1f), new(4, 118, 23));
        }
        bool blanket = !british || type is Kind.Sniper or Kind.Infantry;
        if (blanket && type != Kind.Infantry)
        {
            var roll = type == Kind.Sniper ? new Dye("515844") : wool;
            Sweep(roll, Vector3.Up, [new(new(-17.5f, top + 5, 16), .07f, .07f),
                new(new(-17.2f, top + 5, 16), 5.1f, 5.32f), new(new(-14.6f, top + 5, 16), 5.53f, 5.6f),
                new(new(-9, top + 5, 16), 4.91f, 5.01f), new(new(0, top + 5, 16), 5.61f, 5.71f),
                new(new(9, top + 5, 16), 4.9f, 5.07f), new(new(15.7f, top + 5, 16), 5.51f, 5.6f),
                new(new(17.1f, top + 5, 16), 5.32f, 5.37f), new(new(17.43f, top + 5, 16), .04f, .04f)], Sides);
            if (Fine)
                foreach (int side in new[] { -1, 1 })
                {
                    var path = new Vector3[43];
                    for (int i = 0; i < path.Length; i++)
                    {
                        float a = i * .416f, r = .34f + i * .1102f;
                        path[i] = new(17.54f * side, top + 5 + r * Mathf.Sin(a), 16 + r * Mathf.Cos(a));
                    }
                    Cord(seam, .31f, path);
                }
        }
        Loft(Bag, [new(86, 2.43f, 6, 1.41f, -22.4f), new(88, 4.25f, 9.2f, 1.56f, -22.74f),
            new(99, 4.01f, 9.36f, 1.74f, -21.54f), new(104, 3.2f, 8.62f, 1.86f, -21.12f),
            new(104.37f, .15f, 7.18f, 2.1f, -21.1f)], .46f);
        if (Near)
        {
            if (type != Kind.Infantry)
                Loft(Bag, [new(top - 8.21f, half - 1.74f, .91f, 22.83f),
                    new(top - 6, half, .91f, 22.71f), new(top, half, 1.23f, 21.47f),
                    new(top + .42f, half - .43f, 3.32f, 19.24f)], .29f);
            Strap(web, 3.15f, .69f, Vector3.Back, new(-19.89f, 112, 6), new(-23.3f, 104.22f, 1),
                new(-26.11f, 99.46f, .62f), new(-26.98f, 91.14f, .44f));
            Stud(buttons, new(-27.01f, 93.88f, .44f), .72f, Vector3.Left);
            Strap(Bag, 16.34f, 1.31f, Vector3.Back, new(-21.22f, 104.75f, 2.07f),
                new(-24.77f, 103.22f, 2.04f), new(-25.68f, 97.31f, 1.91f));
        }
        foreach (int side in new[] { -1, 1 })
        {
            float x = side * 13.44f, width = british ? 4.73f : 3.18f;
            Strap(web, width, .86f, Vector3.Right,
                new(10.98f * side, 111.52f, -11.34f), new(12.05f * side, 120, -12.01f),
                new(x, 126.47f, british ? -14.89f : -11.69f),
                new(x, 135, british ? -14.9f : -12.84f), new(x, 142, -9.94f),
                new(x, 146.35f, -5.46f), new(x, 147.64f, -.42f), new(x, 145.8f, 5.55f),
                new(12.6f * side, 140.27f, 10.8f), new(7.98f * side, top, 14.12f));
            if (!Near)
                continue;
            Buckle(new(x, 129.62f, british ? -15.64f : -12.92f), width + .72f, 3.96f, buttons);
            Buckle(new(side * 11.75f, 118.07f, -12.31f), width + .6f, 2.83f, Edge);
            float backX = (british ? 6.46f : 9.09f) * side;
            Strap(web, british ? 2.52f : 2.95f, .86f, Vector3.Right,
                new(backX, height, 22.52f), new(backX, top - 7, 24.17f), new(backX, top, type == Kind.Infantry ? 24.19f : 23.03f),
                new(backX, top + .92f, 21.74f), new(backX, top + 1.1f, 17.3f));
            if (blanket)
            {
                var binding = new Vector3[17];
                for (int i = 0; i < binding.Length; i++)
                {
                    float angle = Tau * i / (binding.Length - 1);
                    binding[i] = new(backX, top + 5 + 5.36f * Mathf.Cos(angle), 16 + 5.54f * Mathf.Sin(angle));
                }
                Strap(web, 2.76f, .72f, Vector3.Right, binding);
                Buckle(new(backX, top + 5, 21.99f), 2.94f, 2.54f, Edge);
            }
            Buckle(new(backX, top - 8.8f, 24.63f), 3.34f, 3.58f, Edge);
            if (Fine)
            {
                for (int i = 0; i < 4; i++)
                    Stud(Edge, new(side * (9.1f - 1.64f * i), 112.55f, -12.19f - .28f * i), .24f, Vector3.Forward);
                Cord(Yarn, .14f, new(backX, height + 1, 23.22f), new(backX, top - 7.32f, 24.73f));
            }
        }
    }
}
