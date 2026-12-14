using Godot;
using Redoubt;

internal sealed partial class Models
{
    // All variants have the same floor plan in every state. Roof, joists,
    // doors and exposed masonry are separate parts of the cached triangle mesh.
    private void Building(bool hq, int style, Condition condition, bool occupied = false)
    {
        int loss = (int)condition;
        float z = hq ? .245f : .308f;
        float eaves = hq ? .467f : style == 2 ? .486f : .552f;
        float slope = hq ? .56f : style == 1 ? .85f : .71f;
        var wall = hq ? Finish.Siding : style is 1 or 3 ? Finish.Plaster : Finish.Brick;
        string tint = hq ? british ? "896542" : "706957" :
            style switch { 0 => "a45b40", 1 => "c2ad8d", 2 => "925a46", _ => "ad9b7a" };
        string trim = hq ? british ? "514133" : "404c45" :
            style switch { 0 => "736947", 1 => "526961", 2 => "673f2b", _ => "596676" };

        Surface(Finish.Earth);
        Box(0,-.013f,0,.91f,.103f,z*2+.09f,"685647");
        Surface(Finish.Wood);
        Box(0,.039f,0,.82f,.02f,2*z,"483327");
        if (detail)
            for (int i = -7; i <= 7; i++)
                Box(i*.056f,.048f,0,.054f,.013f,2*z,
                    i%2 == 0 ? "6c4a31" : "735237");
        // A jagged break runs from the front right corner through the roof.
        float Limit(float x, float depth)
        {
            float n = Mathf.Sin(55*x + 19*depth + 3*style);
            float corner = x + .59f*depth + .034f*n;
            return loss switch
            {
                2 when corner > .292f => .207f + .076f*n + .29f*(.57f-corner),
                3 when corner > -.186f => .13f + .064f*n + .18f*(.59f-corner),
                4 => .09f + .042f*n + .208f*Mathf.SmoothStep(-.2f,.47f,-corner),
                _ => 1.25f
            };
        }
        void Panel(float x, float depth, float w, float d, float bottom, float top)
        {
            float cut = Mathf.Min(top, Limit(x,depth));
            if (cut < bottom + .009f)
                return;
            Surface(wall);
            if (hq && detail)
            {
                for (float y = bottom; y < cut-.004f; y += .043f)
                {
                    float h = Mathf.Min(cut-y,.042f);
                    Box(x,y+h/2,depth,w,h,d,y% .086f < .043f ? tint : british ? "926f4f" : "7e7562");
                }
            }
            else
                Box(x,(bottom+cut)*.5f,depth,w,cut-bottom,d,tint);
            if (cut < top && detail)
            {
                Surface(hq ? Finish.Wood : Finish.Shard);
                Box(x,cut+.007f,depth,w*.94f,.023f,d*.86f,hq ? "513f2a" : "874e39",
                    pitch: .07f,roll: .29f*Mathf.Sin(89*x+24*depth));
            }
        }

        // Occupied houses have open casements on all sides. Never put a
        // frame back on a wall that has already fallen away.
        float top = eaves-.084f;
        void WindowBay(float x, float depth, float w, float d, float height, float axis)
        {
            if (!occupied || Mathf.Abs(axis) > .09f)
                Panel(x,depth,w,d,.026f,height);
            else
            {
                Panel(x,depth,w,d,.026f,.191f);
                Panel(x,depth,w,d,top,height);
            }
        }
        // Rear wall, two gables and the three window/door bays.
        int slices = detail ? 14 : 8;
        for (int i = 0; i < slices; i++)
        {
            float t = (i+.5f)/slices*2-1;
            WindowBay(t*.418f,-z,.836f/slices+.0002f,.049f,eaves,t*.418f);
            float rise = slope*z*(1-Mathf.Abs(t));
            foreach (int side in new[] { -1, 1 })
                WindowBay(side*.402f,t*z,.046f,2*z/slices+.0002f,eaves+rise,t*z);
        }
        if (occupied && detail)
        {
            Surface(Finish.Wood);
            if (Limit(0,-z) > top)
            {
                Box(0,.185f,-z,.264f,.017f,.077f,trim);
                Box(0,top,-z,.264f,.019f,.062f,trim);
                for (int j = -1; j <= 1; j+=2)
                    Box(j*.119f,(.191f+top)/2,-z,.017f,top-.191f,.058f,trim);
            }
            for (int j = -1; j <= 1; j+=2)
            {
                if (Limit(j*.402f,0) < top)
                    continue;
                Box(j*.402f,.185f,0,.081f,.017f,.218f,trim);
                Box(j*.402f,top,0,.066f,.019f,.216f,trim);
                for (int k = -1; k <= 1; k+=2)
                    Box(j*.402f,(.191f+top)/2,k*.087f,.055f,top-.191f,.016f,trim);
            }
        }
        if (!hq && style == 2)
        {
            // A wide boarded double door distinguishes the small barns.
            float high = top+.035f;
            for (int s = -1; s <= 1; s+=2)
            {
                Panel(s*.33f,z,.18f,.057f,.025f,eaves);
                Panel(s*.12f,z,.24f,.057f,high,eaves);
                if (loss >= 3 || loss == 2 && s > 0)
                    continue;
                if (occupied)
                {
                    Surface(Finish.Siding);
                    Box(s*.12f,.117f,z,.226f,.148f,.032f,"704d35");
                    Surface(Finish.Wood);
                    Box(s*.12f,.184f,z+.011f,.24f,.024f,.046f,trim);
                    Box(s*.12f,high-.014f,z,.24f,.029f,.042f,trim);
                    Box(s*.023f,.29f,z,.034f,.244f,.042f,trim);
                    Box(s*.22f,.29f,z,.034f,.244f,.042f,trim);
                    continue;
                }
                Surface(Finish.Siding);
                int boards = detail ? 9 : 3;
                for (int n = 0; n < boards; n++)
                {
                    if (loss > 0 && s > 0 && n%3 == 0)
                        continue;
                    Box(s*(.012f+n*(.222f/boards)),.232f,z,.217f/boards,.396f,.031f,
                        n%2==0 ? "765031" : "876140");
                }
                Surface(Finish.Wood);
                Box(s*.241f,.23f,z+.023f,.029f,.407f,.043f,"513829");
                Box(s*.117f,.225f,z+.026f,.027f,.366f,.019f,"523c29",roll:s*.53f);
                for (int j = 0; j < 2; j++)
                    Box(s*.116f,.074f+j*.296f,z+.031f,.231f,.026f,.016f,"493528");
            }
        }
        else
        {
            foreach (int side in new[] { -1, 1 })
            {
                Panel(side*.365f,z,.114f,.057f,.025f,eaves);
                Panel(side*.133f,z,.095f,.057f,.025f,eaves);
                float x = side*.244f;
                Panel(x,z,.128f,.057f,.025f,.191f);
                Panel(x,z,.128f,.057f,top,eaves);
                if (Limit(x,z) > top)
                    Casement(x,z+.032f,top,trim,hq,loss,side,occupied);
            }
            Panel(0,z,.172f,.057f,top,eaves);
            if (Limit(0,z) > top)
                Doorway(z+.034f,top,trim,loss);
        }
        if (!hq && detail && loss < 3)
        {
            // Sills, brick string courses and the louvred opening in the gable.
            for (int side = -1; side <= 1; side+=2)
            {
                if (loss == 2 && side > 0)
                    continue;
                Surface(Finish.Shard);
                Box(side*.422f,eaves-.035f,0,.027f,.027f,z*2+.037f,"8f5239");
                Surface(Finish.Wood);
                Box(side*.429f,eaves+.063f,0,.014f,.106f,.103f,"2d241d");
                for (int j = 0; j < 4; j++)
                    Box(side*.441f,eaves+.028f+j*.023f,0,.019f,.012f,.106f,trim,roll:.32f*side);
            }
        }
        if (!hq && detail && loss < 3 && style != 2)
        {
            Surface(Finish.Iron);
            float eave = eaves-.051f*slope;
            float end = loss == 2 ? -.094f : loss == 1 ? .166f : .45f;
            Rod(new(-.445f,eave,z+.064f),new(end,eave,z+.064f),.012f,"716755");
            Rod(new(-.391f,.069f,z+.047f),new(-.391f,eave,z+.065f),.013f,"605947");
            for (int i = 0; i < 3; i++)
                Drum(-.391f,.082f+.162f*i,z+.047f+.006f*i,.033f,.017f,.033f,"403a30");
            for (float x = -.399f; x < end; x+=.198f)
                Box(x,eave-.006f,z+.044f,.013f,.017f,.051f,"554939");
        }
        if (hq)
            CommandPost(z,eaves,loss);
        else if (loss < 4 && style != 2)
            Chimney(style,loss,eaves,slope);
        if (loss < 4)
            Roof(hq,style,loss,z,eaves,slope);
        if (loss > 0)
            Scatter(loss,style,hq);
    }

