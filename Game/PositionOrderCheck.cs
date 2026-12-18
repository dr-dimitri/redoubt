using Godot;
using Redoubt;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class Lobby
{
    private void DragAt(Vector2 point, Vector2 distance)
    {
        using var motion = new InputEventMouseMotion {
            Position = point, GlobalPosition = point, Relative = distance,
            ButtonMask = MouseButtonMask.Middle
        };
        GetViewport().PushInput(motion,true);
    }

    private void CheckMouse(Main active)
    {
        var board = active.Location.Board;
        var mid = new Cell(board.Width/2,board.Height/2);
        var anchor = board.Cells().Where(c=>active.Location.Terrain(c)=='.').MinBy(c=>c.Distance(mid));
        Vector2 At() => active.Screen(anchor);
        float Scale() => At().DistanceTo(active.Screen(anchor with { X=anchor.X+1 }));
        void Verify(bool valid, string message)
        {
            if (!valid)
                throw new Exception($"Kamera {active.Location.Name} · {message}");
        }

        Press(Key.H);
        var start = At();
        Click(active.MiniMap.GetCenter());
        Verify(start.DistanceTo(At())<.1f,"Minikarte springt");
        active.AdvanceCamera(.09f);
        var moving = At();
        active.AdvanceCamera(.4f);
        Verify(moving.DistanceTo(start)>5 && moving.DistanceTo(At())>5,"Minikarte ohne Übergang");

        start = At();
        DragAt(start,Vector2.Right*100);
        Verify(start.DistanceTo(At())<.1f,"Maus springt");
        active.AdvanceCamera(1f/60);
        float first = start.DistanceTo(At());
        for (int i=0; i<45; i++)
            active.AdvanceCamera(1f/60);
        float full = start.DistanceTo(At());
        Verify(first>2 && first<22 && full>49 && full<61,$"Ziehen {first} / {full}");
        start = At();
        float size = Scale();
        Click(start,MouseButton.WheelUp);
        active.AdvanceCamera(1f/60);
        float partial = Scale()/size;
        active.AdvanceCamera(.8f);
        float ratio = Scale()/size;
        Verify(partial>1 && partial<ratio && ratio>1.07f && ratio<1.10f,$"Zoom {partial} / {ratio}");
        Verify(start.DistanceTo(At())<1.5f,"Zoomanker verrutscht");
        Click(start,MouseButton.WheelDown);
        active.AdvanceCamera(.8f);
        Verify(Mathf.Abs(Scale()-size)<.1f,"Zoom nicht umkehrbar");

        void Swipe(float distance)
        {
            using var pan = new InputEventPanGesture { Position = At(), Delta = Vector2.Right * distance };
            GetViewport().PushInput(pan,true);
        }
        start = At();
        Swipe(3);
        active.AdvanceCamera(1f/60);
        Verify(start.DistanceTo(At()) is >1 and <2.5f,"Trackpad springt");
        active.AdvanceCamera(.6f);
        float travel = start.DistanceTo(At());
        Verify(travel is >10 and <13,"Trackpad-Geschwindigkeit");
        ScrollMap(active,anchor,MouseButton.WheelUp,20);
        start = At();
        Swipe(3);
        active.AdvanceCamera(.7f);
        Verify(start.DistanceTo(At()) is >7 and <9,"Trackpad beim Heranzoomen");
        start = At();
        Swipe(300);
        active.AdvanceCamera(.7f);
        Verify(start.DistanceTo(At()) is >41 and <46,"Begrenzung schneller Wischgesten");
        ScrollMap(active,anchor,MouseButton.WheelDown,20);
        DragAt(At(),Vector2.Left*130);
        active.AdvanceCamera(.025f);
        Click(At());
        start = At();
        active.AdvanceCamera(.5f);
        Verify(start.DistanceTo(At())<.1f,"Kamera läuft nach Klick weiter");
        var field = active.FieldArea;
        var window = GetViewport().GetVisibleRect();
        void Hover(Vector2 point)
        {
            using var eventMotion = new InputEventMouseMotion { Position = point, GlobalPosition = point };
            GetViewport().PushInput(eventMotion,true);
        }
        Vector2 PanForQuarterSecond()
        {
            var before=At();
            for (int i=0;i<15;i++) active.AdvanceCamera(1f/60);
            return before-At();
        }
        float rightTravel=0;
        foreach (var direction in new[]{Vector2.Right,Vector2.Left,Vector2.Up,Vector2.Down})
        {
            var outer = window.GetCenter() + direction*(window.Size*.5f-Vector2.One*6);
            Hover(outer);
            float distance=PanForQuarterSecond().Dot(direction);
            Verify(distance>85,$"Fensterrand {direction} · {distance:F1} px");
            if (direction==Vector2.Right)
            {
                // At zoom 10 the previous ramp covered 86.7 pixels in 15 frames.
                rightTravel=distance;
                Verify(distance is >111 and <115,$"Tempo am Rand · {distance:F1} px");
            }
            Hover(active.MiniMap.GetCenter());
            Verify(PanForQuarterSecond().Length()<.2f,"Schwenk über Minikarte");

            var edge = field.GetCenter() + direction*(field.Size*.5f-Vector2.One*2);
            Hover(edge);
            Verify(PanForQuarterSecond().Dot(direction)>60,"Randschwenk "+direction);
            Click(edge);
            Verify(PanForQuarterSecond().Dot(direction)>60,"Randschwenk nach Klick "+direction);
            Click(edge,MouseButton.WheelUp);
            active.AdvanceCamera(.8f);
            Verify(PanForQuarterSecond().Dot(direction)>60,"Randschwenk nach Zoom "+direction);
            Hover(field.Position-Vector2.Right*30);
            Verify(PanForQuarterSecond().Length()<.2f,"Schwenk über Seitenleiste");
        }
        Hover(new(window.End.X-1,window.GetCenter().Y));
        float straight=PanForQuarterSecond().Length();
        Hover(active.MiniMap.GetCenter());
        PanForQuarterSecond();
        Hover(window.End);
        var diagonal=PanForQuarterSecond();
        Verify(diagonal.X>55 && diagonal.Y>55 && diagonal.Length()<120 && Mathf.Abs(diagonal.Length()-straight)<10,
            $"Diagonale am Fenstereck · {diagonal}");
        Hover(window.End+Vector2.One);
        Verify(PanForQuarterSecond().Length()<.2f,"Schwenk außerhalb des Fensters");
        Click(active.MiniMap.GetCenter());
        active.AdvanceCamera(.15f);
        Hover(new(window.GetCenter().X,window.Position.Y+2));
        active.AdvanceCamera(.3f);
        float afterTrip=PanForQuarterSecond().Dot(Vector2.Up);
        Verify(afterTrip>85,$"Rand während Minikartenfahrt erreicht · {afterTrip:F1} px");
        Click(active.MiniMap.GetCenter());
        Hover(new(window.End.X-2,window.GetCenter().Y));
        Hover(active.MiniMap.GetCenter());
        active.AdvanceCamera(.4f);
        Verify(PanForQuarterSecond().Length()<.2f,"Rand vor Ende der Minikartenfahrt verlassen");
        RestartGame();
        GD.Print($"KAMERA OK {active.Location.Name}   Maus {first:F1} / {full:F1} px   Trackpad {travel:F1} px   Zoom {ratio:F3}   Rand {rightTravel:F1} px/0,25 s");
    }

    private async Task CheckOrientation(Main active, bool capture)
    {
        var match = active.Current;
        var map = active.Location;
        var board = map.Board;
        void Turn(float angle)
        {
            using var swipe = new InputEventPanGesture { Position = active.FieldArea.GetCenter(),
                Delta = Vector2.Right * (angle / .028f), ShiftPressed = true };
            GetViewport().PushInput(swipe, true);
        }
        void Verify(bool valid, string detail)
        {
            if (!valid)
                throw new Exception($"Kartenansicht {map.Name} {match.Player} · {detail}");
        }
        var home = map.Base(match.Player);
        var initial = active.Screen(home);
        for (int mode = 0; mode < 2; mode++)
        {
            for (int i = 0; i < 8; i++)
            {
                Turn(Mathf.Pi / 4);
                Verify(board.Cells().All(c => active.FieldArea.HasPoint(active.Screen(c))), "Kartenrand abgeschnitten");
            }
            Press(Key.Tab);
        }
        Verify(initial.DistanceTo(active.Screen(home)) < .1f, "Übersicht nach voller Drehung");
        var infantry = match.View.Own.First(p => p.Kind == Kind.Infantry);
        var cell = infantry.Cell;
        Click(active.Screen(cell));
        Press(Key.C);
        ScrollMap(active, cell, MouseButton.WheelUp, 15);
        active._Process(.01);
        if (capture)
        {
            await Capture($"{map.Name}-Auswahl");
            active._Process(.55);
            await Capture($"{map.Name}-Auswahl-Reflex");
            Click(active.Screen(cell), shift:true);
            active._Process(.01);
            await Capture($"{map.Name}-Ring");
        }
        var center = active.Screen(cell);
        var next = cell with { X = cell.X + 1 };
        var left = active.Screen(next);
        Turn(1.3f);
        var rotated = active.Screen(next);
        Verify(center.DistanceTo(active.Screen(cell)) < .2f && left.DistanceTo(rotated) > 40, "Drehpunkt");
        Press(Key.Tab);
        var across = active.Screen(next) - center;
        var down = active.Screen(cell with { Y = cell.Y + 1 }) - center;
        Verify(Mathf.Abs(across.Length() - down.Length()) < .2f &&
            Mathf.Abs(across.Normalized().Dot(down.Normalized())) < .001f, "Draufsicht verzerrt");
        Click(active.Screen(cell));
        Verify(match.Selection.SetEquals([infantry.Id]), "Auswahl nach Drehung");
        active._Process(.02);
        if (capture)
            await Capture($"{map.Name}-Draufsicht");
        Click(active.Screen(next), MouseButton.Right);
        Verify(match.View.Own.Single(p => p.Id == infantry.Id).Target == next, "Zielfeld nach Drehung");
        Press(Key.Tab);
        Verify(active.Screen(next).DistanceTo(rotated) < .2f, "Zoom oder Drehung nach Tab verändert");
        RestartGame();
        Verify(initial.DistanceTo(active.Screen(home)) < .1f, "Neustart");
        GD.Print($"DREHUNG UND DRAUFSICHT OK {map.Name} {match.Player}");
    }

    private async Task RecordPositionOrders(Main active, string output)
    {
        System.IO.Directory.CreateDirectory(output);
        var home = active.Location.Base(active.Current.Player);
        var board = active.Location.Board;
        var point = new Vector2((home.X+.5f)/board.Width,(home.Y+.5f)/board.Height);
        void Issue(OrderKind order) => Click(InfantryOrder(active,order));
        var units=active.Current.View.Own.Where(p=>p.Kind.GroundTroop()).ToArray();
        Click(active.Marker(units[0]));
        Click(active.Marker(units[1]),shift:true);
        Click(active.GroupButton(0).GetCenter());
        for (int frame=0; frame<360; frame++)
        {
            if (frame==10)
                Click(active.MiniMap.Position+point*active.MiniMap.Size);
            if (frame==32)
                Issue(OrderKind.Hold);
            if (frame==61)
                Issue(OrderKind.Cover);
            if (frame is >=40 and <70)
                DragAt(active.Screen(home),new Vector2(1,5.1f));
            if (frame is 75 or 85 or 95)
                Click(active.Screen(home)-Vector2.Down*55, MouseButton.WheelUp);
            if (frame==180)
                Issue(OrderKind.Capture);
            if (frame is >=189 and <258 && frame%3==0)
                Click(active.Screen(home),MouseButton.WheelDown);
            if (frame==298)
                Click(InfantryOrder(active,OrderKind.Capture,1));
            active._Process(1d/30);
            await active.SaveFilmFrame($"{output}/Befehle-{frame:D4}.jpg");
        }
        RestartGame();
        GD.Print("BEFEHLSFILM OK");
    }

    private async Task CheckPositionOrders(Main active, bool capture)
    {
        var match = active.Current;
        Piece[] Group() => match.View.Own.Where(p=>match.Selection.Contains(p.Id)).ToArray();
        void Check(bool valid,string label)
        {
            if (!valid)
                throw new Exception($"Stellungsbefehle {active.Location.Name} {match.Player} · {label}");
        }
        CheckMouse(active);
        await CheckOrientation(active,capture);
        var args = OS.GetCmdlineUserArgs();
        if (capture && active.Location.IsVillage && args.Contains("--befehlsfilm") &&
            args.FirstOrDefault(a=>a.StartsWith("--aufnahme=")) is string path)
            await RecordPositionOrders(active,path.Split('=',2)[1]+"/Befehlsfilm");
        Press(Key.Q);
        Click(active.GroupButton(0).GetCenter());
        Click(InfantryOrder(active,OrderKind.Capture));
        Check(Group().Length==3 && Group().All(p=>p.Assignment?.Kind==OrderKind.Capture) &&
            Group().Select(p=>p.Assignment!.ReferenceId).Distinct().Count()==1,"Automatisches Ziel");
        for (int zone=0; zone<2; zone++)
        {
            Click(InfantryOrder(active,OrderKind.Capture,zone));
            Check(Group().All(p=>p.Assignment?.ReferenceId==zone),"Zone direkt");
        }
        Press(Key.Z);
        if (capture)
            await Capture($"{active.Location.Name}-Kontrollzone");
        Click(InfantryOrder(active,OrderKind.Hold));
        Check(Group().All(p=>p.Assignment?.Kind==OrderKind.Hold && p.Target==null),"Stellung halten");
        Press(Key.S);
        Press(Key.V);
        Check(Group().All(p=>p.Assignment?.Kind==OrderKind.Hold) && active.ActiveOrder(Key.V),"Halten per Taste");
        Click(InfantryOrder(active,OrderKind.Cover));
        Check(Group().All(p=>p.Assignment?.Kind==OrderKind.Cover && p.Target!=null),"Deckung");
        Press(Key.S);
        Press(Key.D);
        Check(Group().All(p=>p.Assignment?.Kind==OrderKind.Cover),"Deckung per Taste");
        if (capture)
        {
            Press(Key.H);
            Press(Key.D);
            active._Process(.5);
            await Capture($"{active.Location.Name}-Schutzsuche");
        }
        for (int i=0; i<90 && Group().Any(p=>p.Assignment?.Kind==OrderKind.Cover); i++)
            active._Process(.25);
        Check(Group().Length==3 && !active.ActiveOrder(Key.V) && Group().All(p=>match.View.Cover(p.Cell) &&
            p.Assignment?.Kind==OrderKind.Hold),"Ankunft in Deckung");
        RestartGame();
        GD.Print($"STELLUNGSBEFEHLE OK {active.Location.Name} {match.Player}");
    }
}
