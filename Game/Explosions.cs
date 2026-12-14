using Godot;
using Redoubt;
using System;

internal sealed partial class Troops
{
    // All visible impacts share two GPU batches. Positions are sampled from
    // the simulation clock, including after a pause or a change of zoom.
    private readonly MultiMesh clods = new()
    {
        TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors=true,
        Mesh = new SphereMesh { RadialSegments=6, Rings=3, Height=1, Radius=.5f,
            Material=new StandardMaterial3D { VertexColorUseAsAlbedo=true, Roughness=.99f } },
        InstanceCount=1024, VisibleInstanceCount=0
    };
    private readonly MultiMesh plumes = new()
    {
        TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData=true,
        InstanceCount=1024, VisibleInstanceCount=0
    };
    private readonly OmniLight3D burstLight = new() {
        LightColor = new("ffb363"), ShadowEnabled = false, Visible = false
    };
    private float betweenTicks;

    private void PrepareBlasts()
    {
        plumes.Mesh = new QuadMesh { Size=Vector2.One, Material=landscape.GrainMaterial("res://Blast.gdshader") };
        holder.AddChild(new MultiMeshInstance3D { Multimesh=clods });
        holder.AddChild(new MultiMeshInstance3D { Multimesh=plumes, ExtraCullMargin=4,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off });
        holder.AddChild(burstLight);
    }

    private void UpdateBlasts(BattleView view, bool running, bool changed, float delta, float zoom)
    {
        if (changed)
            betweenTicks=0;
        else if (running)
            betweenTicks=Math.Min(.25f,betweenTicks+delta);
        int clouds=0, stones=0;
        float brightness=0;
        foreach (var toss in view.Throws)
        {
            if (stones>=clods.InstanceCount)
                break;
            float u = Mathf.Clamp(1+(view.Tick-toss.Impact.Born+betweenTicks*Battle.TicksPerSecond)/Toss.FlightTicks,0,1);
            var position = Point(view,toss.From).Lerp(Point(view,toss.Impact.At),u)
                + Vector3.Up*((1-u)*.39f + 3.2f*u*(1-u));
            var spin = Basis.FromEuler(new Vector3(0,4*u,9*u)).ScaledLocal(new Vector3(.10f,.15f,.10f));
            clods.SetInstanceTransform(stones,new Transform3D(spin,position));
            clods.SetInstanceColor(stones++,new Color("63593b"));
        }
        for (int n=view.Explosions.Count-1;n>=0;n--)
        {
            var blast = view.Explosions[n];
            float t=blast.Age(view.Tick)+betweenTicks;
            float size=blast.Kind==Kind.Infantry ? .60f : .57f+.19f*blast.Width;
            var at=Point(view,blast.At);
            float strength=blast.Opacity(t);
            float radius=blast.Radius(t);
            var drift=new Vector3(blast.X(t)-blast.At.X,0,blast.Y(t)-blast.At.Y);
            float phase=blast.Id*1.728f;

            // Ground surge, turbulent column and a short-lived luminous core.
            if (t<1.6f)
            {
                float flash = Math.Max(0,1-t/.29f);
                if (flash>brightness)
                {
                    brightness=flash;
                    burstLight.Position=at+Vector3.Up*.48f;
                    burstLight.OmniRange=3.4f*size;
                }
                for(int i=0;i<9;i++)
                {
                    var dir=Vector3.Right.Rotated(Vector3.Up,phase+i*2.4f);
                    float v=.56f+.43f*MathF.Sin(i*97.74f+phase);
                    float surge=1-MathF.Exp(-5*t);
                    var p=at+dir*size*surge*(.22f+v*.49f);
                    p.Y+=size*(.15f+surge*(.25f+v*.87f)+t*.19f);
                    float w=size*(.32f+surge*(.51f+v*.22f)+t*.28f);
                    Puff(p,w,w*(1.16f+.53f*v),.96f*(1-t/1.6f),flash*(1.28f-v*.5f),i);
                    Puff(at+dir*size*surge*.81f+Vector3.Up*.12f,w*1.48f,w*.54f,
                        .55f*(1-t/1.6f),.27f*flash,i+31);
                }
                if (flash>0)
                    Puff(at+Vector3.Up*.31f,size*1.74f,size*1.42f,flash,1,77);

                // Ballistic paths share a launch point. The floor is sampled
                // at the landing cell, so fragments can fall into trenches.
                float small = 1-Mathf.SmoothStep(14,22,zoom);
                int count=t<.035f ? 0 : small==0 ? 18 : (int)(48*size);
                for (int i=0;i<count && stones<1024;i++)
                {
                    float seed=phase+31.115f*i;
                    float lift=2.2f+1.6f*(1+MathF.Sin(seed));
                    float speed=.92f+.81f*MathF.Cos(seed*2.42f);
                    var dir=Vector3.Right.Rotated(Vector3.Up,phase+i*2.4f+.32f*MathF.Cos(seed));
                    var p=at+dir*(t*speed*size);
                    p.Y+=.084f+t*(lift-4.18f*t);
                    var cell=new Cell(Mathf.RoundToInt(p.X),Mathf.RoundToInt(p.Z));
                    if (!view.Board.Contains(cell) || p.Y<view.Ground(cell))
                        continue;
                    float s=(.052f+.028f*MathF.Sin(seed*1.7f))*size;
                    if (i>=18) s*=small;
                    var basis=Basis.FromEuler(new Vector3(t*7,seed,t*11)).ScaledLocal(new Vector3(s,s*1.64f,s*.78f));
                    clods.SetInstanceTransform(stones,new Transform3D(basis,p));
                    clods.SetInstanceColor(stones++,i%3==0 ? new Color("5b402a") : new Color("33261d"));
                }
            }

            // The broadening low cloud follows the same drift, footprint
            // and lifetime that the visibility rule samples in Core.
            float rise=1-MathF.Exp(-3.1f*t);
            // Thin the overlapping layers smoothly. The six persistent
            // layers keep the same drift, lifetime and visible footprint.
            float medium = Mathf.SmoothStep(6,10,zoom);
            float far = Mathf.SmoothStep(14,20,zoom);
            for (int i=0;i<11;i++)
            {
                float detail = i<6 ? 1 : i<8 ? 1-far : 1-medium;
                if (detail==0) break;
                float a=phase+i*2.4f+.058f*t;
                float scale=.66f+.18f*MathF.Sin(i+phase);
                var p=at+drift+new Vector3(MathF.Cos(a),0,MathF.Sin(a))*(radius*rise*scale*.86f);
                p.Y+=.12f+rise*(.21f+.22f*MathF.Cos(a*.87f))+.016f*t;
                float w=radius*(.37f+1.31f*rise);
                Puff(p,w,w*.81f,rise*strength*detail*(.34f+.10f*medium+.08f*far),0,i+61);
            }

            void Puff(Vector3 center,float w,float h,float opacity,float heat,int salt)
            {
                if (clouds>=1024 || opacity<.012f)
                    return;
                plumes.SetInstanceTransform(clouds,new Transform3D(Basis.FromScale(new Vector3(w,h,1)),center));
                float seed=Mathf.PosMod(phase+.1487f*salt,1);
                plumes.SetInstanceCustomData(clouds++,new Color(seed,opacity,heat,t));
            }
        }
        burstLight.Visible=brightness>0;
        burstLight.LightEnergy=brightness*5;
        plumes.VisibleInstanceCount=clouds;
        clods.VisibleInstanceCount=stones;
    }
}
