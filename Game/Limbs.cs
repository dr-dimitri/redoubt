using Godot;
using Redoubt;

internal sealed partial class FigureMesh
{
    // Wrinkles bunch towards the knees, elbows and cuffs rather than following
    // the whole limb at even intervals.
    private static Vector3 Crease(Vector3 p, float angle, float x, float z, float at, float width)
    {
        float t = (p.Y - at) / width;
        float crease = Mathf.Sin(15 * t + 2.74f * Mathf.Cos(angle + t) + .64f * Mathf.Sin(4 * angle));
        float pressure = G(t) * (.79f * crease + .39f * Mathf.Cos(7 * angle + 3 * t));
        p.X += (p.X - x) * .104f * pressure;
        p.Z += (p.Z - z) * .105f * pressure;
        p.Y += .71f * pressure;
        return p;
    }

    private void Trousers()
    {
        Loft(wool, [new(43.2f, 4.65f, 5.36f), new(44, 6.26f, 6.86f), new(45.75f, 7.24f, 7.43f),
            new(47.17f, 7.32f, 7.69f), new(48.5f, 6.82f, 7.51f), new(50, 7.29f, 8.53f),
            new(51.5f, 7.11f, 8.17f, -.75f), new(53, 7.71f, 8.33f, -.6f),
            new(54.65f, 7.86f, 8.74f, -.71f), new(56.1f, 7.14f, 8.17f, -.44f),
            new(58.1f, 7.65f, 8.82f), new(60.4f, 7.14f, 8.46f), new(62.52f, 7.36f, 8.7f),
            new(65, 7.82f, 9.02f), new(72, 8.75f, 10.02f, .84f), new(83, 9.54f, 11.74f, .83f),
            new(91, 9.77f, 11.57f, 1.16f), new(95.2f, 8.74f, 10.66f, 1.24f)],
            .94f, (p, a) => Crease(p, a, 0, 0, 52, 10));
    }

    private void Boots()
    {
        var wrap = british ? new Dye("6d553c") : Boot;
        Loft(wrap, [new(8.7f, 4.66f, 5.3f), new(11, 4.29f, 5.19f), new(13.71f, 4.6f, 5.76f),
            new(15.32f, 4.33f, 5.25f), new(16.85f, 4.63f, 5.51f), new(19, 4.42f, 5.15f),
            new(21.3f, 4.65f, 5.32f, .11f), new(27.5f, 5.13f, 6.11f, .7f),
            new(35.3f, 6.29f, 6.74f, 1.03f), new(41.8f, 6.57f, 7.11f, .36f),
            new(44.46f, 6.49f, 7.03f), new(45.52f, 6.14f, 6.6f), new(50, 5.69f, 6.54f)],
            .95f, (p, a) => Crease(p, a, 0, 0, 15, 5));
        Loft(Sole, [new(0, 5.12f, 13.42f, -6.31f), new(.54f, 5.56f, 13.87f, -6.33f),
            new(1.86f, 5.55f, 13.84f, -6.31f), new(2.2f, 5.31f, 13.52f, -6.1f)],
            .67f, (p, a) => p + Vector3.Up * (.97f * Smooth(16, 20, -p.Z)));
        Loft(Boot, [new(1.73f, 5.34f, 13.36f, -6.27f), new(3.43f, 5.28f, 13.18f, -6.15f),
            new(4.44f, 5.21f, 12.77f, -5.93f), new(5.5f, 5.04f, 11.85f, -5.19f),
            new(6.39f, 4.98f, 9.76f, -3.27f), new(8.62f, 4.85f, 7.63f, -1.32f),
            new(11.18f, 4.8f, 6.08f, -.36f), new(13.11f, 4.58f, 5.82f, -.26f)], .74f);
        if (!Near)
            return;
        if (british)
        {
            // Overlapping wraps with alternating ridges at the top and bottom.
            for (int i = 0; i < 9; i++)
            {
                float y = 14.54f + i * 3.55f;
                float r = 4.48f + 2.03f * Smooth(17, 40, y);
                float z = .98f * G((y - 34) / 7);
                Loft(i % 2 == 0 ? trim : wrap, [new(y, r + .12f, r + 1.2f, z),
                    new(y + .52f, r + .43f, r + 1.31f, z), new(y + 3.82f, r + .29f, r + 1.18f, z)],
                    1, (p, a) => p + Vector3.Up * (.66f * Mathf.Sin(a + y * .21f)), Fine ? 18 : 10);
            }
            if (Fine)
                for (int i = 0; i < 5; i++)
                {
                    float y = 6.98f + i * 1.15f, z = -11.94f + i * 1.31f;
                    Cord(seam, .22f, new(-2.61f, y, z + .37f), new(0, y + .33f, z - .63f),
                        new(2.6f, y + .67f, z + 1.05f));
                }
        }
        else
            Loft(Boot, [new(41.57f, 6.67f, 7.48f), new(42.01f, 6.83f, 7.74f),
                new(44.7f, 6.84f, 7.72f), new(45.23f, 6.16f, 6.84f)]);
        Cord(seam, .19f, new(-4.83f, 3.23f, -14), new(-3.76f, 5.18f, -13.91f),
            new(0, 6.59f, -13.68f), new(3.76f, 5.18f, -13.91f), new(4.83f, 3.23f, -14));
    }

