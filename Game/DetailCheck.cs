using Godot;
using Redoubt;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class Main
{
    private static void CheckWorkshop()
    {
        static int Check(string name)
        {
            Mesh mesh = Workshop.Get(name);
            using var arrays = mesh.SurfaceGetArrays(0);
            var points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
            var colours = arrays[(int)Mesh.ArrayType.Color].AsColorArray();
            var uv = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
            var indices = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
            // Godot quantises large UV ranges. Allow less than one thousandth
            // of a channel, well below the shader's half-unit rounding boundary.
            if (points.Length==0 || normals.Length!=points.Length || colours.Length!=points.Length ||
                uv.Length!=points.Length || points.Any(p=>!p.IsFinite()) ||
                colours.Any(c=>!float.IsFinite(c.R+c.G+c.B+c.A)) ||
                normals.Any(n=>!n.IsFinite() || n.LengthSquared()<.9f) ||
                uv.Any(p=>!p.IsFinite() || p.X<-.001f || p.X>25.001f || p.Y<-.001f || p.Y>26.001f) || indices.Length%3!=0 ||
                indices.Any(i=>i<0 || i>=points.Length))
                throw new Exception($"Ungültiger Blender-Import {name}");
            if (name.StartsWith("Staff") || name.StartsWith("Cabin") || name.StartsWith("Hangar") || name.StartsWith("Factory"))
            {
                var cloth = Enumerable.Range(0,points.Length)
                    .Where(i=>uv[i].DistanceTo(new Vector2(23,7))<.01f).ToArray();
                if (name.EndsWith("_4") ? cloth.Length!=0 :
                    cloth.Length<44 || cloth.Any(i=>points[i].Y<(name.StartsWith("Staff") ? .89f : .56f)) ||
                    !cloth.Any(i=>colours[i].R<.01f && colours[i].G<.01f) ||
                    !cloth.Any(i=>colours[i].R>.99f && colours[i].G>.99f))
                    throw new Exception($"Fehlerhaftes Flaggentuch bei {name}");
            }
            var bounds = mesh.GetAabb();
            if (name.StartsWith("Cabin") && (bounds.Position.X<-.5f || bounds.End.X>.5f ||
                bounds.Position.Z<-.5f || bounds.End.Z>.5f))
                throw new Exception($"Kaserne ragt ins Nachbarfeld {name} {bounds}");
            return indices.Length;
        }

        var assets = Enum.GetValues<Condition>().SelectMany(c =>
            new[]{"Cabin","Staff","Hangar","Factory","House0L","House1L","House2L","House3L"}
                .Select(model=>model+"{0}_"+(int)c))
            .Concat(["Grey{0}","Khaki{0}","Brim{0}","Skirt{0}","Sack{0}","Shelter{0}","BiplaneBlue{0}","BiplaneGold{0}",
                "Bayonet{0}",
                "CanvasSmall{0}","CanvasLarge{0}","LeatherSmall{0}","LeatherLarge{0}","RollLow{0}","RollHigh{0}",
                "Duckboard{0}","Revetment{0}","Ladder{0}","Breach{0}","BalloonBlue{0}","BalloonGold{0}",
                "BalloonRuin{0}","WireRuin{0}","SandbagsRuin{0}"])
            .Concat(from kind in Positions where kind.Outpost()
                    from side in Enum.GetValues<Redoubt.Side>()
                    from state in new[] {"","Ruin"}
                    select $"{kind}{side}{state}{{0}}")
            .Concat(Enumerable.Range(0,16).SelectMany(i=>new[]{"Wire"+i+"L{0}","Sandbags"+i+"L{0}"}))
            .Concat(Enumerable.Range(0,5).Select(i=>"Tree"+i+"L{0}"))
            .Concat(Enumerable.Range(0,3).Select(i=>"Rim"+i+"L{0}"))
            .Append("LochnagarL{0}");
        foreach (var asset in assets)
        {
            int previous = 0;
            foreach (var level in Enum.GetValues<FigureMesh.Quality>())
            {
                int count = Check(string.Format(asset,(int)level));
                if (count<=previous) throw new Exception($"Detailstufe {level} für {asset} fehlt");
                previous = count;
            }
        }
        foreach (string name in new[]{"Turf","Blades","Ears","Flint","Bowl0","Bowl1","Bowl2","Clod","Splinter","BrickChip","Tracer"})
            Check(name);
        foreach (var kind in Troops.BurstKinds)
        for (int i=0;i<Explosion.Variants;i++)
        {
            string name = $"Burst{kind}{i}L";
            if (Check(name+0)>=Check(name+1))
                throw new Exception($"Detailstufe fehlt für {name}");
            for (int level=0;level<2;level++)
            {
                using var arrays = Workshop.Get(name+level).SurfaceGetArrays(0);
                var radius = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array()
                    .Max(p=>new Vector2(p.X,p.Z).Length());
                var layers = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array()
                    .Select(v=>Mathf.RoundToInt(v.X)).ToHashSet();
                if (Math.Abs(radius-1)>.005f || !layers.SetEquals([0,1,2,3,4]))
                    throw new Exception($"Ungültiger Radius oder fehlende Schicht {name}{level}");
            }
        }
        foreach (string name in new[]{"Loam","Timber","Linen","Sward","Bark","Planks"})
        {
            using var image = Workshop.Bake(name).GetImage();
            int width = name=="Linen" ? 512 : 1024;
            if (!image.HasMipmaps() || image.GetSize()!=new Vector2I(width,width))
                throw new Exception($"Fehlerhafte Materialtextur {name}");
        }
        GD.Print("BLENDER-MODELLE UND MATERIALIEN OK");
    }

    // Controlled detail shots, separate from the live --front battle.
    // All transforms and the order of the shots are independent of frame time.
    private async Task MeasureDetails(string? output,Action checkOutput)
    {
        SetProcess(false);
        SetProcessUnhandledInput(false);
        hud.Hide();
        bool extension = OS.GetCmdlineUserArgs().Contains("--ausbau");
        if ((!extension && Location.IsVillage) || Location.TrenchVictory)
            throw new InvalidOperationException("Die Werkstatt verwendet Beaumont-Hamel im HQ-Modus.");

        var start = session.View;
        var barracks = new Piece(11,Player,Kind.Barracks,new(13,11),Kind.Barracks.Info().Health);
        var infantry = start.Own.Single(p=>p.Kind==Kind.Infantry) with { Cell=new(13,12) };
        var line = infantry with { Id=12, Cell=new(15,11) };
        var men = infantry with { Id=13, Cell=new(18,12) };
        view = start with { Own=[barracks,infantry,line,men], Contacts=[] };
        troops.Reset();
        camera.Near = 1;
        camera.Far = 23;
        Vector3 Focus(float x,float z,float y) => new(x,Location.Grade(x,z)+y,z);
        if (extension)
        {
            // Same patch of ground, pose and camera for each release. The
            // inspection models use the regular animation and level of detail.
            Cell at = new(18,12);
            async Task Model(string label, Kind kind, float zoom, float height, Vector3 offset, bool gold=false)
            {
                var side = gold ? Player.Other() : Player;
                var piece = new Piece(37,side,kind,at,kind.Info().Health);
                if (kind==Kind.Biplane)
                    piece = piece with { Flight = new Flight(FlightPhase.Outbound,new(at.X,at.Y),0,
                        Height:2.35f, Pitch:.045f, Bank:-.17f, Throttle:.91f) };
                view = session.Match.Observe(side) with { Own=[piece], Contacts=[] };
                troops.Reset();
                troops.Update(view,false,0,zoom);
                var center = troops.Position(piece,view) + Vector3.Up*height;
                await Shot(label,center,offset,zoom);
            }
            Vector3 facade = new(4.5f,4.2f,8), sideView = new(3.9f,3.8f,6.45f);
            await Model("Waffenfabrik",Kind.Factory,2.52f,.59f,facade);
            await Model("Fabrik-Stab",Kind.Factory,2.52f,.59f,new(-4.3f,4.8f,8),true);
            if (Location.IsVillage)
            {
                await Model("Australien",Kind.HQ,2.18f,.42f,facade);
                return;
            }
            await Model("Hauptquartier",Kind.HQ,2.18f,.42f,facade);
            await Model("Stab",Kind.HQ,2.18f,.42f,new(-4.3f,4.8f,8),true);
            troops.Reset();
            view = start with { Own=[], Contacts=[], Houses = new System.Collections.Generic.Dictionary<Cell,int>
                { [new(16,12)]=150, [new(17,12)]=150, [at]=150, [new(19,12)]=85 } };
            await Shot("Dorf",Focus(17.5f,12,.34f),new(2.4f,4.7f,8),3.22f);
            await Shot("Dorfhaus",Focus(17,12,.4f),new(2.15f,3.1f,8),1.25f);
            await Model("Flugplatz",Kind.Airfield,1.65f,.4f,new(3,5,8));
            await Model("Doppeldecker",Kind.Biplane,1.68f,0,new(5.1f,4.75f,6.45f));
            await Model("Flieger",Kind.Biplane,1.68f,0,new(5.1f,4.75f,6.45f),true);
            await Model("Leicht",Kind.Light,1.06f,.19f,sideView);
            await Model("Feld",Kind.Field,1.1f,.21f,sideView);
            await Model("Schwer",Kind.Heavy,1.22f,.26f,sideView);
            await Model("Nest",Kind.Nest,1.09f,.21f,sideView);
            troops.Reset();
            view = start with { Own=[], Contacts=[] };
            var door = Location.Bunkers.OrderBy(c=>c.Distance(new(13,12))).ThenBy(c=>c.Y).ThenBy(c=>c.X).First();
            await Shot("Unterstand",Focus(door.X-.21f,door.Y,-.11f),new(7,4.2f,1.8f),1.37f);
            await Model("Infanterie",Kind.Infantry,.75f,.245f,new(7,2.1f,3.24f));
            await Model("Feldgrau",Kind.Infantry,.75f,.245f,new(-7,2.1f,3.24f),true);
            await Model("Gepaeck",Kind.Infantry,.76f,.27f,new(-7,3.5f,3.7f));
            return;
        }
        await Shot("Kaserne",Focus(13,11,.24f),new(4.5f,4.2f,8),1.08f);
        await Shot("Graben",Focus(15,11,-.06f),new(-4.3f,7,5),2.45f);
        await Shot("Infanterie",Focus(18,12,.26f),new(7,2.25f,3.24f),.74f);
        await Shot("Gepaeck",Focus(18,12,.31f),new(-7,3.2f,3.7f),.73f);
        await Shot("Boden",Focus(24,11,0),new(1.7f,6,6),2.55f);
        await Shot("Spielansicht",Focus(13.7f,11.4f,0),new(2,7,6.85f),5);

        if (output!=null && OS.GetCmdlineUserArgs().Contains("--schaden"))
        {
            camera.Size = 1.24f;
            var centre = Focus(13,11,.24f);
            camera.Position = centre + new Vector3(4.5f,4.2f,8);
            camera.LookAt(centre);
            landscape.Detail(camera.Size);
            foreach (var side in Enum.GetValues<Redoubt.Side>())
            foreach (int percent in new[]{100,80,50,20,0})
            {
                troops.Reset();
                var p = barracks with { Side=side, Health=barracks.Health*percent/100 };
                view = start with { Own=[p], Contacts=[] };
                troops.Update(view,false,0,camera.Size);
                await SaveFigures(output,$"Kaserne-{side}-{percent}");
            }
        }

        async Task Shot(string name,Vector3 centre,Vector3 offset,float zoom)
        {
            camera.Size = zoom;
            camera.Position = centre+offset;
            camera.LookAt(centre);
            landscape.Detail(zoom);
            var pose = camera.Transform;
            const int warmup = 60, count = 240;
            var times = new double[count];
            ulong previous = 0;
            for (int i=-warmup;i<count;i++)
            {
                troops.Update(view,true,1f/60,zoom);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                ulong now = Time.GetTicksUsec();
                if (i>=0) times[i]=(now-previous)/1000d;
                previous = now;
                checkOutput();
                if (camera.Transform!=pose || camera.Size!=zoom)
                    throw new Exception($"Kamera bewegt bei {name}");
            }
            Array.Sort(times);
            var size = GetWindow().Size;
            GD.Print("DETAIL " + System.Text.Json.JsonSerializer.Serialize(new
            {
                name, width=size.X, height=size.Y, zoom, images=count,
                fps=1000/times.Average(), median=(times[119]+times[120])*.5, p95=times[227], p99=times[237]
            }));
            if (output!=null) await SaveFigures(output,name);
        }
    }
}