    private void Casement(float x,float z,float top,string frame,bool hq,int loss,int side,bool open)
    {
        float height = top-.191f, middle = .191f+height*.5f;
        Surface(Finish.Window);
        if (!open && (loss == 0 || loss < 2 && side == -1))
            Box(x,middle,z-.021f,.132f,height,.009f,hq ? "48504b" : "374047");
        Surface(Finish.Wood);
        Box(x,.186f,z,.177f,.019f,.044f,"8f8067");
        Box(x,top+.008f,z,.171f,.023f,.033f,"674939");
        for (int s = -1; s <= 1; s += 2)
            Box(x+s*.067f,middle,z,.012f,height,.021f,frame);
        if (!detail)
            return;
        if (!open && loss < 2)
        {
            Box(x,middle,z-.005f,.008f,height,.011f,"b2a488");
            for (int j = 1; j <= 2; j++)
                Box(x,.191f+height*j/3,z-.004f,.132f,.006f,.009f,"a8997f");
        }
        if (hq)
        {
            for (int i = -1; i <= 1; i++)
                Box(x,middle+i*.048f,z+.011f,.169f,.019f,.016f,frame,pitch:-.42f);
        }
        else
            for (int s = -1; s <= 1; s += 2)
            {
                if (loss > 0 && side*s == 1)
                    continue;
                float shutter = x+.103f*s;
                for (int j = -1; j <= 1; j++)
                    Box(shutter+j*.019f,middle,z+.004f,.018f,height+.007f,.014f,frame);
                foreach (float y in new[] { .212f, top-.023f })
                    Box(shutter,y,z+.014f,.061f,.012f,.008f,"504535");
            }
        if (!open && (loss >= 1 && side == 1 || loss >= 2))
            Box(x,middle,z+.023f,.18f,.029f,.014f,"745136",roll:.27f*side);
    }