    private static Vector3 Grip(int side) => side < 0 ? new(-16.5f, 97.31f, -20.31f) : new(16.7f, 88.4f, -25.6f);

    // UV2 holds continuous weights along the sleeve. The hand follows the rigid prop.
    private Vector3 shoulder, elbow, palm;
    private float ArmWeight(Vector3 p)
    {
        static float Along(Vector3 p, Vector3 start, Vector3 end) =>
            Mathf.Clamp((p - start).Dot(end - start) / (end - start).LengthSquared(), 0, 1);
        float upper = Along(p, shoulder, elbow);
        float lower = Along(p, elbow, palm);
        return Mathf.Lerp(upper, 1 + lower, Smooth(.72f, 1, upper));
    }

    private void Arms(bool medic)
    {
        foreach (int side in new[] { -1, 1 })
        {
            region = side < 0 ? Region.LeftArm : Region.RightArm;
            palm = Grip(side);
            elbow = new Vector3(24.67f * side, side < 0 ? 114.71f : 113.18f, side < 0 ? 1.61f : -4.01f);
            var wrist = palm.Lerp(elbow, .233f);
            shoulder = new Vector3(side * 19.52f, 138.53f, -.61f);
            if (medic && side<0)
                Garment("Armband");
            Vector3 Upper(float t) => shoulder.Lerp(elbow, t);
            Vector3 Lower(float t) => elbow.Lerp(wrist, t);
            Sweep(wool, Vector3.Right, [
                new(shoulder + Vector3.Up * 6.08f, .54f, .65f),
                new(shoulder + Vector3.Up * 4.62f, 4.27f, 5.2f),
                new(shoulder + Vector3.Up * 2.04f, 6.03f, 7.01f),
                new(shoulder, 6.58f, 7.44f), new(Upper(.24f), 6.88f, 7.27f),
                new(Upper(.5f), 6.37f, 6.95f), new(Upper(.65f), 6.28f, 6.54f),
                new(Upper(.74f), 6.57f, 7.02f), new(Upper(.84f), 6.07f, 6.29f),
                new(Upper(.91f), 6.63f, 6.84f), new(elbow, 6.82f, 7.12f),
                new(Lower(.11f), 6.16f, 6.69f), new(Lower(.19f), 6.35f, 6.93f),
                new(Lower(.32f), 6.22f, 6.56f), new(Lower(.48f), 5.92f, 6.02f),
                new(Lower(.69f), 5.18f, 5.26f), new(Lower(.83f), 4.87f, 5.01f),
                new(wrist, 4.64f, 4.91f), new(Lower(1.013f), 2.89f, 3.4f)], Fine ? 22 : Near ? 12 : 7);
            Sweep(wool, Vector3.Right, [new(Lower(.67f), 5.6f, 5.54f),
                new(Lower(.71f), 5.72f, 5.73f), new(Lower(.96f), 5.19f, 5.37f),
                new(wrist, 5.04f, 5.31f), new(Lower(1.02f), 3.02f, 3.46f)], Near ? 16 : 7);
            if (Near)
                Stud(buttons, Lower(.81f) + Vector3.Right * (side * 5.12f), .89f, Vector3.Right * side);
            Sweep(Skin, Vector3.Right, [new(Lower(.92f), 3.41f, 3.23f), new(Lower(1.12f), 3.47f, 3.12f),
                new(palm + new Vector3(0, .48f, 1.37f), 4.26f, 2.82f),
                new(palm + new Vector3(0, -2.31f, .76f), 3.83f, 2.39f),
                new(palm + new Vector3(0, -3.07f, -.37f), 3.67f, 1.71f)], Near ? 13 : 7);
            if (!Near)
                continue;
            for (int finger = 0; finger < 4; finger++)
            {
                float x = finger * 1.79f - 2.64f;
                var pad = palm + new Vector3(x, -.267f * x, -.162f * x);
                float r = .984f - .04f * finger;
                Sweep(Skin, Vector3.Right, [new(pad + new Vector3(0, -2.39f, .58f), r, r),
                    new(pad + new Vector3(0, -3.18f, -1.2f), r, r),
                    new(pad + new Vector3(0, -2.3f, -2.38f), r, r),
                    new(pad + new Vector3(0, -.81f, -2.61f), r * .88f, r * .87f),
                    new(pad + new Vector3(0, .23f - .26f * finger, -2.31f), .42f, .48f)], Fine ? 9 : 6);
            }
            Cord(Skin, 1.18f, palm + new Vector3(side * 2.34f, -1.24f, .83f),
                palm + new Vector3(side * 3.62f, 1.25f, .41f), palm + new Vector3(side * 2.97f, 2.67f, -1.37f),
                palm + new Vector3(side * .37f, 2.79f, -1.78f));
        }
    }

