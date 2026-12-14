using Godot;

internal sealed partial class FigureMesh
{
    private static readonly Dye Skin = new("bc876b", Fabric.Skin);
    private static readonly Dye Hair = new("3a2a21", Fabric.Hair);
    private static readonly Dye Edge = new("55493b", Fabric.Metal);

    private void Head()
    {
        Loft(Skin, [new(145, 6, 6, -.2f), new(151, 5.7f, 5.7f, -1), new(157, 5.1f, 6, -2),
            new(161, 6, 7, -2.5f)]);
        // The chin, jaw, cheekbones, temples and brow are part of one surface.
        // Each portrait has the same eye line at Y=165 and chin at Y=154.
        Loft(Skin, [
            new(153.65f, .9f, 1.2f, -9.2f), new(154, 2.45f, 2.7f, -8.7f),
            new(154.7f, 3.8f, 4.7f, -7.3f), new(155.6f, 4.96f, 6.4f, -5.8f),
            new(156.7f, 5.92f, 7.1f, -4.7f), new(157.8f, 6.36f, 7.9f, -4.2f),
            new(158.45f, 6.48f, 8.44f, -3.68f), new(159.25f, 6.56f, 8.71f, -3.32f),
            new(160.25f, 6.65f, 9.02f, -2.75f), new(160.75f, 6.79f, 9.14f, -2.58f),
            new(161.45f, 6.96f, 9.2f, -2.56f), new(162.6f, 7.18f, 9.22f, -2.5f),
            new(163.6f, 7.38f, 9.17f, -2.51f), new(164.8f, 7.47f, 9.14f, -2.44f),
            new(165.7f, 7.48f, 9.28f, -2.49f), new(166.4f, 7.41f, 9.6f, -2.47f),
            new(167.5f, 7.47f, 9.66f, -2.39f), new(170, 7.74f, 9.27f, -2.12f),
            new(173, 7.4f, 8.45f, -2), new(175, 5.8f, 6.75f, -1.7f), new(177, .3f, .4f, -1.6f)
        ], .88f, SculptFace, Fine ? 64 : Near ? 24 : 10, true);

        Loft(Hair, [new(156.9f, 6.05f, 6.75f, -.3f), new(159.1f, 7.02f, 7.67f, -.52f),
            new(163.5f, 7.86f, 8.71f, -1.2f), new(169, 8.14f, 9.47f, -1.65f),
            new(173, 7.15f, 8.4f, -2)], 1, (p, a) =>
            {
                p.Y += (1 - Smooth(157, 173, p.Y)) * 14 * Smooth(-.43f, .53f, Mathf.Cos(a));
                return p;
            });
        if (Near)
        {
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * 7.26f;
                Loft(Skin, [new(159.65f, .4f, .54f, -1.65f, x),
                    new(160.5f, .93f, 1.26f, -1.6f, x), new(163.5f, 1.23f, 1.76f, -1.3f, x),
                    new(165.3f, .81f, 1.34f, -.91f, x), new(165.56f, .31f, .42f, -.86f, x)], sides: 10);
                if (Fine)
                    Cord(new("895342", Fabric.Skin), .31f, new(side * 8.04f, 161, -1.5f),
                        new(side * 8.56f, 163, -1.7f), new(side * 8.32f, 164.5f, -1.2f));
                if (british)
                    Strap(new("493629", Fabric.Hide), 1.23f, .41f, Vector3.Back,
                        new(side * 8.57f, 168.5f, -5.4f), new(side * 7.3f, 163.4f, -4.25f),
                        new(side * 6.6f, 159.8f, -5.57f), new(side * 4.93f, 155.7f, -8.44f),
                        new(side * 2.8f, 153.7f, -9.32f), new(0, 153.48f, -9.34f));
            }
        }
        Helmet();
    }

    private static Vector3 SculptFace(Vector3 p, float angle)
    {
        float x = Mathf.Abs(p.X), y = p.Y;
        float bridge = G(x / .98f) * (1.84f * G((y - 162.8f) / 2.7f) + 1.96f * G((y - 161.3f) / .86f));
        float nostril = 1.2f * G((x - 1.07f) / .69f) * G((y - 161) / .62f);
        float orbit = .84f * G((x - 3.13f) / 1.83f) * G((y - 165) / 1.1f);
        float cheek = .62f * G((x - 4.06f) / 1.75f) * G((y - 163.1f) / 1.36f);
        float lips = .4f * G(x / 2.16f) * G((y - 158.3f) / .53f);
        p.Z -= Smooth(.05f, .55f, Mathf.Cos(angle)) * (bridge + nostril + cheek + lips - orbit);
        return p;
    }

    private void Helmet()
    {
        int n = Fine ? 52 : Near ? 24 : 12;
        var paint = new Dye(british ? "655c45" : "4c504d", Fabric.Enamel);
        if (british)
        {
            Loft(paint, [new(166.2f, 8.6f, 10.74f, -2), new(165.3f, 12.35f, 13.42f, -2),
                new(164.68f, 15.55f, 16.7f, -2), new(165.14f, 15.73f, 16.89f, -2),
                new(166.55f, 11.46f, 12.76f, -2), new(167.08f, 10.31f, 11.46f, -2),
                new(169.78f, 9.86f, 11.18f, -2), new(172.92f, 8.95f, 10.19f, -2),
                new(175.57f, 7.15f, 8.22f, -2), new(177.22f, 5.33f, 6.24f, -2),
                new(178.26f, 3.05f, 3.64f, -2), new(178.68f, .015f, .015f, -2)], 1, Brim, n);
            if (Near)
            {
                Loft(Edge, [new(164.68f, 15.61f, 16.79f, -2), new(164.84f, 15.86f, 17.02f, -2),
                    new(165.22f, 15.78f, 16.91f, -2)], 1, Brim, n);
                Stud(Edge, new(0, 178.6f, -2), .68f, Vector3.Up);
            }
        }
        else
        {
            Loft(paint, [new(159.04f, 9.1f, 11.53f, -2), new(157.66f, 11.61f, 13.64f, -2),
                new(158.2f, 11.94f, 13.9f, -2), new(160.68f, 11.02f, 13.26f, -2),
                new(164.32f, 10.35f, 12.49f, -2), new(168.53f, 10.09f, 12.04f, -2),
                new(172, 9.52f, 11.52f, -2), new(174.86f, 8.35f, 10.22f, -2),
                new(177.37f, 6.17f, 7.41f, -2), new(178.94f, 3.41f, 4.35f, -2),
                new(179.4f, .015f, .015f, -2)], .96f, Skirt, n);
            if (!Near)
                return;
            Loft(Edge, [new(157.67f, 11.68f, 13.7f, -2), new(157.93f, 12.04f, 13.95f, -2),
                new(158.31f, 11.98f, 13.95f, -2)], .96f, Skirt, n);
            foreach (int side in new[] { -1, 1 })
            {
                var outwards = new Vector3(side, 0, -.2f).Normalized();
                var at = new Vector3(side * 9.19f, 170.36f, -5.59f);
                Stud(Edge, at, 1.14f, outwards);
                Stud(paint, at + outwards * .55f, .8f, outwards);
                Stud(new("292827", Fabric.Metal), at + outwards * 1.02f, .47f, outwards);
                Stud(Edge, new(side * 8.55f, 168.93f, -8.56f), .59f, outwards);
            }
        }

        static Vector3 Brim(Vector3 p, float angle)
        {
            p.Y += 2.72f * Mathf.Cos(angle) * (1 - Smooth(165, 176, p.Y));
            return p;
        }

        static Vector3 Skirt(Vector3 p, float angle)
        {
            float lift = Smooth(.08f, .79f, Mathf.Cos(angle));
            p.Y += (1.2f + 8.32f * lift) * (1 - Smooth(157.5f, 173, p.Y));
            return p;
        }
    }
}
