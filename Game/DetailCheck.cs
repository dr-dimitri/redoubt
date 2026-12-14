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
            if (points.Length==0 || normals.Length!=points.Length || colours.Length!=points.Length ||
                uv.Length!=points.Length || points.Any(p=>!p.IsFinite()) ||
                colours.Any(c=>!float.IsFinite(c.R+c.G+c.B+c.A)) ||
                normals.Any(n=>!n.IsFinite() || n.LengthSquared()<.9f) ||
                uv.Any(p=>!p.IsFinite() || p.X<0 || p.X>=8) || indices.Length%3!=0 ||
                indices.Any(i=>i<0 || i>=points.Length))
                throw new Exception($"Ungültiger Blender-Import {name}");
            var bounds = mesh.GetAabb();
            if (name.StartsWith("Cabin") && (bounds.Position.X<-.5f || bounds.End.X>.5f ||
                bounds.Position.Z<-.5f || bounds.End.Z>.5f))
                throw new Exception($"Kaserne ragt ins Nachbarfeld {name} {bounds}");
            return indices.Length;
        }

        var assets = Enum.GetValues<Condition>().Select(c=>"Cabin{0}_"+(int)c)
            .Concat(["Grey{0}","Khaki{0}","Sack{0}"]);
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
        foreach (string name in new[]{"Loam","Timber","Linen"})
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
        if (Location.IsVillage || Location.TrenchVictory)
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
