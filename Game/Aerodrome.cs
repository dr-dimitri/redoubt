using Godot;

internal sealed partial class Models
{
    // One playable tile. The grass apron faces the camera, with the shed behind it.
    private void Aerodrome(Redoubt.Condition damage)
    {
        Surface(Finish.Grass);
        Profile(new(0,.01f,0),Vector3.Up,"777042",
            [new(-.077f,.51f,.491f),new(.003f,.511f,.496f),new(.025f,.484f,.47f),
             new(.027f,.001f)],.13f,32);
        var fabric = british ? "ab9467" : "7d8171";
        Surface(Finish.Wood);
        Box(-.071f,.043f,-.265f,.68f,.024f,.448f,"61472b");
        if (detail)
            for (int i = 0; i < 13; i++)
                Box(-.379f+i*.051f,.059f,-.262f,.049f,.009f,.436f,i%2==0?"755336":"866542");
        Surface(Finish.Canvas);
        Box(-.071f,.175f,-.468f,.672f,.242f,.023f,"534c37");
        if (damage < Redoubt.Condition.Broken)
        {
            Box(-.071f,.32f,-.254f,.52f,.034f,.421f,"504636");
            Box(-.071f,.355f,-.254f,.22f,.024f,.408f,"635640");
        }
        const float peak = .414f;
        for (int side = -1; side <= 1; side += 2)
        {
            float x = -.071f + side*.322f;
            Surface(Finish.Canvas);
            Box(x,.176f,-.257f,.027f,.256f,.424f,fabric);
            float missing = side == 1 ? (int)damage * .136f : (int)damage * .048f;
            Box(-.071f+.174f*side,.354f,-.256f-missing/2,.377f,.026f,.474f-missing,
                fabric,roll:-side*.342f);
            if (side == 1 && damage >= Redoubt.Condition.Broken)
                Box(.172f,.159f,-.169f,.17f,.022f,.168f,"594d3d",roll:-1.17f);
            Box(x-side*.03f,.177f,-.046f,.078f,.25f,.022f,"8b805d");
            if (detail)
                for (int n = 0; n < 7; n++)
                    Oval(x-side*(.011f*n+.001f),.177f,-.034f,.018f,.263f,.02f,
                        n%2==0 ? fabric : "796948",roll:(n-2)*.012f);
            Surface(Finish.Wood);
            for (int j = 0; j < (detail ? 6 : 2); j++)
            {
                float z = -.47f + (detail ? .085f : .425f)*j;
                Board(new(x,.038f,z),new(x,.306f,z),.02f,.02f,"745132");
                Rod(new(-.071f,peak+.022f,z),new(x+side*.031f,.312f,z),.005f,"746347");
                if (detail)
                    Board(new(x,.185f,z),new(x-side*.12f,.292f,z),.012f,.011f,"6c492e");
            }
            if (detail)
            {
                Surface(Finish.Cord);
                foreach (float z in new[] { -.433f,-.243f,-.087f })
                {
                    Rod(new(x+side*.013f,.298f,z),new(x+side*.085f,.039f,z),.0025f,"493c26");
                    Rod(new(x+side*.087f,.022f,z),new(x+side*.087f,.074f,z),.006f,"443121");
                }
            }
        }
        Surface(Finish.Wood);
        Board(new(-.422f,.291f,-.032f),new(.279f,.291f,-.032f),.024f,.024f,"483526");
        Board(new(-.071f,.426f,-.491f),new(-.071f,.426f,-.021f),.016f,.016f,"6a583b");
        if (detail)
            for (int i = -4; i <= 4; i++)
            {
                var a = new Vector3(-.071f+i*.067f,.299f,-.028f);
                var b = new Vector3(-.071f+i*.067f,.408f-.023f*Mathf.Abs(i),-.028f);
                Board(a,b,.012f,.011f,"5c422c");
                if (i != 0)
                    Board(a,b-Vector3.Right*Mathf.Sign(i)*.067f,.008f,.009f,"614531");
            }
        Box(-.071f,.296f,-.017f,.16f,.043f,.009f,banner);
        if (detail)
        {
            Box(-.071f,.296f,-.011f,.151f,.009f,.006f,"e5d6b3");
            Crate(new(-.249f,.066f,-.339f),.09f);
            Crate(new(.069f,.066f,-.266f),-.17f);
            Surface(Finish.Iron);
            for (int i = 0; i < 2; i++)
            {
                float z = -.386f+.119f*i;
                Drum(.386f,.108f,z,.102f,.147f,.102f,i==0?"675037":"4e5551");
                foreach (float y in new[] {.055f,.16f,.182f})
                    Drum(.386f,y,z,.107f,.008f,.107f,"494036");
            }
        }
        Surface(Finish.Wood);
        Rod(new(.367f,.035f,-.105f),new(.367f,.528f,-.105f),.009f,"614429");
        for (int i = -1; i <= 1; i+=2)
            Rod(new(.367f,.488f,-.105f),new(.422f,.472f+.043f*i,-.105f),.003f,"564832");
        section = Group.Windsock;
        Surface(Finish.Canvas);
        for (int i = 0; i < 5; i++)
            Loop(i%2==0?"b44e33":"e5d8b8", 3, detail ? 16 : 8, (row,angle) =>
            {
                float t = (i + row*.5f)*.2f;
                float r = .044f-.026f*t;
                return new(.422f+.204f*t,.472f-.057f*t*t+r*Mathf.Cos(angle),-.105f+r*Mathf.Sin(angle));
            });
    }
}
