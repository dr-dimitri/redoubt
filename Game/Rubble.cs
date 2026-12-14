using Godot;
using Redoubt;
using System;

internal sealed partial class Models
{
    // Repeat the same sequence at every zoom. Keep the centre of a
    // walkable ruin low enough for kneeling troops to be seen.
    private void Scatter(int level, int style, bool timber)
    {
        var random = new Random(1916+style*137);
        float Next(float a, float b) => a+(b-a)*random.NextSingle();
        int count = level * (fine ? 58 : detail ? 29 : 9);
        for (int i = 0; i < count; i++)
        {
            float radius = Mathf.Sqrt(Next(0,1));
            float angle = Next(0,Mathf.Tau);
            float focus = .252f * (1 - level*.213f);
            float x = focus + radius * (.478f-focus) * Mathf.Cos(angle);
            float z = .097f + radius * .375f * Mathf.Sin(angle);
            float h = .028f + (1-radius) * level * .056f;
            float clear = Mathf.SmoothStep(.13f,.34f,Mathf.Abs(x)+.45f*Mathf.Abs(z));
            if (level == 4)
                h *= .15f + .85f*clear;
            float y = .031f + h * Next(.39f,1);
            float size = Next(.028f,.097f);
            float yaw = Next(0,Mathf.Tau);
            float tilt = Next(-.85f,.85f);
            Surface(Finish.Shard);
            if (i%5==1)
                Oval(x,y,z,size*1.35f,.036f,size,"6b5b4c",pitch:tilt,yaw:yaw);
            else
                Box(x,y,z,size,Next(.015f,.037f),Next(.027f,.067f),
                    (i%6) switch { 0=>"413832",1=>"754736",2=>"a38f76",3=>"655647",
                        _=>timber ? "6c4e38" : "9f563d" },pitch:tilt,yaw:yaw,roll:.61f*tilt);
        }
        Surface(Finish.Wood);
        for (int i = 0; i < level*(detail ? 5 : 2); i++)
        {
            float x = .12f+.17f*Mathf.Sin(7.5f*i+style);
            float z = .105f+.21f*Mathf.Sin(3.43f*i);
            float y = .075f+level*.019f+.019f*Mathf.Cos(i);
            if (level == 4)
            {
                x = (i%2 == 0 ? .236f : -.251f) + .069f*Mathf.Sin(i);
                y -= .036f;
            }
            Box(x,y,z,.206f+.139f*Mathf.Sin(i*2.7f)+.099f,
                .023f,i%2==0?.025f:.041f,i%2==0?"524034":"362d23",pitch:.27f,yaw:i*2.4f,roll:.28f*Mathf.Sin(i*4));
        }
    }

    private void Remains(Kind kind)
    {
        Surface(Finish.Earth);
        Oval(0,.01f,0,.878f,.105f,.736f,"4e4133");
        int severity = kind.Barrier() ? 0 : kind == Kind.Airfield ? 4 : 2;
        Scatter(severity,(int)kind,true);
        if (kind == Kind.Airfield)
        {
            Surface(Finish.Wood);
            for (int i = 0; i < 6; i++)
            {
                float z = -.458f+.082f*i;
                float y = .17f+.077f*Mathf.Cos(i*1.51f);
                Box(-.377f,y*.5f,z,.034f,y,.03f,"56402c",roll:.16f);
                Board(new(-.39f,y,z),new(.179f,.05f,z+.023f),.026f,.024f,"483523");
            }
            Surface(Finish.Canvas);
            Box(-.248f,.184f,-.339f,.295f,.028f,.234f,"726347",roll:-.216f);
            Surface(Finish.Iron);
            Drum(.38f,.067f,-.323f,.1f,.112f,.106f,"4e463b",pitch:.36f);
        }
        if (kind == Kind.Balloon || kind == Kind.Wire)
        {
            Surface(Finish.Wood);
            Box(-.18f,.081f,-.078f,.044f,.2f,.032f,"513723",roll:.38f);
            Surface(Finish.Iron);
            Rod(new(-.404f,.04f,-.25f),new(.125f,.097f,.282f),.007f,"554537");
            Rod(new(.333f,.052f,-.191f),new(-.13f,.069f,.243f),.006f,"705e41");
        }
        if (kind == Kind.Nest || kind == Kind.Sandbags || kind.Artillery())
        {
            Surface(Finish.Canvas);
            for (int i = -2; i <= 2; i++)
                Sack(new(i*.154f,.054f,-.21f+.113f*Mathf.Cos(i*2.1f)),
                    i*.44f,.212f,.824f,i%2==0?"85725b":"776147",i*3);
        }
    }
}