    // One static, non-functional game prop. The colours and silhouette stay readable
    // across LODs. Both hands and the curved sling follow the same local frame.
    private void CarriedProp(Kind type, bool bayonet)
    {
        var wood = new Dye("70412a", Fabric.Grain);
        var dark = new Dye("353838", Fabric.Metal);
        var patina = new Dye("656560", Fabric.Metal);
        var sling = new Dye("614532", Fabric.Hide);
        var origin = Grip(-1).Lerp(Grip(1), .5f);
        var axis = (Grip(1) - Grip(-1)).Normalized();
        var outwards = axis.Cross(Vector3.Up).Normalized();
        var up = outwards.Cross(axis);
        Vector3 At(float x, float y = 0, float z = 0) => origin + x * axis + y * up + z * outwards;
        float tip = type == Kind.Sniper ? 72 : 63;
        if (bayonet)
            Garment("Bayonet",new Transform3D(new Basis(axis,up,outwards),At(tip,1.62f)));
        int n = Fine ? 14 : Near ? 10 : 6;
        Sweep(wood, up, [new(At(-52, -4.68f), 5.66f, 1.73f), new(At(-50, -4.52f), 5.65f, 1.83f),
            new(At(-37, -2.93f), 5.03f, 1.85f), new(At(-32, -2.13f), 4.47f, 1.84f),
            new(At(-26, -.8f), 2.21f, 1.7f), new(At(-19, -.18f), 1.96f, 1.68f),
            new(At(-12, -.37f), 2.51f, 1.89f), new(At(1, -.51f), 2.23f, 1.82f),
            new(At(16, -.37f), 1.82f, 1.76f), new(At(39, .03f), 1.56f, 1.52f),
            new(At(50, .26f), 1.17f, 1.35f), new(At(50.4f, .26f), .02f, .03f)], n, .7f);
        Sweep(dark, up, [new(At(-15, 1.95f), 1.63f, 1.63f), new(At(-7, 1.98f), 1.73f, 1.65f),
            new(At(6, 1.93f), 1.38f, 1.3f), new(At(24, 1.78f), .98f, .97f),
            new(At(tip, 1.62f), .89f, .89f), new(At(tip + .08f, 1.62f), .01f, .01f)], n);
        if (!Near)
            return;
        Sweep(dark, up, [new(At(-53.11f, -4.18f), .04f, .02f), new(At(-52.84f, -4.31f), 5.88f, 1.93f),
            new(At(-51.68f, -4.52f), 5.93f, 1.99f)], n, .74f);
        Sweep(wood, up, [new(At(4, 1.66f), 1.34f, 1.43f), new(At(7, 1.71f), 1.69f, 1.63f),
            new(At(38, 1.54f), 1.31f, 1.4f), new(At(44, 1.44f), 1.14f, 1.36f)], n);
        Strap(sling, 2.38f, .53f, outwards, At(-39, -7.34f), At(-26, -11.68f),
            At(-12, -14.21f), At(2, -14.33f), At(17, -11.94f), At(32, -5.67f), At(39, -1.34f));
        foreach (float x in new[] { -12f, -3f, 4f, 31f, 44f, 49f })
        {
            float h = x < 6 ? 3.21f : 2.32f, w = x < 6 ? 2.07f : 1.7f;
            Sweep(dark, up, [new(At(x - .91f, .54f), h, w), new(At(x + .96f, .54f), h, w)], n, .72f);
            if (Fine)
                Stud(patina, At(x, .12f, -w), .44f, -outwards);
        }
        Strap(dark, 3.6f, 3.11f, outwards, At(-9, -3.22f), At(-2, -3.26f));
        Cord(patina, .52f, At(-14, 3.42f), At(-7, 3.57f), At(1, 3.39f));
        if (type == Kind.Sniper)
            Cord(dark, 1.47f, At(-13.2f, 5.17f), At(11.5f, 5.13f));
    }
}
