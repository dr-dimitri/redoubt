using Godot;
using Redoubt;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class Main
{
    private static readonly Kind[] Positions = [Kind.Light, Kind.Field, Kind.Heavy, Kind.Nest, Kind.Balloon];

    private static void CheckModels()
    {
        var shapes = new Models();
        foreach (var side in Enum.GetValues<Redoubt.Side>())
        foreach (var kind in Positions.Concat(new[] { Kind.Biplane, Kind.Airfield, Kind.Factory, Kind.Wire, Kind.Sandbags }))
        {
            int previous = 0;
            foreach (var level in Enum.GetValues<FigureMesh.Quality>())
            {
                var mesh = shapes.Get(kind, side, level);
                using var arrays = mesh.SurfaceGetArrays(0);
                var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                var normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
                var indices = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
                if (kind.Outpost())
                {
                    var uv = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
                    var channels = uv.Select(v=>Mathf.RoundToInt(v.Y)).ToHashSet();
                    var expected = kind==Kind.Nest ? Enumerable.Range(10,6) : Enumerable.Range(16,11).Append(9);
                    var wreck = shapes.Get(kind,side,level,damage:Condition.Ruin);
                    using var other = shapes.Get(kind,side.Other(),level).SurfaceGetArrays(0);
                    if (expected.Any(i=>!channels.Contains(i)) || mesh==wreck ||
                        vertices.SequenceEqual(other[(int)Mesh.ArrayType.Vertex].AsVector3Array()))
                        throw new Exception($"Waffenmodell oder Bewegungsgruppe fehlt · {kind} {side} {level}");
                    bool australian = side==Redoubt.Side.Blue && kind!=Kind.Heavy && level!=FigureMesh.Quality.Distant;
                    if (australian!=uv.Any(v=>Mathf.RoundToInt(v.X)==25))
                        throw new Exception($"Ärmelabzeichen · {kind} {side} {level}");
                    if (kind.Artillery())
                    {
                        var muzzle=Ordnance.For(kind,side).Muzzle();
                        var colors=arrays[(int)Mesh.ArrayType.Color].AsColorArray();
                        if (!colors.Any(c=>c.A is >.50f and <.58f))
                            throw new Exception($"Ladebewegung fehlt · {kind} {side} {level}");
                        if (!Enumerable.Range(0,vertices.Length).Any(i=>Mathf.RoundToInt(uv[i].Y)==18 &&
                            vertices[i].DistanceTo(muzzle)<.002f))
                            throw new Exception($"Mündungsfeuer versetzt · {kind} {side} {level}");
                    }
                }
                if (vertices.Length == 0 || normals.Length != vertices.Length ||
                    vertices.Any(v => !v.IsFinite()) || normals.Any(v => !v.IsFinite() || v.LengthSquared() < .9f) ||
                    indices.Length % 3 != 0 || indices.Any(i => i < 0 || i >= vertices.Length) ||
                    indices.Length <= previous || mesh.GetAabb().End.Y < (kind == Kind.Balloon ? 2.6f : kind == Kind.Biplane ? .23f : kind.Barrier() ? .29f : kind.Artillery() ? .28f : .35f))
                    throw new Exception($"Ungültiges Modell {kind} {side} {level}");
                previous = indices.Length;
            }
        }
        // The extra post on a free end stops short of the border. All
        // connected edges must reach it, also at bends and junctions.
        foreach (var kind in new[]{Kind.Wire,Kind.Sandbags})
        foreach (var level in Enum.GetValues<FigureMesh.Quality>())
        for (int mask=0;mask<16;mask++)
        {
            var box = shapes.Get(kind,Redoubt.Side.Blue,level,mask).GetAabb();
            int edges = (box.End.X>=.497f ? 1 : 0) | (box.End.Z>=.497f ? 2 : 0) |
                (box.Position.X<=-.497f ? 4 : 0) | (box.Position.Z<=-.497f ? 8 : 0);
            if (edges!=mask)
                throw new Exception($"Anschlüsse von {kind} bei {level} sind {edges}, erwartet {mask}");
        }
        GD.Print("STELLUNGEN UND BALLONE OK");
        GD.Print("FLUGMODELLE UND BEFESTIGUNGEN OK");
    }

    // Both sides of the actual map in the same light. Freeze only the
    // simulation inputs so the normal renderer still evaluates each pose.
    private async Task CheckOrdnance(string? output)
    {
        SetProcess(false);
        hud.Hide();
        camera.Near=1;
        camera.Far=23;
        var start=session.View;
        Cell cell=new(18,12);
        var center=new Vector3(cell.X+.5f,Location.Grade(cell.X,cell.Y)+.205f,cell.Y);
        camera.Position=center+new Vector3(1,5,8);
        camera.LookAt(center);
        foreach (var kind in Positions.Where(k=>k.Outpost()))
        {
            troops.Reset();
            var left=new Piece(20,Redoubt.Side.Blue,kind,cell,kind.Info().Health);
            var right=left with { Id=21, Side=Redoubt.Side.Gold, Cell=new(19,12) };
            view=start with { Tick=1, Own=[left], Contacts=[right], Impacts=[] };
            Vector4 Pose(Piece p) => troops.InspectionModel(p.Id).GetInstanceShaderParameter("firing").AsVector4();
            async Task Frame(string tag,float zoom)
            {
                camera.Size=zoom;
                landscape.Detail(zoom);
                troops.Update(view,false,0,zoom);
                if (output!=null) await SaveFigures(output,$"{Location.Name}-{kind}-{tag}");
            }
            foreach (float span in new[]{10f,5f,1.52f})
            {
                await Frame($"Ruhe-{span:0.##}",span);
                foreach (var p in new[]{left,right})
                {
                    var body=troops.InspectionModel(p.Id);
                    if (Pose(p)!=Vector4.Zero || body.GetInstanceShaderParameter("ensign").AsInt32()!=(int)Location.Ensign(p.Side))
                        throw new Exception($"Ruhepose oder Uniform · {kind} {p.Side}");
                }
            }
            view=view with { Tick=2, Own=[left with { LastAttack=2 }], Contacts=[right with { LastAttack=2 }] };
            await Frame("Feuer",1.58f);
            if (Pose(left).X!=1 || Pose(right)!=Pose(left)) throw new Exception($"Feuerstoß · {kind}");
            troops.Update(view,true,.08f,1.58f);
            var animated=Pose(left);
            troops.Update(view,false,.1f,1.58f);
            if (animated.X<=1 || animated!=Pose(left)) throw new Exception($"Pause · {kind}");
            if (kind.Artillery())
            {
                view=view with { Tick=2+Math.Min(kind.Info().Cooldown,12)/2 };
                await Frame("Laden",1.52f);
                if (Pose(left).W is <.39f or >.51f) throw new Exception($"Nachladen · {kind}");
                view=view with { Tick=24, Own=[left with { Cell=new(19,12) }], Contacts=[] };
                troops.Update(view,true,.1f,1.52f);
                if (Pose(left).Z!=1 || Pose(left).X!=0) throw new Exception($"Transport · {kind}");
                view=view with { Tick=25, Own=[], Impacts=[new(cell,cell,kind,true,kind,left.Side),
                    new(right.Cell,right.Cell,kind,true,kind,right.Side)] };
            }
            else
                view=view with { Tick=25, Own=[], Contacts=[], Wrecks=new System.Collections.Generic.Dictionary<Cell,Wreck>
                    { [cell]=new(left.Side,kind),[right.Cell]=new(right.Side,kind) } };
            await Frame("Verlust",1.52f);
            if (kind.Artillery())
            {
                troops.Update(view,true,3,1.52f);
                if (troops.EffectsMoving) throw new Exception($"Trümmer bleiben liegen · {kind}");
            }
        }
        GD.Print($"WAFFEN OK · {Location.Name} · beide Seiten, drei Detailstufen, Feuer, Pause, Verlegung und Verlust");
        await MeasureOrdnance(start,center,output);
    }

    // Isolate rendering cost from pathfinding. Replay eight firing crews
    // with 32 infantry squads, without advancing an actual match.
    private async Task MeasureOrdnance(BattleView start,Vector3 center,string? output)
    {
        center.X=21.5f;
        center.Y=Location.Grade(center.X,center.Z)+.205f;
        camera.Position=center+new Vector3(0,6,8);
        camera.LookAt(center);
        Kind[] row=[Kind.Nest,Kind.Light,Kind.Field,Kind.Heavy];
        int[] ranks=[12,9,10,14,15];
        Piece[] Battery(Redoubt.Side side,int x) =>
            Enumerable.Range(0,20).Select(i=>
            {
                var kind=i<4 ? row[i] : Kind.Infantry;
                var at=new Cell(x+i%4,ranks[i/4]);
                return new Piece(x*100+i,side,kind,at,kind.Info().Health);
            }).ToArray();
        var left=Battery(Redoubt.Side.Blue,18);
        var right=Battery(Redoubt.Side.Gold,22);
        foreach (int span in new[]{5,10})
        {
            troops.Reset();
            camera.Size=span;
            landscape.Detail(span);
            var times=new double[180];
            ulong last=0;
            for (int frame=0;frame<times.Length+60;frame++)
            {
                if (frame%15==0)
                {
                    int tick=1+frame/15;
                    foreach (var group in new[]{left,right})
                    for (int i=0;i<row.Length;i++)
                        if ((tick-1)%group[i].Stats.Cooldown==0)
                            group[i]=group[i] with { LastAttack=tick };
                    view=start with { Tick=tick, Own=[..left], Contacts=[..right], Impacts=[] };
                }
                troops.Update(view,true,1f/60,span);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                ulong now=Time.GetTicksUsec();
                if (frame>=60) times[frame-60]=(now-last)/1000d;
                last=now;
            }
            Array.Sort(times);
            GD.Print($"WAFFEN LAST · {Location.Name} · Zoom {span} · {1000/times.Average():F1} FPS · P95 {times[170]:F1} ms");
            if (output!=null) await SaveFigures(output,$"{Location.Name}-Batterie-{span}");
        }
    }

    private async Task CaptureModels(string output)
    {
        hud.Hide();
        camera.Near = 1;
        camera.Far = 18;
        var cell = new Cell(18, 12);
        foreach (var side in Enum.GetValues<Redoubt.Side>())
        {
            bool blue = side == Redoubt.Side.Blue;
            string name = blue ? "Alliierte" : "Deutsches-Reich";
            view = session.Match.Observe(side);
            foreach (var type in Positions)
            {
                troops.Reset();
                var piece = new Piece(21, side, type, cell, type.Info().Health);
                view = view with { Own = [piece], Contacts = [] };
                troops.Update(view, false, 0, 1);
                bool balloon = type == Kind.Balloon;
                var center = troops.Position(piece, view) + Vector3.Up * (balloon ? -.279f : .208f);
                camera.Size = balloon ? 1.77f : type == Kind.Heavy ? 1.17f : 1.03f;
                camera.Position = center + (balloon ? new Vector3(1.3f, 3.75f, 7.5f) :
                    new Vector3(blue ? 3.97f : -3.97f, 3.35f, 6.18f));
                camera.LookAt(center);
                await SaveFigures(output, $"{name}-{type}");
                if (balloon)
                {
                    camera.Size = 3.36f;
                    camera.LookAt(center - Vector3.Up * .724f);
                    await SaveFigures(output, $"{name}-Standort");
                }
            }
        }
        GD.Print("MODELLANSICHTEN OK");
    }

    // Reproducible camera pass using the same mesh cache and loss animation as a match.
    private async Task CaptureModelFilm(string output)
    {
        SetProcess(false);
        hud.Hide();
        camera.Near = 1;
        camera.Far = 22;
        int frameNumber = 0;
        var cell = new Cell(18, 12);
        var ground = new Vector3(cell.X, Location.Elevation(cell), cell.Y);
        foreach (var (type, side) in new[] {
            (Kind.Light, Player), (Kind.Field, Player.Other()), (Kind.Heavy, Player),
            (Kind.Nest, Player.Other()), (Kind.Balloon, Player), (Kind.Balloon, Player.Other()) })
        {
            troops.Reset();
            var observer = session.Match.Observe(side);
            bool balloon = type == Kind.Balloon;
            bool crash = balloon && side != Player;
            int frames = balloon ? 108 : 66;
            var piece = new Piece(21, side, type, cell, type.Info().Health);
            for (int i = 0; i < frames; i++)
            {
                float t = i / (frames - 1f);
                bool gone = crash && i >= 65;
                view = observer with
                {
                    Own = gone ? [] : [piece], Contacts = [], Tick = i,
                    Impacts = crash && i == 65 ? [new Impact(cell, cell, type, true, type, side)] : []
                };
                troops.Update(view, true, 1f / 30, 1);
                var center = ground + Vector3.Up * (type == Kind.Heavy ? .311f : .224f);
                float horizontal = (.98f - .92f * t) * (side == Player ? 1 : -1);
                camera.Size = (type == Kind.Heavy ? 1.16f : 1.11f) - .08f * t;
                if (balloon)
                {
                    float pull = crash ? Mathf.SmoothStep(.25f, .72f, t) : .93f - Mathf.SmoothStep(0, 1, t) * .93f;
                    camera.Size = Mathf.Lerp(1.82f, 3.53f, pull);
                    horizontal = -.21f + .56f * t;
                    center = ground + Vector3.Up * Mathf.Lerp(2.07f, 1.385f, pull);
                }
                camera.Position = center + new Vector3(Mathf.Sin(horizontal) * 7.5f,
                    balloon ? 4.12f : 3.62f - t * .83f, Mathf.Cos(horizontal) * 7.5f);
                camera.LookAt(center);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var frame = GetViewport().GetTexture().GetImage();
                if (frame.GetWidth() > 1920)
                    frame.Resize(1920, 1920 * frame.GetHeight() / frame.GetWidth(), Image.Interpolation.Bilinear);
                if (frame.SaveJpg($"{output}/Modell-{frameNumber++:D3}.jpg", .97f) != Error.Ok)
                    throw new Exception("Modellaufnahme fehlgeschlagen");
            }
        }
        GD.Print($"MODELLFILM OK {frameNumber}");
    }
}
