using Godot;

internal sealed partial class Models
{
    // Aircraft point along -Z. The origin lies on the propeller shaft.
    private void Biplane()
    {
        section = Group.Airframe;
        string linen = british ? "747044" : "c0b692";
        string shell = british ? "67623c" : "ad7647";
        string cowl = british ? "626a69" : "727d79";
        Surface(british ? Finish.BodyBlue : Finish.BodyGold);
        Profile(Vector3.Zero, Vector3.Back, shell,
            [new(-.49f,.096f,.095f), new(-.39f,.098f,.098f), new(-.335f,.112f,.119f),
             new(-.19f,.104f,.123f), new(-.087f,.099f,.119f), new(.053f,.093f,.111f),
             new(.15f,.085f,.099f), new(.38f,.06f,.072f), new(.57f,.033f,.048f),
             new(.724f,.012f,.026f), new(.74f,.002f)], british ? .58f : .89f);
        Surface(Finish.Paint);
        Profile(Vector3.Zero, Vector3.Back, cowl,
            [new(-.523f,.064f), new(-.524f,.092f), new(-.518f,.105f),
             new(-.498f,.116f), new(-.415f,.119f), new(-.382f,.121f)]);
        Surface(Finish.Iron);
        Rod(new(0,0,-.52f), new(0,0,-.495f), .086f, "282527", Segments);
        for (int i = 0; i < (detail ? 9 : 0); i++)
        {
            var axis = Vector3.Up.Rotated(Vector3.Back, Mathf.Tau * i / 9);
            Rod(new(0,0,-.518f), axis * .071f + new Vector3(0,0,-.518f), .012f, "585752");
            if (fine)
                for (int j = 0; j < 3; j++)
                    Rod(axis * (.047f + .009f * j) + Vector3.Forward * .519f,
                        axis * (.05f + .009f * j) + Vector3.Forward * .519f, .014f, "96958a");
        }
        if (detail)
        {
            Profile(Vector3.Zero, Vector3.Back, "908673",
                [new(-.407f,.122f), new(-.397f,.123f)]);
            for (int i = 0; i < 20; i++)
                Oval(.119f * Mathf.Cos(i * Mathf.Pi / 10), .119f * Mathf.Sin(i * Mathf.Pi / 10),
                    -.427f,.006f,.006f,.006f,"aaa58d");
        }
        // A padded oval coaming, seat, pilot in a leather cap, goggles and scarf.
        Surface(Finish.Cord);
        Oval(0,.113f,.021f,.164f,.027f,.193f,"4e3121");
        Oval(0,.121f,.021f,.145f,.017f,.179f,"211b16");
        Oval(0,.132f,.069f,.112f,.067f,.054f,"6d462e");
        Oval(0,.139f,.032f,.101f,.07f,.076f,"62442f");
        Oval(0,.18f,.024f,.068f,.083f,.073f,"42291e");
        if (detail)
        {
            Oval(0,.158f,.026f,.082f,.025f,.075f,"d2b88a");
            Oval(0,.177f,-.004f,.056f,.048f,.031f,"bd8158");
            Oval(0,.186f,-.017f,.068f,.018f,.011f,"422d21");
            Surface(Finish.Iron);
            foreach (int side in new[] { -1, 1 })
            {
                Oval(.014f*side,.186f,-.022f,.023f,.019f,.009f,"bda273");
                Oval(.014f*side,.186f,-.025f,.018f,.014f,.009f,"36494d");
                Rod(new(.031f*side,.13f,-.053f),new(.046f*side,.141f,.008f),.009f,"593c2a");
            }
        }
        foreach (bool upper in new[] { false, true })
        {
            Surface(british ? Finish.WingBlue : Finish.WingGold);
            float span = upper ? .916f : british ? .844f : .81f;
            float chord = upper ? .326f : .293f;
            float middle = upper ? -.198f : -.123f;
            int samples = fine ? 112 : detail ? 48 : 22;
            Loop(linen, samples + 1, fine ? 24 : detail ? 16 : 8, (row, angle) =>
            {
                float t = (row * 2f / samples - 1);
                float x = Mathf.Sin(t * Mathf.Pi / 2) * span;
                float u = Mathf.Abs(x);
                float cap = Mathf.Sqrt(Mathf.Max(.00001f, 1 - Mathf.Pow(u / span, british ? 15 : 9)));
                float depth = -Mathf.Cos(angle);
                float camber = (.012f + .018f * Mathf.Sin(angle) * (1 - .52f * depth)) * cap;
                float rib = fine ? .0014f * Mathf.Cos(x * Mathf.Tau / .058f) : 0;
                float y = (upper ? .227f : -.097f) + .038f * u + camber + rib;
                float recess = upper ? .058f * (1 - Mathf.SmoothStep(0,.155f,u)) * Mathf.Max(0,depth) : 0;
                return new(x,y,middle + .5f * chord * cap * depth + (british ? 0 : .029f) * u - recess);
            });
        }
        Surface(Finish.Canvas);
        Oval(0,.017f,.614f,british ? .603f : .54f,.03f,.25f,linen);
        Surface(british ? Finish.Rudder : Finish.BodyGold);
        Oval(0,.08f,.655f,.021f,.256f,british ? .196f : .232f,british ? "ede3c4" : "d2c8a9");
        foreach (int sign in new[] { -1, 1 })
        {
            Surface(Finish.Wood);
            foreach (float dz in new[] { -.104f, .101f })
            {
                Rod(new(.572f*sign,-.066f,-.111f+dz),new(.566f*sign,.263f,-.193f+dz),
                    detail ? .009f : .012f,"704326");
                Rod(new(.078f*sign,.045f,-.147f+dz),new(.149f*sign,.242f,-.201f+dz),.008f,"583922");
                if (!detail)
                    continue;
                Surface(Finish.Cord);
                Rod(new(.565f*sign,-.064f,-.106f+dz),new(.15f*sign,.24f,-.195f+dz),.0025f,"41403a",5);
                Rod(new(.096f*sign,-.078f,-.111f+dz),new(.562f*sign,.25f,-.194f+dz),.0024f,"52514c",5);
                Rod(new(.57f*sign,-.063f,-.106f+dz),new(.565f*sign,.25f,-.193f-dz),.002f,"504a40",5);
                Surface(Finish.Wood);
            }
            if (detail)
            {
                Surface(Finish.Iron);
                Rod(new(.025f*sign,.185f,.65f),new(.227f*sign,.022f,.625f),.0025f,"605f54");
                Rod(new(.017f*sign,-.028f,.612f),new(.222f*sign,.015f,.604f),.004f,cowl);
                Rod(new(.09f*sign,.029f,-.347f),new(.064f*sign,.034f,.34f),.003f,"836949");
                if (fine)
                    for (int i = 0; i < 6; i++)
                        Box(.113f*sign,-.011f,-.37f+i*.023f,.008f,.062f,.009f,"3a3832",.2f);
            }
            Undercarriage(sign, cowl);
        }
        Surface(Finish.Iron);
        Rod(new(-.196f,-.218f,-.229f),new(.196f,-.218f,-.229f),.011f,"463b30");
        Rod(new(0,-.024f,.586f),new(0,-.135f,.702f),.009f,"493522");
        Rod(new(0,-.135f,.702f),new(0,-.131f,.737f),.009f,"483326");
        section = Group.Propeller;
        Surface(Finish.Wood);
        foreach (int s in new[] { -1, 1 })
            Profile(new(0,0,-.553f),Vector3.Up*s,"88502a",
                [new(0,.021f,.016f),new(.087f,.018f,.011f),new(.159f,.026f,.009f),
                 new(.209f,.024f,.008f),new(.224f,.016f,.007f),new(.23f,.001f)], sides: detail ? 14 : 6);
        Surface(Finish.Iron);
        Profile(Vector3.Zero, Vector3.Back,"bc9456",
            [new(-.586f,.004f),new(-.578f,.021f),new(-.564f,.028f),new(-.526f,.028f),new(-.517f,.039f)]);
    }

    private void Undercarriage(int side, string tint)
    {
        var hub = new Vector3(side * .168f,-.218f,-.229f);
        var axle = Vector3.Right * side;
        Surface(Finish.Paint);
        Rod(new(.071f*side,-.043f,-.381f),hub-axle*.023f,.011f,tint);
        Rod(new(.079f*side,-.062f,.014f),hub-axle*.023f,.011f,tint);
        Surface(Finish.Cord);
        Profile(hub,axle,"34312e",[new(-.015f,.063f),new(-.015f,.072f),new(-.009f,.08f),
            new(.009f,.08f),new(.015f,.072f),new(.015f,.063f)]);
        Surface(Finish.Paint);
        Profile(hub,axle,tint,[new(-.014f,.002f),new(-.01f,.067f),new(.01f,.067f),new(.021f,.002f)]);
        if (!detail)
            return;
        Surface(Finish.Iron);
        Rod(hub,hub+axle*.028f,.012f,"bfa978");
        Profile(hub,axle,"a39a7f",[new(.011f,.057f),new(.011f,.062f)]);
    }
}
