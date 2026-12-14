using Godot;
using Redoubt;

internal sealed partial class Models
{
    // Prefabricated timber bays, each with its own floor, frame and roof.
    // The right end opens up progressively, exposing the rafters inside.
    private void Barracks(Condition state)
    {
        int loss = (int)state;
        int bays = loss switch { 4=>0, 3=>2, 2=>4, _=>5 };
        string wall = british ? "896542" : "696658";
        string roof = british ? "575952" : "454d51";
        Surface(Finish.Brick);
        Box(0,.01f,0,.92f,.082f,.61f,"726251");
        Surface(Finish.Wood);
        Box(0,.054f,0,.89f,.023f,.57f,"503b2b");
        for (int i=0; i<5; i++)
        {
            float x = (i-2)*.176f;
            float top = i<bays ? .371f : .092f+.056f*((i+loss)%3);
            foreach (int side in new[]{-1,1})
            {
                Surface(Finish.Siding);
                Box(x,(top+.05f)/2,side*.272f,.177f,top-.05f,.023f,wall);
                Surface(Finish.Wood);
                Box(x-.083f,(top+.05f)/2,side*.286f,.014f,top-.045f,.021f,"443629");
                if (i>=bays)
                    continue;
                bool door = side==1 && i==2;
                float z = side*.289f;
                Box(x,door?.19f:.232f,z,.13f,door?.274f:.152f,.017f,"422f24");
                Surface(door ? Finish.Wood : Finish.Window);
                Box(x,door?.187f:.232f,z+side*.01f,.111f,door?.245f:.118f,.013f,door ? "241e19" : "506068");
                if (detail)
                {
                    Surface(Finish.Wood);
                    Box(x,.232f,z+side*.02f,.123f,.009f,.009f,"b7a488");
                    Box(x,.232f,z+side*.02f,.008f,.134f,.008f,"af9e82");
                    Box(x,.153f,z+side*.02f,.141f,.012f,.04f,"64503b");
                    if (door)
                        Box(x+.05f,.186f,.35f,.109f,.244f,.014f,wall,yaw:1.16f);
                }
            }
            if (i>=bays)
                continue;
            foreach (int side in new[]{-1,1})
            {
                Surface(Finish.Wood);
                Box(x-.082f,.431f,side*.149f,.022f,.027f,.36f,"5c422c",pitch:side*.465f);
                if (loss>=1 && i==bays-1 && side==1)
                    continue;
                Surface(Finish.Zinc);
                Box(x,.451f,side*.161f,.178f,.022f,.367f,roof,pitch:side*.465f);
                int ribs = fine ? 10 : detail ? 3 : 1;
                for(int r=0; r<ribs; r++)
                    Box(x-.085f+.176f*r/ribs,.465f,side*.164f,.005f,.007f,.364f,"747771",pitch:side*.465f);
            }
            Surface(Finish.Iron);
            Box(x,.541f,0,.178f,.022f,.044f,"575953");
        }
        foreach (int end in new[]{-1,1})
        {
            if (loss>=2 && end==1 || loss==4)
                continue;
            Surface(Finish.Siding);
            Box(end*.435f,.211f,0,.021f,.319f,.54f,wall);
            for (int j=0;j<7;j++)
                Box(end*.435f,.379f+.021f*j,0,.02f,.023f,.544f-.074f*j,wall);
            Surface(Finish.Iron);
            Box(end*.449f,.401f,0,.014f,.049f,.104f,"302b21");
            if (detail)
                for(int i=-1;i<=1;i++)
                    Box(end*.46f,.4f+i*.014f,0,.022f,.005f,.11f,"776751");
        }
        if (loss<3)
        {
            Surface(Finish.Wood);
            Box(0,.052f,.369f,.204f,.063f,.15f,"695037");
            Box(0,.329f,.31f,.158f,.062f,.023f,banner);
            Surface(Finish.Paint);
            for (int i=-1;i<=1;i++)
            {
                Box(i*.04f-.008f,.329f,.325f,.023f,.009f,.007f,"f4e3ba",roll:.55f);
                Box(i*.04f+.008f,.329f,.325f,.023f,.009f,.007f,"f4e3ba",roll:-.55f);
            }
            Surface(Finish.Lamp);
            Box(-.087f,.292f,.316f,.021f,.035f,.023f,"ffcf78");
        }
        if (loss<4)
        {
            Surface(Finish.Iron);
            Drum(-.302f,.529f,-.128f,.047f,.286f,.047f,"342e2a");
            Drum(-.302f,.669f,-.128f,.062f,.021f,.062f,"27221f");
            Crate(new(-.304f,.033f,.368f),-.09f);
            if (fine)
                Crate(new(-.299f,.149f,.371f),.042f);
        }
        if (loss>0)
            Scatter(loss,7,true);
    }
}
