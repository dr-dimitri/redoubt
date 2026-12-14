using Godot;
using Redoubt;
using System;
using System.Collections.Generic;

internal sealed partial class Troops
{
    // Only the first moments need a mesh. Reuse its node across impacts,
    // while airborne fragments and lingering haze share two GPU batches.
    private readonly List<MeshInstance3D> bursts = [];
    internal static readonly Kind[] BurstKinds = [Kind.Infantry,Kind.Light,Kind.Field,Kind.Heavy,Kind.Flame];
    internal IReadOnlyList<MeshInstance3D> BurstModels => bursts;
    private readonly Dictionary<Kind,Mesh[,]> sculptures = [];
    private static readonly StringName BurstAge = "age";
    private ShaderMaterial burstSurface = null!;
    private int shownBursts;
    private readonly Mesh tracer = Workshop.WithMaterial("Tracer",
        new StandardMaterial3D { VertexColorUseAsAlbedo=true, ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded });
    private readonly List<MeshInstance3D> traces = [];
    internal int ShownShots { get; private set; }
    private readonly MultiMesh clods = new()
    {
        TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors=true,
        Mesh = Workshop.Fragment("Clod"),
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
        burstSurface = landscape.GrainMaterial("res://Burst.gdshader");
        foreach (var kind in BurstKinds)
        {
            var shapes = sculptures[kind] = new Mesh[Explosion.Variants,2];
            for (int i=0;i<Explosion.Variants;i++)
            for (int level=0;level<2;level++)
                shapes[i,level] = Workshop.Get($"Burst{kind}{i}L{level}");
        }
        plumes.Mesh = new QuadMesh { Size=Vector2.One, Material=landscape.GrainMaterial("res://Blast.gdshader") };
        holder.AddChild(new MultiMeshInstance3D { Multimesh=clods });
        holder.AddChild(new MultiMeshInstance3D { Multimesh=plumes, ExtraCullMargin=4,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off });
        holder.AddChild(burstLight);
    }

    private static float BurstSize(Explosion blast) => blast.Kind switch
    {
        Kind.Infantry => .52f,
        Kind.Flame => .88f,
        _ => blast.Width*.5f
    };

    private void ShowBurst(int slot, Explosion blast, Vector3 at, float size, float angle, float age, float zoom)
    {
        if (slot==bursts.Count)
        {
            var node = new MeshInstance3D { MaterialOverride=burstSurface, ExtraCullMargin=2,
                CastShadow=GeometryInstance3D.ShadowCastingSetting.Off };
            bursts.Add(node);
            holder.AddChild(node);
        }
        var burst = bursts[slot];
        var mesh = sculptures[blast.Kind][blast.Variant,zoom<10 ? 1 : 0];
        if (burst.Mesh!=mesh) burst.Mesh=mesh;
        burst.Transform = new Transform3D(new Basis(Vector3.Up,angle).Scaled(Vector3.One*size),at);
        burst.SetInstanceShaderParameter(BurstAge,age);
        burst.Visible = true;
    }

    private int UpdateShots(BattleView view, float zoom)
    {
        int count=0, glints=0;
        // Keep the bright tip readable even with the whole map on screen.
        float size=Math.Max(.055f,zoom*.0054f);
        foreach (var mark in view.Shots(betweenTicks*Battle.TicksPerSecond))
        {
            if (count==traces.Count)
            {
                var node=new MeshInstance3D { Mesh=tracer, CastShadow=GeometryInstance3D.ShadowCastingSetting.Off };
                holder.AddChild(node);
                traces.Add(node);
            }
            var p=mark.Position;
            var d=mark.Direction;
            var basis=Basis.LookingAt(new Vector3(d.X,d.Y,d.Z),Vector3.Up);
            var trace=traces[count++];
            var at=new Vector3(p.X,p.Y,p.Z);
            trace.Transform=new Transform3D(basis.ScaledLocal(Vector3.One*size),at);
            trace.Visible=true;
            if (glints<plumes.InstanceCount)
            {
                var halo=Basis.FromScale(Vector3.One*size*9);
                plumes.SetInstanceTransform(glints,new Transform3D(halo,at));
                plumes.SetInstanceCustomData(glints++,new Color(0,0,-1,0));
            }
        }
        for (int i=count;i<ShownShots;i++)
            traces[i].Visible=false;
        ShownShots=count;
        return glints;
    }

    private void UpdateBlasts(BattleView view, bool running, bool changed, float delta, float zoom)
    {
        if (changed)
            betweenTicks=0;
        else if (running)
            betweenTicks=Math.Min(.25f,betweenTicks+delta);
        int clouds=UpdateShots(view,zoom), stones=0, countBursts=0;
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
            float size=BurstSize(blast);
            float age=t/MathF.Sqrt(size);
            var at=Point(view,blast.At);
            float strength=blast.Opacity(t);
            float radius=blast.Radius(t);
            var drift=new Vector3(blast.X(t)-blast.At.X,0,blast.Y(t)-blast.At.Y);
            float phase=blast.Id*1.728f;

            if (age<1.6f)
            {
                ShowBurst(countBursts++,blast,at,size,phase,age,zoom);
                float flash = Math.Max(0,1-age/.29f);
                if (flash>brightness)
                {
                    brightness=flash;
                    burstLight.Position=at+Vector3.Up*(.42f*size);
                    burstLight.OmniRange=2.7f*size;
                }
                if (flash>0)
                    Puff(at+Vector3.Up*(size*.31f),size*1.74f,size*1.42f,flash*.68f,1,77);

                // Ballistic paths share a launch point. The floor is sampled
                // at the landing cell, so fragments can fall into trenches.
                float small = 1-Mathf.SmoothStep(14,22,zoom);
                int count=age<.035f ? 0 : small==0 ? 18 : (int)(38*size);
                for (int i=0;i<count && stones<clods.InstanceCount;i++)
                {
                    float seed=phase+31.115f*i;
                    float lift=2.2f+1.6f*(1+MathF.Sin(seed));
                    float speed=.92f+.81f*MathF.Cos(seed*2.42f);
                    var dir=Vector3.Right.Rotated(Vector3.Up,phase+i*2.4f+.32f*MathF.Cos(seed));
                    var p=at+dir*(age*speed*size);
                    p.Y+=size*(.084f+age*(lift-4.18f*age));
                    var cell=new Cell(Mathf.RoundToInt(p.X),Mathf.RoundToInt(p.Z));
                    if (!view.Board.Contains(cell) || p.Y<view.Ground(cell))
                        continue;
                    float s=(.031f+.019f*MathF.Sin(seed*1.7f))*size;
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
                if (clouds>=plumes.InstanceCount || opacity<.012f)
                    return;
                plumes.SetInstanceTransform(clouds,new Transform3D(Basis.FromScale(new Vector3(w,h,1)),center));
                float seed=Mathf.PosMod(phase+.1487f*salt,1);
                plumes.SetInstanceCustomData(clouds++,new Color(seed,opacity,heat,t));
            }
        }
        for (int i=countBursts;i<shownBursts;i++)
            bursts[i].Hide();
        shownBursts=countBursts;
        burstLight.Visible=brightness>0;
        burstLight.LightEnergy=brightness*5;
        plumes.VisibleInstanceCount=clouds;
        clods.VisibleInstanceCount=stones;
    }
}
