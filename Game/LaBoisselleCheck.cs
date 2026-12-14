using Godot;
using Redoubt;
using System;
using System.Linq;
using System.Threading.Tasks;
using Side = Redoubt.Side;

public partial class Lobby
{
    private async Task CheckLaBoisselle()
    {
        try
        {
            await InitialFullscreen();
            var args = OS.GetCmdlineUserArgs();
            if (args.Contains("--klein")) await TestWindow();
            string? output = args.FirstOrDefault(a=>a.StartsWith("--aufnahme="))?.Split('=',2)[1];
            void Pick(Button b) => Click(b.GetGlobalRect().GetCenter());
            foreach (var player in Enum.GetValues<Side>())
            {
                Pick(exercise);
                Pick(places[2]);
                Pick(sides[(int)player]);
                await Frame();
                if (Map!=Somme.LaBoisselle || start.Disabled || !places[2].Visible)
                    throw new Exception("La Boisselle fehlt in der freien Übung");
                Pick(practiceModes[1]);
                await Frame();
                if (!book || places[2].Visible) throw new Exception("Kartenwahl im Übungsheft");
                Pick(practiceModes[0]);
                await Frame();
                if (book || Map!=Somme.LaBoisselle) throw new Exception("Kartenwahl verloren");
                await Capture($"Menü-{player}");
                Pick(start);
                await Frame();
                var active = game ?? throw new Exception("Freie Übung fehlt");
                active.SetProcess(false);
                Press(Key.Enter);
                if (active.Player!=player || active.Current.Match.Paused || !active.Practice)
                    throw new Exception("Falscher Übungsstart");
                await active.CheckCrater(output);
                await active.CheckDetour(p=>Click(p,MouseButton.Right));
                await Capture($"Weg-{player}");
                Press(Key.F3);
                if (active.Player==player) throw new Exception("Seitenwechsel fehlt");
                Press(Key.Escape);
                await Frame();
                Click(active.DialogButton("Zur Auswahl"));
                await Frame();
                Pick(modes[(int)player]);
                if (game!=null || places[2].Visible || Map==Somme.LaBoisselle || start.Disabled)
                    throw new Exception("Übungskarte im regulären Spiel");
            }
            GD.Print("LA BOISSELLE OK");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PrintErr(error);
            GetTree().Quit(1);
        }
    }
}

internal sealed partial class Landscape
{
    internal void CheckRim(float span)
    {
        var (_,meshes,batches) = scenery.Single(s=>s.Prefix=="LochnagarL");
        if (batches.Count!=1 || batches[0].Mesh!=meshes[(int)FigureMesh.Detail(span)])
            throw new Exception($"Lochnagar · Detailstufe bei {span}");
    }
}

public partial class Main
{
    internal async Task CheckCrater(string? output)
    {
        if (Player==Side.Blue) CheckWorkshop();
        var center = Location.Landmark!.Center;
        var unit = view.Own.Where(p=>p.Kind==Kind.Infantry).MinBy(p=>p.Cell.Distance(center))!;
        if (view.Own.Length!=34 || view.Platoons.Length!=3) throw new Exception("Unvollständige Belegung");

        void Look(Cell at, float span)
        {
            camera.Size = span;
            focus = new(at.X,0,at.Y);
            Aim();
            landscape.CheckRim(span);
            troops.Update(view,false,0,span);
            hud.QueueRedraw();
        }

        if (output!=null && Player==Side.Blue)
        {
            hud.Hide();
            Look(center with { Y=center.Y-2 },17);
            await SavePreview(output,"LaBoisselle");
            hud.Show();
        }
        CheckRelief();
        foreach (var cell in view.Board.Cells())
        {
            cursor = MiniPoint(cell);
            if (MiniCell()!=cell) throw new Exception($"Minikarte versetzt bei {cell}");
        }
        cursor = new(-1,-1);
        foreach (float span in new[]{3.79f,3.8f,9.99f,10f,9.99f,3.79f})
        {
            Look(center with { X=center.X-4 },span);
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        }
        if (output!=null)
        {
            await SaveFigures(output,$"Kreide-{Player}");
            Look(new(44,4),7);
            await SaveFigures(output,$"Ortsrand-{Player}");
        }
        foreach (float span in new[]{2f,10f,overview})
        {
            Look(span==2 ? unit.Cell : center,span);
            var times = new double[120];
            ulong last = Time.GetTicksUsec();
            for (int i=-20;i<times.Length;i++)
            {
                _Process(1d/60);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                ulong now = Time.GetTicksUsec();
                if (i>=0) times[i] = (now-last)/1000d;
                last = now;
            }
            Array.Sort(times);
            GD.Print($"La Boisselle {Player} {GetWindow().Size}, Zoom {span:F1} · " +
                $"Median {times[60]:F2} ms · P95 {times[113]:F2} ms");
            if (output!=null) await SaveFigures(output,$"LaBoisselle-{Player}-{span:0.#}");
        }
    }

    internal async Task CheckDetour(Action<Vector2> order)
    {
        var crater = Location.Landmark!;
        var target = crater.Center with { X=crater.Center.X+(Player==Side.Blue ? 6 : -6) };
        var unit = view.Own.Where(p=>p.Kind==Kind.Infantry).MinBy(p=>p.Cell.Distance(crater.Center))!;
        session.Select([unit.Id],false);
        var occupied = view.Own.Concat(view.Contacts).OccupiedCells();
        var expected = view.Board.Route(unit.Cell,target,occupied,view.Breaches);
        foreach (var position in new[]{Screen(target),MiniPoint(target)})
        {
            session.Order([unit.Id],OrderKind.Stop);
            if (session.View.Own.Single(p=>p.Id==unit.Id).Target!=null)
                throw new Exception("Vorheriges Bewegungsziel noch aktiv");
            routes.Clear();
            order(position);
            hud.QueueRedraw();
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            if (session.View.Own.Single(p=>p.Id==unit.Id).Target!=target || expected==null ||
                !routes.TryGetValue((unit.Cell,target,0),out var path) || !path.SequenceEqual(expected) ||
                path.Any(crater.Basin) || !path.Any(crater.Contains))
                throw new Exception($"Wegvorschau {Player} von {unit.Cell} nach {target} bei {position}");
        }
        GD.Print($"FELDWAHL UND WEG OK · {Player}");
    }
}
