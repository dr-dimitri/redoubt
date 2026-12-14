using Godot;
using Redoubt;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class Main
{
    // Film the same deployment clock and mesh instances as an interactive game.
    private async Task CaptureProduction(string? output)
    {
        SetProcess(false);
        SetProcessUnhandledInput(false);
        hud.Hide();
        camera.Near = 1;
        camera.Far = 24;
        int frame = 0;
        if (output!=null) System.IO.Directory.CreateDirectory(output);
        foreach (var product in new[]{Kind.Field,Kind.Biplane})
        {
            bool plane = product==Kind.Biplane;
            var factory = plane ? Kind.Airfield : Kind.Factory;
            var battle = Location.Create();
            var initial = battle.Observe(Player);
            var site = initial.Board.Cells().Where(c=>Battle.PlacementError(initial,factory,c)==null &&
                Battle.Exits(Footprint.Site(factory,c)).All(n=>Battle.PlacementError(initial,Kind.Nest,n)==null))
                .MinBy(c=>c.Distance(new(1,14)));
            foreach (var kind in new[]{factory,product})
            {
                if (battle.Build(Player,kind,site) is string error) throw new Exception(error);
                for (int i=0;i<kind.Info().BuildTicks;i++) battle.Advance();
            }
            troops.Reset();
            camera.Size = plane ? 1.48f : 2.92f;
            landscape.Detail(camera.Size);
            var centre = new Vector3(site.X+(plane ? 0 : .5f),Location.Elevation(site)+(plane ? .38f : .52f),
                site.Y+(plane ? 0 : 1.05f));
            camera.Position = centre + new Vector3(3.2f,3.8f,8);
            camera.LookAt(centre);
            Vector3? first = null;
            for (int tick=0;tick<13;tick++)
            {
                view = battle.Observe(Player);
                var moving = view.Own.Single(p=>p.Kind==product);
                for (int sample=0;sample<6;sample++)
                {
                    troops.Update(view,true,1f/24,camera.Size);
                    first ??= troops.Position(moving,view);
                    if (output!=null) await SaveFilmFrame($"{output}/Produktion-{frame++:D4}.jpg");
                }
                if (tick==12 && (first==null || first.Value.DistanceTo(troops.Position(moving,view))<(plane ? .34f : 1.3f) ||
                    plane && moving.Flight?.Phase!=FlightPhase.Parked))
                    throw new Exception($"Ausfahrt fehlt · {product}");
                battle.Advance();
            }
        }
        GD.Print("AUSFAHRT UND HANGAR OK");
    }

    // Fly the first ordered mission with the live simulation and an inspection camera.
    private async Task CaptureAirfields(string output, bool film)
    {
        SetProcess(false);
        hud.Hide();
        camera.Near = 1;
        camera.Far = 24;
        int frames = 0;
        foreach (var side in new[] { Player, Player.Other() })
        {
            bool blue = side == Redoubt.Side.Blue;
            string name = blue ? "Alliierte" : "Deutsches-Reich";
            var battle = Location.Create();
            var site = Battle.AirfieldNearHQ(battle.Observe(side))
                ?? throw new Exception($"Flugplatz fehlt für {side}");
            void Produce(Kind kind)
            {
                if (battle.Build(side, kind, site) is string failure)
                    throw new Exception(failure);
                for (int i = 0; i < kind.Info().BuildTicks; i++)
                    battle.Advance();
            }
            Produce(Kind.Airfield);
            Produce(Kind.Biplane);
            troops.Reset();
            bool captured = false, started = false;
            for (int tick = 0; tick < 160; tick++)
            {
                view = battle.Observe(side);
                var plane = view.Own.Single(p => p.Kind == Kind.Biplane);
                var flight = plane.Flight!;
                int samples = film ? 6 : 1;
                for (int i = 0; i < samples; i++)
                {
                    troops.Update(view, true, .25f / samples, 1);
                    var center = troops.Position(plane,view);
                    float blend = Mathf.SmoothStep(0,1.9f,center.Y - Location.Grade(center.X,center.Z) - .17f);
                    var pad = new Vector3(site.X,Location.Elevation(site)+.161f,site.Y);
                    // Leave room for the raised wingtip at maximum bank.
                    center = pad.Lerp(center, .21f + .79f * blend);
                    camera.Size = Mathf.Lerp(.98f, film ? 2.03f : 1.56f, blend);
                    float axis = (blue ? 1 : -1) * (.36f+.38f*blend);
                    camera.Position = center + new Vector3(Mathf.Sin(axis)*8,4.6f+blend*1.35f,Mathf.Cos(axis)*8);
                    camera.LookAt(center);
                    if (film)
                        await SaveFilmFrame($"{output}/Flug-{frames++:D4}.jpg");
                    else if (tick == 0)
                        await SaveFigures(output, name + "-Flugplatz");
                    else if (!captured && tick > 22 && flight.Phase == FlightPhase.Outbound && Mathf.Abs(flight.Bank) < .15f)
                    {
                        captured = true;
                        await SaveFigures(output, name + "-Doppeldecker");
                    }
                }
                if (flight.Phase == FlightPhase.Parked)
                {
                    if (started) break;
                    started = true;
                    battle.Command(side,[plane.Id],Location.Zones.First().Cell);
                }
                if (tick == 159)
                    throw new Exception("Rückkehr fehlt");
                battle.Advance();
            }
        }
        if (!film)
        {
            troops.Reset();
            var cells = new Cell[] { new(17,12),new(18,12),new(19,12),new(19,13),new(18,11) };
            var line = cells.Select((cell,i) => new Piece(100+i,Player,Kind.Sandbags,cell,200));
            var wire = cells.Select((cell,i) => new Piece(200+i,Player,Kind.Wire,cell with { Y = cell.Y+3 },95));
            view = view with { Side = Player, Own = line.Concat(wire).ToArray(), Contacts = [] };
            troops.Update(view,false,0,1);
            var point = new Vector3(18,Location.Grade(18,13.4f)+.156f,13.4f);
            camera.Size = 4.67f;
            camera.Position = point + new Vector3(1.34f,7,8);
            camera.LookAt(point);
            await SaveFigures(output, "Befestigungen");
        }
        GD.Print($"FLUGPRÜFUNG OK   {frames} Filmbilder");
    }
}
