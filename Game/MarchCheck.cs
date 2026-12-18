using Godot;
using Redoubt;
using System;
using System.Linq;
using System.Threading.Tasks;
using Side = Redoubt.Side;

public partial class Lobby
{
    private async Task RecordMarch(Main active, string folder)
    {
        System.IO.Directory.CreateDirectory(folder);
        var map = active.Location;
        var zone = map.Zones[1].Cell;
        var mini = active.MiniMap;
        var zoneButton = mini.Position+mini.Size*new Vector2((zone.X+.5f)/map.Board.Width,(zone.Y+.5f)/map.Board.Height);
        Click(active.Marker(active.Current.View.Own.First(p=>p.Kind.GroundTroop())));
        Press(Key.H);
        Click(InfantryOrder(active,OrderKind.Patrol));
        Click(active.Screen(new(9,22)));
        Click(active.Screen(new(5,22)));
        for (int frame=0; frame<480; frame++)
        {
            if (frame is >=74 and <94)
                Click(active.Screen(map.Base(active.Current.Player)),MouseButton.WheelDown);
            if (frame==96)
            {
                Press(Key.Q);
                Click(InfantryOrder(active,OrderKind.Advance));
                Click(active.Screen(zone));
            }
            if (frame==230)
                Click(zoneButton);
            if (frame is >=237 and <246)
                Click(active.Screen(zone),MouseButton.WheelDown);
            if (frame is >=354 and <372 && frame%2==0)
                Click(active.Screen(zone),MouseButton.WheelUp);
            active._Process(1d/12);
            await active.SaveFilmFrame($"{folder}/Marsch-{frame:D4}.jpg");
        }
        RestartGame();
        GD.Print("MARSCHFILM OK");
    }

    private async Task CheckMarch(Main active, Piece troop, bool capture)
    {
        var args = OS.GetCmdlineUserArgs();
        if (capture && active.Location.IsVillage && args.Contains("--marschfilm") &&
            args.FirstOrDefault(a=>a.StartsWith("--aufnahme=")) is string path)
            await RecordMarch(active,path.Split('=',2)[1]+"/Marschfilm");
        var match = active.Current;
        Piece Unit() => match.View.Own.Single(p=>p.Id==troop.Id);
        void Action(OrderKind kind) => Click(InfantryOrder(active,kind));
        void Check(bool valid,string label)
        {
            if (!valid)
                throw new Exception($"Wegpunkte {active.Location.Name} {match.Player} · {label} · {Unit()}");
        }

        // Two clear waypoints close to the starting squad, within the same camera view.
        Cell first = active.Location.IsVillage && match.Player==Side.Blue ? new(9,22) : troop.Cell;
        Cell second = active.Location.IsVillage && match.Player==Side.Blue ? new(5,22) :
            first with { Y = first.Y < 5 ? first.Y+4 : first.Y-4 };
        Click(active.Marker(troop));
        Press(Key.C);
        Action(OrderKind.Hold);
        Action(OrderKind.Patrol);
        Click(active.Screen(first));
        Check(Unit().Assignment?.Kind==OrderKind.Hold,"Erster Klick ersetzt laufenden Auftrag");
        Click(active.Screen(first));
        Check(Unit().Assignment?.Kind==OrderKind.Hold,"Identische Punkte");
        Press(Key.Escape);
        Check(!match.Match.Paused && Unit().Assignment?.Kind==OrderKind.Hold,"Abbruch per Esc");
        Press(Key.M);
        Click(active.Screen(second),MouseButton.Right);
        Check(Unit().Assignment?.Kind==OrderKind.Hold,"Abbruch per Rechtsklick");

        Action(OrderKind.Patrol);
        Click(active.Screen(first));
        Click(active.Screen(second));
        Check(Unit().Target==(troop.Cell==first ? second : first) && Unit().Assignment is MarchOrder {Kind:OrderKind.Patrol},"Patrouille per Leiste");
        bool returning = false, outbound = false;
        for (int i=0; i<48; i++)
        {
            active._Process(.25);
            if (i==4 && capture)
                await Capture($"{active.Location.Name}-Patrouille");
            returning |= Unit().Cell==second && Unit().Target==first;
            outbound |= returning && Unit().Cell==first && Unit().Target==second;
            if (outbound)
                break;
        }
        Check(outbound,"Beide Wendepunkte");
        Press(Key.S);
        Check(Unit().Assignment==null && Unit().Target==null,"Patrouille beenden");
        Press(Key.U);
        Click(active.Screen(second));
        Click(active.Screen(first));
        Check(Unit().Target==second && Unit().Assignment?.Kind==OrderKind.Patrol,"Patrouille per Taste");

        Action(OrderKind.Advance);
        Click(active.Screen(second));
        Check(Unit().Target==second && Unit().Assignment?.Kind==OrderKind.Advance,"Vorrücken per Leiste");
        Press(Key.S);
        Press(Key.M);
        Click(active.Screen(second));
        Check(Unit().Target==second && Unit().Assignment?.Kind==OrderKind.Advance,"Vorrücken per Taste");
        for (int i=0; i<24 && Unit().Assignment!=null; i++)
            active._Process(.25);
        Check(Unit().Cell==second && Unit().Target==null,"Ankunft");
        RestartGame();
        Press(Key.Q);
        Action(OrderKind.Advance);
        Click(active.Screen(active.Location.Zones[0].Cell));
        Check(match.View.Own.Count(p=>p.Assignment?.Kind==OrderKind.Advance)==3,"Gruppenmarsch");
        if (capture)
            await Capture($"{active.Location.Name}-Vorruecken");
        RestartGame();
        GD.Print($"MARSCH OK {active.Location.Name} {match.Player}");
    }
}
