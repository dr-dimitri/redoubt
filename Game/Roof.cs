using Godot;

internal sealed partial class Models
{
    private void Roof(bool hq, int style, int loss, float depth, float eaves, float slope)
    {
        float peak = eaves + depth * slope;
        float reach = depth + .051f;
        float angle = Mathf.Atan(slope);
        float hypotenuse = Mathf.Sqrt(1 + slope * slope);
        // Missing tiles expose successively shorter rafters. The break starts
        // over the near eave, and finally leaves just the rear-left wall.
        bool Retain(float x,float z,float margin)
        {
            float edge = x + z * .68f + .047f * Mathf.Cos(41*x+56*z+style);
            return loss switch
            {
                1 => new Vector2(x-.214f,z-.153f).Length() >
                    .114f-margin+.024f*Mathf.Cos(93*x-41*z),
                2 => edge < .125f+margin,
                3 => edge < -.432f+margin,
                _ => true
            };
        }

        for (int side = -1; side <= 1; side += 2)
        {
            Surface(Finish.Wood);
            int rafters = detail ? 10 : 5;
            for (int i = 0; i <= rafters; i++)
            {
                float x = .87f * (i/(float)rafters-.5f);
                float from = 0, to = reach;
                if (loss >= 2)
                {
                    if (side > 0)
                    {
                        if (!Retain(x,0,.117f))
                            continue;
                        while (to > 0 && !Retain(x,to,.105f))
                            to -= .031f;
                    }
                    else
                    {
                        if (!Retain(x,-reach,.102f))
                            continue;
                        while (from < reach && !Retain(x,-from,.102f))
                            from += .035f;
                    }
                }
                if (to-from < .019f)
                    continue;
                Board(new(x,peak-from*slope-.009f,side*from),new(x,peak-to*slope-.009f,side*to),
                    .024f,.025f,loss > 1 ? "543d2f" : "694830");
            }
            int rows = fine ? 10 : detail ? 6 : 3;
            int columns = hq ? (detail ? 8 : 5) : fine ? 16 : detail ? 10 : 5;
            float w = .924f / columns, step = reach / rows;
            for (int j = 0; j < rows; j++)
            {
                float along = (j+.5f)*step;
                float z = side*along;
                float y = peak - slope*along;
                if (detail && (loss != 0 || !hq))
                {
                    float end = loss == 3 ? -.303f-.65f*z : loss == 2 ? .18f-.68f*z : .449f;
                    if (end > -.428f)
                    {
                        Surface(Finish.Wood);
                        Board(new(-.449f,y+.005f,z),new(Mathf.Min(.449f,end),y+.005f,z),.015f,.014f,"856044");
                    }
                }
                Surface(hq ? Finish.Zinc : Finish.Slate);
                float shift = hq || j%2==0 ? 0 : .5f;
                for (int i = 0; i < columns+shift; i++)
                {
                    float left = Mathf.Max(0,i-shift)*w-.462f;
                    float right = Mathf.Min(columns,i+1-shift)*w-.462f;
                    float x = (left+right)*.5f;
                    if (!Retain(x,z,0))
                        continue;
                    int dye = (i*37+j*11+style)%5;
                    string color = hq ? british ? "827860" : "62716b" :
                        style == 0 || style == 3 ? dye < 2 ? "605f5d" : dye == 3 ? "56565a" : "595e62" :
                        dye < 2 ? "8a4834" : dye == 3 ? "99523a" : "814332";
                    float wobble = .0011f*Mathf.Cos(15*i+5*j);
                    Box(x,y+.021f+wobble,z,right-left-.0009f,.014f,step*hypotenuse+.008f,
                        color, pitch:side*(angle-(hq ? .03f : .114f)),roll:wobble*9);
                    if (hq && detail)
                        Box(right-.003f,y+.029f,z,.006f,.009f,step*hypotenuse+.003f,
                            "504737",pitch:side*angle);
                }
            }
        }
        Surface(Finish.Wood);
        float tip = loss == 3 ? -.335f : loss == 2 ? .205f : .457f;
        Board(new(-.458f,peak-.017f,0),new(tip,peak-.017f,0),.044f,.042f,"533f29");
        Surface(hq ? Finish.Zinc : Finish.Slate);
        for (int i = 0; i < 13; i++)
        {
            float x = -.426f + i*.071f;
            if (Retain(x,0,-.013f))
                Rod(new(x-.035f,peak+.017f,0),new(x+.035f,peak+.017f,0),.021f,
                    hq ? "514f41" : style == 1 || style == 2 ? "7b4636" : "514a41",8);
        }
    }

