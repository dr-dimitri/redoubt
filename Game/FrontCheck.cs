using Godot;
using Redoubt;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

public partial class Main
{
    // Throughput under load. Both sides recruit through the regular economy
    // before leaving their lines, so that contact involves a large force.
    private async Task MeasureFront(string? output)
    {
        SetProcess(false);
        var battle = session.Match;
        battle.Paused = false;
        var sides = new[] { Player, Player.Other() };
        foreach (var side in sides)
        {
            var home = Location.Base(side);
            var snapshot = battle.Observe(side);
            var site = snapshot.Board.Cells().Where(c=>Battle.PlacementError(snapshot,Kind.Barracks,c)==null)
                .MinBy(c=>c.Distance(home with { Y=home.Y+2 }));
            if (battle.Build(side,Kind.Barracks,site) is string failure)
                throw new Exception(failure);
        }
        for (int i=0; i<Kind.Barracks.Info().BuildTicks; i++)
            battle.Advance();
        foreach (var side in sides)
        {
            var school = battle.Observe(side).Own.Single(p=>p.Kind==Kind.Barracks);
            for (int batch=0; batch<4; batch++)
                if (battle.Train(side,school.Id,batch==1 ? Kind.Sniper : Kind.Infantry,5) is string error)
                    throw new Exception(error);
        }
        for (int i=0; i<300*Battle.TicksPerSecond && !battle.Finished; i++)
        {
            battle.Advance();
            if (i%Battle.TicksPerSecond==0 && sides.All(s=>battle.Observe(s).Training.Count==0))
                break;
        }
        int force = sides.Sum(s=>battle.Observe(s).Own.Count(p=>p.Kind.GroundTroop()));
        if (force!=46 || battle.Finished)
            throw new Exception($"Belastungsprobe mit {force} statt 46 Trupps");
        battle.SetAutonomy(Player,Autonomy.Independent);
        view = session.View;
        troops.Reset();
        troops.Update(view,false,0,camera.Size);
        // Advance the regular session up to the first contested trench.
        for (int i=0; i<60*Battle.TicksPerSecond && !view.Captures.Any(c=>c.Contested); i++)
            _Process(Session.StepSeconds);
        int zone = Enumerable.Range(0,view.Control.Length)
            .OrderByDescending(i=>view.Captures[i].Contested)
            .ThenByDescending(i=>view.Own.Concat(view.Contacts).Count(p=>p.Cell.Within(Location.Zones[i].Cell,6)))
            .First();
        camera.Size = 10;
        Center(Location.Zones[zone].Cell);
        briefing = false;
        hud.QueueRedraw();
        if (output!=null && OS.GetCmdlineUserArgs().Contains("--grabenfilm"))
        {
            // Write the same encounter at 30 Hz without counting disk I/O
            // towards the benchmark or advancing the game during a save.
            string folder = $"{output}/Front";
            System.IO.Directory.CreateDirectory(folder);
            hud.Hide();
            for (int frame=0; frame<240; frame++)
            {
                float t = Mathf.SmoothStep(0,239,frame);
                yaw = Mathf.Lerp(-.47f,.09f,t);
                camera.Size = Mathf.Lerp(7.5f,4.5f,t);
                Aim();
                _Process(1d/30);
                await SaveFilmFrame($"{folder}/Front-{frame:D4}.jpg");
            }
            GD.Print($"FRONTFILM OK {Location.Name}");
            return;
        }
        SetProcess(true);
        // Exclude the initial camera jump and all PNG writes from the sample.
        for (int i=0; i<45; i++)
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        if (output!=null)
        {
            await SaveFigures(output,$"{Location.Name}-Front");
            for (int i=0; i<10; i++)
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        }
        var frames = new double[480];
        var steps = new List<double>();
        int start = view.Tick, tick = start;
        int visible = 0;
        ulong previous = Time.GetTicksUsec();
        for (int i=0; i<frames.Length; i++)
        {
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            ulong now = Time.GetTicksUsec();
            frames[i] = (now-previous)/1000.0;
            previous = now;
            if (tick==view.Tick) continue;
            steps.Add(frames[i]);
            tick = view.Tick;
            visible = Math.Max(visible,view.Own.Concat(view.Contacts).Count(p=>p.Kind.GroundTroop() && OnMap(Marker(p))));
        }
        if (steps.Count==0 || visible==0 || view.Finished)
            throw new Exception("Belastungsprobe ohne laufendes Gefecht");
        Array.Sort(frames);
        steps.Sort();
        GD.Print($"FRONT {Location.Name} {GetWindow().Size}, Graben {Letter(zone)}, {force} Trupps zu Beginn, " +
            $"bis {visible} im Bild, {tick-start} Schritte, Median {frames[240]:F2} ms, P95 {frames[455]:F2} ms, " +
            $"P99 {frames[475]:F2} ms, P95 bei Simulationsschritt {steps[(steps.Count-1)*95/100]:F2} ms");
        if (output==null) return;
        hud.Hide();
        camera.Size = 5;
        Aim();
        await SaveFigures(output,$"{Location.Name}-Front-Nah");
    }
}