    private void Doorway(float z,float top,string trim,int loss)
    {
        Surface(Finish.Wood);
        float h = top-.049f;
        foreach (int s in new[] { -1, 1 })
            Box(.083f*s,.049f+h/2,z,.018f,h,.03f,"563d2c");
        Box(0,top+.009f,z,.208f,.029f,.045f,"60412a");
        Box(0,.035f,z+.024f,.207f,.048f,.104f,"77634e");
        if (loss >= 2)
            return;
        int n = detail ? 6 : 1;
        for (int i = 0; i < n; i++)
            Box(.146f*((i+.5f)/n-.5f),.049f+h*.5f,z-.013f,.143f/n,h,.018f,trim);
        if (!detail)
            return;
        for (int i = 0; i < 2; i++)
            Box(0,.092f+i*(h-.098f),z,.145f,.018f,.012f,"5c4532");
        Box(0,.04f+h*.5f,z,.019f,h*.81f,.013f,"684c32",roll:-.62f);
        Surface(Finish.Iron);
        Oval(.048f,.052f+h*.43f,z+.012f,.014f,.014f,.015f,"bea76f");
    }

    private void Chimney(int style,int loss,float eaves,float slope)
    {
        float x = -.312f;
        float top = eaves+.31f*slope+(loss > 1 ? .034f : .155f);
        Surface(Finish.Brick);
        Box(x,top/2,-.073f,.105f,top,.123f,"924e34");
        Box(x,top,-.073f,.124f,.034f,.141f,"794430");
        if (loss > 1)
            return;
        Surface(Finish.Shard);
        for (int i = 0; i < (style%2==0 ? 2 : 1); i++)
        {
            float z = -.051f-.05f*i;
            Drum(x,top+.049f,z,.043f,.078f,.043f,"ac6348");
            Drum(x,top+.086f,z,.054f,.014f,.054f,"824631");
            Drum(x,top+.094f,z,.032f,.004f,.032f,"251d18");
        }
    }
}
