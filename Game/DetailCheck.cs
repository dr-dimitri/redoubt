using Godot;
using Redoubt;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class Main
{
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