    private void CommandPost(float z, float eaves, int loss)
    {
        bool ruin = loss == 4;
        for (int s = -1; s <= 1; s += 2)
        {
            Surface(Finish.Wood);
            float h = ruin ? .095f : loss >= 2 && s == 1 ? .136f : eaves;
            foreach (float depth in new[] { -z, z })
                Box(.414f*s,h*.5f,depth,.041f,h,.077f,"513f30");
            Surface(Finish.Canvas);
            int rows = ruin ? 1 : loss >= 2 && s == 1 ? 2 : 3;
            for (int j = 0; j < rows; j++)
            {
                for (int i = 0; i < 2; i++)
                    Sack(new(s*(.19f+i*.192f+.016f*(j%2)),.039f+.065f*j,.409f-.021f*j),
                        .12f*s+.058f*j,.219f,.91f,(j+i)%2 == 0 ? "ab936a" : "927856",11*s+i+j*5);
                for (int i = 0; i < 3; i++)
                    Sack(new(s*(.471f-.009f*j),.035f+.066f*j,-.169f+i*.179f+.01f*j),
                        1.57f+.06f*i,.218f,.90f,j%2==0 ? "927a5e" : "a98c65",i+s*31+j*4);
            }
        }
        if (ruin)
        {
            Surface(Finish.Wood);
            Rod(new(-.427f,.079f,.34f),new(.35f,.131f,.238f),.013f,"4e3827");
            return;
        }
        if (detail && loss < 3)
        {
            // Framing and a recessed side light above the sandbags.
            for (int s = -1; s <= 1; s += 2)
            {
                if (loss >= 2 && s > 0)
                    continue;
                Surface(Finish.Wood);
                Box(s*.429f,.444f,0,.026f,.04f,.53f,"463729");
                for (int j = -1; j <= 1; j+=2)
                    Box(s*.438f,.327f,j*.114f,.021f,.209f,.024f,"483b2d");
                Surface(Finish.Window);
                Box(s*.431f,.338f,0,.014f,.125f,.212f,loss > 0 ? "2c2a22" : "425051");
                Surface(Finish.Wood);
                Box(s*.444f,.271f,0,.038f,.02f,.249f,"685439");
                Box(s*.443f,.34f,0,.018f,.14f,.011f,"8b7557");
                Box(s*.443f,.34f,0,.018f,.012f,.211f,"8b7557");
                if (!british || loss > 0)
                    Box(s*.454f,.352f,0,.017f,.039f,.274f,"594739",pitch:s*.285f);
            }
        }
        if (loss < 3)
        {
            Surface(Finish.Wood);
            for (int s = -1; s <= 1; s += 2)
            {
                Box(.112f*s,.211f,.423f,.021f,.411f,.024f,"61422d");
                Board(new(.113f*s,.302f,.422f),new(.113f*s,.421f,.294f),.017f,.018f,"674d35");
            }
            for (int i = -1; i <= 1; i++)
                Box(0,.045f,.401f+.051f*i,.192f,.052f,.05f,"84603c");
            Surface(Finish.Zinc);
            if (british)
                Box(0,.432f,.373f,.314f,.023f,.209f,"6e6857",pitch:.236f);
            else
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    Box(s*.079f,.46f,.373f,.175f,.022f,.205f,"596359",roll:-s*.434f);
                    Box(s*.079f,.448f,.472f,.176f,.026f,.018f,"584938",roll:-s*.434f);
                }
                Rod(new(0,.497f,.286f),new(0,.497f,.477f),.012f,"423d33");
            }
            Surface(Finish.Paint);
            Box(0,.396f,.439f,.27f,.046f,.024f,banner);
            Box(0,.396f,.453f,.226f,.009f,.006f,"ede2be");
            if (detail)
            {
                Surface(Finish.Iron);
                Box(-.104f,.339f,.441f,.04f,.068f,.034f,"403425");
                Surface(Finish.Lamp);
                Box(-.104f,.34f,.459f,.027f,.04f,.009f,"eabe6d");
            }
        }
        Surface(Finish.Iron);
        float chimney = loss < 2 ? .861f : .641f;
        float stoveX = british ? -.245f : .039f;
        // The stove and the bottom joint of the flue are visible once the roof opens.
        Drum(stoveX,.139f,-.103f,.15f,.188f,.15f,"433c32");
        if (detail)
        {
            Drum(stoveX,.231f,-.103f,.168f,.016f,.168f,"61554b");
            Drum(stoveX,.073f,-.103f,.16f,.028f,.16f,"34302b");
            Drum(stoveX,.247f,-.103f,.085f,.027f,.085f,"534434");
            Box(stoveX,.154f,-.03f,.094f,.086f,.021f,"25221f");
            Box(stoveX+.03f,.153f,-.015f,.034f,.009f,.019f,"85765b");
        }
        Rod(new(stoveX,.228f,-.103f),new(stoveX,chimney,-.103f),.031f,"49443a",Segments);
        Rod(new(stoveX,chimney-.021f,-.103f),new(stoveX,chimney,-.103f),.041f,"675e50",Segments);
        Rod(new(stoveX,chimney,-.103f),new(stoveX,chimney+.001f,-.103f),.024f,"1f1b18");
        Surface(Finish.Wood);
        Rod(new(-.4f,0,.31f),new(-.4f,1.08f,.31f),.012f,"61442d");
        Oval(-.4f,1.081f,.31f,.033f,.036f,.033f,"be995c");
        if (loss < 2)
        {
            Rod(new(.401f,.03f,-.31f),new(.401f,.91f,-.31f),.016f,"4e3527");
            Box(.401f,.858f,-.31f,.221f,.019f,.027f,"66442b");
            Box(-.149f,.45f,-.265f,.236f,.038f,.032f,"544129");
            for (int j = -1; j <= 1; j++)
            {
                Surface(Finish.Window);
                Drum(.401f+.089f*j,.884f,-.31f,.019f,.043f,.019f,"b8b59c");
                if (!detail)
                    continue;
                Surface(Finish.Cord);
                Vector3 Wire(float t) => new(.401f+.089f*j-.55f*t,
                    .905f-.459f*t-.082f*Mathf.Sin(t*Mathf.Pi),-.309f+.063f*t);
                for (int i = 0; i < 9; i++)
                    Rod(Wire(i/9f),Wire((i+1)/9f),.0019f,"443d38",4);
            }
        }
        section = Group.Pennant;
        Surface(Finish.Canvas);
        int folds = fine ? 18 : detail ? 10 : 5;
        for (int j = 0; j < folds; j++)
        {
            float t = (j+.5f)/folds;
            if (loss >= 2 && t > .77f)
                continue;
            float x = -.401f+.31f*t;
            float y = .951f-.039f*t*t;
            float depth = .31f+.019f*Mathf.Sin(t*7);
            float tilt = -.39f*Mathf.Cos(t*7);
            Box(x,y,depth,.321f/folds,.177f,.008f,banner,yaw:tilt);
            Box(x,y,depth,.322f/folds,.037f,.012f,"ede2b2",yaw:tilt);
        }
        section = Group.Ground;
    }
}
