using Godot;
using Redoubt;
using System.Collections.Generic;

internal sealed partial class Models
{
    private void Barrier(Kind kind, int links)
    {
        bool fence = kind == Kind.Wire;
        Vector3[] directions = [Vector3.Right,Vector3.Back,Vector3.Left,Vector3.Forward];
        var arms = new List<Vector3>(4);
        for (int i = 0; i < 4; i++)
            if ((links & (1 << i)) != 0)
                arms.Add(directions[i] * .5f);
        if (arms.Count < 2)
        {
            if (arms.Count == 0)
                arms.Add(Vector3.Back * .46f);
            arms.Add(-arms[0].Normalized() * .46f);
        }
        if (arms.Count == 2)
            Span(arms[0], arms[1], false);
        else
        {
            foreach (var arm in arms)
                Span(Vector3.Zero,arm,true);
            if (fence)
                Post(Vector3.Zero);
            else
                for (int row = 0; row < 4; row++)
                    Bag(Vector3.Zero,0,.224f,4,row);
        }

        void Span(Vector3 start, Vector3 end, bool branch)
        {
            // Quadratic elbows have the same tangent as the neighbouring straight.
            Vector3 At(float t) => branch ? end * t :
                start * ((1-t)*(1-t)) + end * (t*t);
            if (!fence)
            {
                Surface(Finish.Canvas);
                int count = branch ? 2 : start.Dot(end) < 0 ? 5 : 4;
                for (int row = 0; row < 4; row++)
                {
                    float shift = row%2==1 ? .5f : 0;
                    for (int n = 0; n < count + shift; n++)
                    {
                        float a = Mathf.Max(0,(n-shift)/count), b = Mathf.Min(1,(n+1-shift)/count);
                        var tangent = At(b) - At(a);
                        Bag(At((a+b)*.5f),Mathf.Atan2(-tangent.Z,tangent.X),
                            tangent.Length()+.042f,n,row);
                    }
                }
                return;
            }
            if (!branch)
                Post(At(.5f));
            // Each common edge owns exactly one post, on its positive half.
            void EndPost(Vector3 point)
            {
                if (point.X + point.Z > 0 || point.LengthSquared() < .24f)
                    Post(point);
            }
            if (!branch)
                EndPost(start);
            EndPost(end);
            Surface(Finish.Iron);
            int steps = (branch ? 1 : 2) * (fine ? 10 : detail ? 6 : 3);
            for (int row = 0; row < 3; row++)
            {
                Vector3 Cable(float t)
                {
                    float sag = Mathf.Sin(t * Mathf.Pi * (branch ? 1 : 2));
                    return At(t) + Vector3.Up*(.092f+.101f*row-.022f*sag*sag);
                }
                for (int i = 0; i < steps; i++)
                {
                    var a = Cable(i/(float)steps);
                    var b = Cable((i+1f)/steps);
                    Rod(a,b,detail ? .006f : .01f,"686357",5);
                    if (fine)
                    {
                        var cross = (b-a).Normalized().Cross(Vector3.Up)*.005f;
                        Rod(a+cross,b-cross,.0027f,"948979",4);
                    }
                    if (i%2 != 0)
                        continue;
                    var tip = (a+b)*.5f;
                    var axis = (b-a).Normalized();
                    var point = axis.Cross(Vector3.Up) * .014f + axis * .022f;
                    foreach (int side in new[] { -1,1 })
                    {
                        var slant = point + Vector3.Up*(side*.029f);
                        Rod(tip-slant,tip+slant,detail ? .0039f : .006f,"9a8974",4);
                    }
                }
            }
        }
    }

    private void Post(Vector3 at)
    {
        Surface(Finish.Wood);
        var tip = at + new Vector3(.009f,.346f,.005f);
        Board(at-Vector3.Up*.056f,tip,.037f,.041f,"69462b");
        if (detail)
        {
            Surface(Finish.Iron);
            for (int i = 0; i < 3; i++)
                Rod(at + new Vector3(.004f,.084f+.101f*i,0),at + new Vector3(.004f,.094f+.101f*i,0),.027f,"54483f");
        }
    }

    private void Bag(Vector3 at, float angle, float length, int n, int row)
    {
        Surface(Finish.Canvas);
        var jitter = new Vector3(.007f*Mathf.Sin(row*4+n),.029f+.077f*row,.013f*Mathf.Cos(row*5+n));
        Sack(at+jitter.Rotated(Vector3.Up,angle), angle+.048f*Mathf.Sin(3*row+n),
            length,1.1f,(n+row)%3==0?"a58c64":(n+row)%3==1?"907858":"b19873",n+row*7);
    }
}
