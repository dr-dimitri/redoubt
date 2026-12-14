using Godot;
using Redoubt;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class Main
{
    // Fly the first automatic mission with the live simulation and an inspection camera.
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
            bool captured = false;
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
                    break;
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
