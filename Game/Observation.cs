using Godot;

internal sealed partial class Models
{
    internal const float Altitude = 2.37f;
    private const float BasketBottom = 1.42f;

    private void Balloon()
    {
        Surface(Finish.Wood);
        for (int i = -2; i <= 2; i++)
            Board(new(i * .096f, .039f, -.21f), new(i * .096f, .039f, .21f), .091f, .049f, "805f41");
        Surface(Finish.Iron);
        for (int s = -1; s <= 1; s += 2)
        {
            Board(new(.13f * s, .067f, -.13f), new(.13f * s, .159f, 0), .033f, .033f, steel);
            Board(new(.13f * s, .067f, .13f), new(.13f * s, .159f, 0), .033f, .033f, steel);
            Rod(new(.081f * s, .151f, 0), new(.102f * s, .151f, 0), .083f, steel, Segments);
        }
        Rod(new(-.14f, .15f, 0), new(.14f, .15f, 0), .056f, "483d34", Segments);
        Crate(new(.306f, .018f, .134f), .2f);
        section = Group.Cable;
        Surface(Finish.Cord);
        Rod(new(0, .15f, 0), new(0, BasketBottom, -.105f), detail ? .0048f : .011f, "443b2d");

        section = Group.Aloft;
        var center = Vector3.Up * Altitude;
        Vector3 Hull(float t, float a, float trim = 0)
        {
            float z = .98f * Mathf.Sin(t);
            float panels = Mathf.Pow(Mathf.Abs(Mathf.Cos(10 * a)), 9);
            float r = .364f * Mathf.Pow(Mathf.Max(.000001f, Mathf.Cos(t)), .67f)
                * (1 - .092f * z) * (1 - .012f * panels) + trim;
            return center + new Vector3(r * Mathf.Cos(a), .973f * r * Mathf.Sin(a) - .161f * z, z);
        }
        Surface(british ? Finish.Roundel : Finish.Cross);
        int rings = fine ? 64 : detail ? 38 : 20;
        Loop(british ? "c4a372" : "a29e82", rings + 1, fine ? 120 : detail ? 60 : 28,
            (i, a) => Hull((i / (float)rings - .5f) * Mathf.Pi, a));

        // The soft stabiliser follows the downturned tail of the envelope.
        Surface(Finish.Canvas);
        var fabric = british ? "ae8c5c" : "87856e";
        Vector3 Tail(float t, float a, float trim = 0)
        {
            float angle = t * 2.47f;
            float r = .127f * (1 - .51f * t) * (1 + .031f * Mathf.Sin(t * 43)) + trim;
            float along = .34f + r * Mathf.Sin(a);
            return center + new Vector3(r * Mathf.Cos(a),
                -.435f + along * Mathf.Cos(angle), .704f + along * Mathf.Sin(angle) - .286f * t);
        }
        Loop(fabric, 33, Segments, (i, a) => Tail(i / 32f, a));
        if (detail)
            for (int i = 1; i < 7; i++)
                Loop("776547", 2, Segments, (row, a) => Tail(i / 6f - row * .012f, a, .002f));
        Basket();
        Surface(Finish.Cord);
        string rope = "594631";
        int hoops = fine ? 11 : detail ? 7 : 4;
        for (int i = 0; i < hoops; i++)
        {
            float t = Mathf.Lerp(-1.16f, 1.17f, i / (hoops - 1f));
            Loop(i % 3 == 0 ? "7b6349" : "97805d", 2, fine ? 60 : detail ? 32 : 16,
                (row, a) => Hull(t + (row - .5f) * .012f, a, .004f));
        }
        for (int s = -1; s <= 1; s += 2)
        {
            var knot = new Vector3(.105f * s, 1.777f, -.106f);
            for (int i = -2; i <= 2; i++)
            {
                var tie = Hull(i * .392f - .093f, s == 1 ? -.56f : Mathf.Pi + .56f);
                Rod(tie, knot, detail ? .0033f : .0065f, rope, 5);
                if (detail)
                    Oval(tie.X, tie.Y, tie.Z, .027f, .037f, .026f, "674c32");
            }
            for (int j = -1; j <= 1; j += 2)
                Rod(knot, new(.094f * s, 1.542f, -.105f + j * .103f), .004f, rope, 5);
            Rod(knot, Tail(1, s == 1 ? 0 : Mathf.Pi), .0038f, rope, 5);
            if (!fine)
                continue;
            for (int i = -6; i < 6; i++)
            {
                float a = s == 1 ? -.515f : Mathf.Pi + .515f;
                Rod(Hull(i * .19f, a, .004f), Hull((i + 1) * .19f, a, .004f), .0042f, "806846", 5);
            }
        }
    }

    private void Basket()
    {
        var foot = new Vector3(0, BasketBottom, -.105f);
        Surface(Finish.Wicker);
        Profile(foot, Vector3.Up, "8c5a36", [new(0, .0001f), new(0, .08f, .096f),
            new(.017f, .084f, .095f), new(.138f, .098f, .111f), new(.138f, .087f, .10f),
            new(.018f, .071f, .081f), new(.018f, .0001f)], .52f);
        Profile(foot, Vector3.Up, "5e4230", [new(.13f, .096f, .11f), new(.135f, .105f, .119f),
            new(.149f, .104f, .118f), new(.15f, .087f, .10f), new(.132f, .085f, .099f)], .52f);
        if (!detail)
            return;
        for (int i = 0; i < 12; i++)
        {
            float a = (i + .5f) * Mathf.Tau / 12;
            var edge = new Vector3(.099f * Flat(Mathf.Cos(a), .52f), 0, -.111f * Flat(Mathf.Sin(a), .52f));
            Rod(foot + edge * .84f, foot + edge + Vector3.Up * .146f, .0042f, "61452f", 6);
        }
        // A bundled-up silhouette just above the rim provides a sense of scale.
        Surface(Finish.Canvas);
        Oval(.006f, BasketBottom + .111f, -.132f, .103f, .175f, .076f, cloth);
        for (int s = -1; s <= 1; s += 2)
        {
            Rod(foot + new Vector3(.041f * s, .174f, -.028f),
                foot + new Vector3(.066f * s, .157f, -.098f), .017f, cloth);
            Rod(foot + new Vector3(.066f * s, .157f, -.098f),
                foot + new Vector3(.047f * s, .162f, -.122f), .012f, "835338");
        }
        Oval(.006f, BasketBottom + .208f, -.139f, .054f, .071f, .059f, "a47656");
        Surface(Finish.Paint);
        Oval(.006f, BasketBottom + .235f, -.135f, .068f, .047f, .075f, steel);
        Oval(.006f, BasketBottom + .226f, -.136f, british ? .094f : .077f, .009f, .093f, steel);
    }
}
