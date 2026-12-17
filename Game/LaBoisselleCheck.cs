using Godot;
using Redoubt;
using System;
using System.Linq;
using System.Threading.Tasks;
using Side = Redoubt.Side;

public partial class Lobby
{
    private async Task CheckPracticeMaps()
    {
        try
        {
            await CheckStartSize();
            if (OS.GetCmdlineUserArgs().Contains("--macbook")) await TestWindow(true);
            var args = OS.GetCmdlineUserArgs();
            if (args.Contains("--klein")) await TestWindow();
            string? output = args.FirstOrDefault(a=>a.StartsWith("--aufnahme="))?.Split('=',2)[1];
            void Pick(Button b) => Click(b.GetGlobalRect().GetCenter());
            int[] indices = args.Contains("--uebungskarten") ? [3,4] : [2];
            foreach (int index in indices)
            foreach (var player in Enum.GetValues<Side>())
            {
                Pick(exercise);
                Pick(places[index]);
                var expected = Somme.PracticeMaps[index];
                string file = expected.Name.Replace(" ","");
                Pick(sides[(int)player]);
                await Frame();
                if (Map!=expected || start.Disabled || !places[index].Visible)
                    throw new Exception("Karte fehlt in der freien Übung");
                Pick(practiceModes[1]);
                await Frame();
                if (!book || places[index].Visible) throw new Exception("Kartenwahl im Übungsheft");
                Pick(practiceModes[0]);
                await Frame();
                if (book || Map!=expected) throw new Exception("Kartenwahl verloren");
                await Capture(index==2 ? $"Menü-{player}" : $"{file}-Menü-{player}");
                Pick(start);
                await Frame();
                var active = game ?? throw new Exception("Freie Übung fehlt");
                active.SetProcess(false);
                Press(Key.Enter);
                if (active.Player!=player || active.Current.Match.Paused || !active.Practice)
                    throw new Exception("Falscher Übungsstart");
                await active.CheckPracticeTerrain(output,file);
                await active.CheckDetour(p=>Click(p,MouseButton.Right));
                await Capture(index==2 ? $"Weg-{player}" : $"{file}-Weg-{player}");
                Press(Key.F3);
                if (active.Player==player) throw new Exception("Seitenwechsel fehlt");
                Press(Key.Escape);
                await Frame();
                Click(active.DialogButton("Zur Auswahl"));
                await Frame();
                Pick(modes[(int)player]);
                if (game!=null || places[index].Visible || Map==expected || start.Disabled)
                    throw new Exception("Übungskarte im regulären Spiel");
            }
            GD.Print(indices.Length==1 ? "LA BOISSELLE OK" : "ÜBUNGSKARTEN OK");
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
    internal async Task CheckPracticeTerrain(string? output,string file)
    {
        if (Player==Side.Blue) CheckWorkshop();
        bool wood = Location==Somme.Longueval;
        var center = Location.Landmark?.Center ?? (wood ? new Cell(44,17) : new Cell(19,19));
        var unit = view.Own.Where(p=>p.Kind==Kind.Infantry).MinBy(p=>p.Cell.Distance(center))!;
        if (view.Own.Length!=40 || view.Platoons.Length!=3) throw new Exception("Unvollständige Belegung");

        void Look(Cell at, float span)
        {
            camera.Size = span;
            focus = new(at.X,0,at.Y);
            Aim();
            if (Location.Landmark!=null) landscape.CheckRim(span);
            troops.Update(view,false,0,span);
            hud.QueueRedraw();
        }

        if (output!=null && Player==Side.Blue)
        {
            hud.Hide();
            Look(wood ? new(45,12) : center with { Y=center.Y-2 },wood ? 20 : 17);
            await SavePreview(output,file);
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
            await SaveFigures(output,Location.Landmark!=null ? $"Kreide-{Player}" : $"{file}-Rand-{Player}");
            Look(wood ? new(33,14) : Location==Somme.Serre ? new(17,12) : new(44,4),7);
            await SaveFigures(output,Location.Landmark!=null ? $"Ortsrand-{Player}" : $"{file}-Detail-{Player}");
        }
        foreach (float span in new[]{2f,10f,overview})
        {
            Look(span==2 || span==10 && Location.HasTracks ? unit.Cell : center,span);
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
            GD.Print($"{Location.Name} {Player} {GetWindow().Size}, Zoom {span:F1}, sichtbar {view.Own.Count(p=>OnMap(Marker(p)))}/{view.Own.Length} · " +
                $"Median {times[60]:F2} ms · P95 {times[113]:F2} ms");
            if (output!=null) await SaveFigures(output,$"{file}-{Player}-{span:0.#}");
        }
    }

    internal async Task CheckDetour(Action<Vector2> order)
    {
        var crater = Location.Landmark;
        var target = crater==null ? new Cell(38,18) :
            crater.Center with { X=crater.Center.X+(Player==Side.Blue ? 6 : -6) };
        var unit = view.Own.Where(p=>p.Kind==Kind.Infantry).MinBy(p=>p.Cell.Distance(crater?.Center ?? target))!;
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
                crater!=null && (path.Any(crater.Basin) || !path.Any(crater.Contains)))
                throw new Exception($"Wegvorschau {Player} von {unit.Cell} nach {target} bei {position}");
        }
        GD.Print($"FELDWAHL UND WEG OK · {Player}");
    }
}
