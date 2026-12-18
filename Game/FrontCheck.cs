using Godot;
using Redoubt;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

public partial class Main
{
    private CanvasProbe? canvasProbe;

    // Darwin sys/resource.h, rusage_info_v6. The system can reduce the
    // CPU clock between frames, so count work alongside process time.
    [StructLayout(LayoutKind.Explicit, Size=464)]
    private struct CpuUsage
    {
        [FieldOffset(248)] public ulong Instructions;
        [FieldOffset(256)] public ulong Cycles;
        [FieldOffset(336)] public ulong EnergyNj;

        [DllImport("libSystem.B.dylib")]
        private static extern int proc_pid_rusage(int pid, int flavor, out CpuUsage usage);

        internal static CpuUsage Read() => OperatingSystem.IsMacOS() &&
            proc_pid_rusage(System.Environment.ProcessId,6,out var result)==0 ? result : default;
    }

    private sealed class CanvasProbe(string mode)
    {
        // Darwin CLOCK_THREAD_CPUTIME_ID. Do not count waits for Metal as CPU work.
        [DllImport("libSystem.B.dylib")]
        private static extern ulong clock_gettime_nsec_np(int id);
        private static ulong ThreadTime => clock_gettime_nsec_np(16);
        private readonly int thread = System.Environment.CurrentManagedThreadId;
        private readonly ulong start = ThreadTime;
        private ulong drawing;
        private int callbacks, canvasCalls, worldCalls;
        internal bool Frozen => mode is "statisch" or "leer";

        internal void Draw(Action draw)
        {
            ulong before = ThreadTime;
            draw();
            drawing += ThreadTime-before;
            callbacks++;
        }

        internal void Sample(Rid viewport)
        {
            if (thread!=System.Environment.CurrentManagedThreadId)
                throw new Exception("Threadwechsel in der Canvas-Messung");
            int Calls(RenderingServer.ViewportRenderInfoType type) =>
                RenderingServer.ViewportGetRenderInfo(viewport,type,RenderingServer.ViewportRenderInfo.DrawCallsInFrame);
            canvasCalls += Calls(RenderingServer.ViewportRenderInfoType.Canvas);
            worldCalls += Calls(RenderingServer.ViewportRenderInfoType.Visible);
        }

        internal object Result(int images)
        {
            double mainCpu = (ThreadTime-start)/(images*1e6);
            if (mainCpu<=0 || worldCalls<=0 || (mode=="leer")!=(canvasCalls==0) || Frozen!=(callbacks==0))
                throw new Exception($"Ungültige Canvas-Messung {mode}, {canvasCalls} Zeichenaufrufe, {callbacks} Rückrufe");
            return new { mode, callbacks, mainCpu, drawCpu=drawing/(images*1e6),
                canvasCalls=canvasCalls/(double)images, worldCalls=worldCalls/(double)images };
        }
    }

    // Sample only the managed draw callbacks in a separate diagnostic run.
    private Dictionary<CanvasItem,(int Count, long Bytes)>? hudSamples;

    private void CheckHud(int frames, int steps, int meshes)
    {
        var samples = hudSamples!;
        hudSamples = null;
        (string Name, CanvasItem Layer)[] layers = [
            ("Aufteilung und Sichttextur",hud), ("Stellungen",sites), ("Trupps",markers),
            ("Ziele",objectives), ("Effekte",effects), ("Kopf",header), ("Gruppen",groups),
            ("Befehle",orders), ("Minikartengrund",miniBase), ("Minikartenzeichen",miniMarkers),
            ("Hinweise",deck), ("Baukarten",cards), ("Dialoge",dialogs)
        ];
        foreach (var (name,layer) in layers)
        {
            var (count,bytes) = samples.GetValueOrDefault(layer);
            GD.Print($"HUD {name} · {count} Aufrufe · {bytes} B in {frames} Bildern");
        }
        GD.Print($"HUD Sichtnetz · {meshes} Neuzeichnungen");
        int Count(CanvasItem layer) => samples.GetValueOrDefault(layer).Count;
        if (Count(miniBase)!=0 || meshes!=0 || Count(header)==0 || Count(header)>steps ||
            Count(groups)==0 || Count(groups)>steps || Count(orders)>steps || Count(cards)>steps ||
            Count(markers)<=steps || Count(effects)<=steps)
            throw new Exception("Unerwartete Neuzeichnungen im Fronttest");
    }

    // Throughput under load. Both sides recruit through the regular economy
    // before leaving their lines, so that contact involves a large force.
    private async Task<string> MeasureFront(string? output, Action checkOutput)
    {
        SetProcess(false);
        var battle = session.Match;
        battle.Paused = false;
        var sides = new[] { Player, Player.Other() };
        bool platoons = OS.GetCmdlineUserArgs().Contains("--zuege");
        int zone,force;
        if (Exercise?.Start.Id==LessonBook.Mass)
        {
            zone=1;
            platoons=!Exercise.Start.Unbound;
            force=view.Own.Count(p=>p.Kind.GroundTroop());
            if (platoons)
                foreach (var group in view.Platoons)
                    if (battle.DirectPlatoon(Player,group.Number,Mission.Capture,zone:zone) is string failure)
                        throw new Exception(failure);
            view=session.View;
        }
        else
        {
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
                void Train(Kind kind,int count)
                {
                    if (battle.Train(side,school.Id,kind,count) is string error)
                        throw new Exception(error);
                }
                if (platoons)
                {
                    Train(Kind.Officer,1);
                    Train(Kind.Medic,1);
                }
                Train(Kind.Infantry,platoons ? 3 : 5);
                Train(Kind.Sniper,5);
                Train(Kind.Infantry,10);
            }
            for (int i=0; i<300*Battle.TicksPerSecond && !battle.Finished; i++)
            {
                battle.Advance();
                if (i%Battle.TicksPerSecond==0 && sides.All(s=>battle.Observe(s).Training.Count==0))
                    break;
            }
            force = sides.Sum(s=>battle.Observe(s).Own.Count(p=>p.Kind.GroundTroop()));
            if (force!=46 || battle.Finished)
                throw new Exception($"Belastungsprobe mit {force} statt 46 Trupps");
            if (platoons)
                foreach (var side in sides)
                {
                    var own = battle.Observe(side).Own;
                    var officer = own.Single(p=>p.Kind==Kind.Officer);
                    var recruits = own.Where(p=>p.Kind.GroundTroop() && p.Id!=officer.Id)
                        .OrderBy(p=>p.Kind!=Kind.Medic).ThenBy(p=>p.Cell.Distance(officer.Cell))
                        .Take(Platoon.Limit).Select(p=>p.Id).Prepend(officer.Id);
                    var error = battle.Enlist(side,recruits) ?? battle.DirectPlatoon(side,1,Mission.Capture,zone:1);
                    if (error!=null) throw new Exception(error);
                }
            battle.SetAutonomy(Player,Autonomy.Independent);
            view = session.View;
            troops.Reset();
            troops.Update(view,false,0,camera.Size);
            // Advance the regular session up to the first contested trench.
            for (int i=0; i<60*Battle.TicksPerSecond && !view.Captures.Any(c=>c.Contested); i++)
                _Process(Session.StepSeconds);
            if (!view.Captures.Any(c=>c.Contested))
                throw new Exception("Kein umkämpfter Graben in der Frontmessung");
            zone = Enumerable.Range(0,view.Control.Length)
                .OrderByDescending(i=>view.Captures[i].Contested)
                .ThenByDescending(i=>view.Own.Concat(view.Contacts).Count(p=>p.Cell.Within(Location.Zones[i].Cell,6)))
                .First();
        }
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
            return $"FRONTFILM OK {Location.Name}";
        }
        var args = OS.GetCmdlineUserArgs();
        bool fixedClock = args.Contains("--vergleich");
        bool pan = args.Contains("--kamerafahrt");
        bool checkHud = args.Contains("--hudtest");
        var options = args.Where(a=>a is "--scissor" or "--kompakt-ao" or "--join-outlines").ToArray();
        if ((options.Length>0 || args.Contains("--canvas-profile")) &&
            !ClassDB.ClassHasMethod("RenderSceneBuffersRD",FrameOptions.Request))
            throw new ArgumentException("Renderer-Versuche benötigen den Godot-Fork");
        string? probe = args.FirstOrDefault(a=>a.StartsWith("--canvas="))?.Split('=',2)[1];
        if (probe!=null && (!fixedClock || checkHud || probe is not ("normal" or "neu" or "statisch" or "leer")))
            throw new ArgumentException("--canvas=normal|neu|statisch|leer benötigt --vergleich ohne --hudtest");
        if ((pan || checkHud) && !fixedClock)
            throw new ArgumentException("Kamerafahrt und HUD-Test benötigen --vergleich");
        string omit = args.FirstOrDefault(a=>a.StartsWith("--ohne="))?.Split('=',2)[1] ?? "nichts";
        OmitEffect(omit);
        var viewport = GetViewport().GetViewportRid();
        var field = fieldViewport?.GetViewportRid() ?? default;
        RenderingServer.ViewportSetMeasureRenderTime(viewport,true);
        if (field.IsValid) RenderingServer.ViewportSetMeasureRenderTime(field,true);
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        SetProcessUnhandledInput(false);
        SetProcess(!fixedClock);
        var pose = camera.Transform;
        var startFocus = focus;
        // Keep the 55-frame lead-in identical at 60 Hz. Compare the same
        // eight seconds of play even when the frame budgets differ.
        bool timed = args.Contains("--spielrate");
        int rate = timed ? Engine.MaxFps : 60;
        if (timed && (!fixedClock || rate is not (30 or 40 or 60)))
            throw new ArgumentException("--spielrate benötigt --vergleich und --max-fps 30, 40 oder 60");
        async Task DrawFrame(int hz=60)
        {
            if (fixedClock) _Process(1d/hz);
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            checkOutput();
            if ((!pan && camera.Transform!=pose) || camera.Size!=10)
                throw new Exception("Kamera während der Frontmessung verschoben");
        }
        for (int i=0; i<45; i++)
            await DrawFrame();
        if (output!=null)
            await SaveFigures(output,$"{Location.Name}-Front");
        for (int i=0; i<10; i++)
            await DrawFrame();
        var frames = new double[8*rate];
        var steps = new List<double>();
        int start = view.Tick, tick = start;
        int visible = 0;
        int calls=Policy.Evaluations, dispatches=Policy.Dispatches;
        double evaluation=Policy.EvaluationMs, metal=Policy.GpuMs;
        int active=sides.Sum(s=>battle.Observe(s).Own.Count(p=>p.Kind.GroundTroop()));
        double gpu = 0, renderCpu = 0;
        double fieldGpu = 0, fieldCpu = 0;
        Rect2I crop = fieldRect;
        int meshes = 0;
        if (checkHud)
        {
            hudSamples = new(13);
            fogLayer.Draw += () => meshes++;
        }
        if (probe!=null)
        {
            // Keep the ground material and the 3D scene unchanged even with
            // empty lists. Hide the children, never the HUD root.
            if (probe=="leer")
                foreach (var child in hud.GetChildren().OfType<CanvasItem>()) child.Hide();
            GD.Print($"CANVAS_START {Engine.GetFramesDrawn()}");
            canvasProbe = new(probe);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        var usage = CpuUsage.Read();
        var before = process.TotalProcessorTime;
        ulong previous = Time.GetTicksUsec();
        for (int i=0; i<frames.Length; i++)
        {
            if (pan)
            {
                // Two complete passes, without changing the combat clock.
                focus = startFocus + Vector3.Right * (2*Mathf.Sin(Mathf.Tau*(i+1)/(frames.Length/2)));
                Aim();
            }
            if (probe=="neu")
            {
                hud.QueueRedraw();
                objectives.QueueRedraw();
                orders.QueueRedraw();
                miniBase.QueueRedraw();
                cards.QueueRedraw();
            }
            await DrawFrame(rate);
            ulong now = Time.GetTicksUsec();
            frames[i] = (now-previous)/1000.0;
            previous = now;
            gpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewport);
            renderCpu += RenderingServer.ViewportGetMeasuredRenderTimeCpu(viewport);
            if (fieldRect!=crop) throw new Exception("3D-Ausschnitt während der Messung geändert");
            if (crop.HasArea())
            {
                fieldGpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(field);
                fieldCpu += RenderingServer.ViewportGetMeasuredRenderTimeCpu(field);
            }
            canvasProbe?.Sample(viewport);
            if (tick==view.Tick) continue;
            steps.Add(frames[i]);
            tick = view.Tick;
            visible = Math.Max(visible,view.Own.Concat(view.Contacts).Count(p=>p.Kind.GroundTroop() && OnMap(Marker(p))));
        }
        double cpu = (process.TotalProcessorTime-before).TotalMilliseconds/frames.Length;
        var end = CpuUsage.Read();
        long bytes = (GC.GetAllocatedBytesForCurrentThread()-allocated)/frames.Length;
        double seconds = frames.Sum()/1000;
        double? PerSecond(ulong first, ulong last) =>
            first>0 && last>first ? (last-first)/(seconds*1e6) : null;
        var canvasResult = canvasProbe?.Result(frames.Length);
        canvasProbe = null;
        // Godot measures child viewports separately, before the window.
        fieldGpu /= frames.Length;
        fieldCpu /= frames.Length;
        gpu = gpu/frames.Length + fieldGpu;
        renderCpu = renderCpu/frames.Length + fieldCpu;
        RenderingServer.ViewportSetMeasureRenderTime(viewport,false);
        if (field.IsValid) RenderingServer.ViewportSetMeasureRenderTime(field,false);
        if (crop.HasArea() && (fieldGpu<=0 || fieldCpu<=0 || gpu<=fieldGpu || !GetWindow().Disable3D))
            throw new Exception("Unvollständige Messung von Spielfeld und Fenster");
        if (steps.Count==0 || visible==0 || view.Finished)
            throw new Exception("Belastungsprobe ohne laufendes Gefecht");
        if (fixedClock && (tick-start!=8*Battle.TicksPerSecond || steps.Count!=tick-start))
            throw new Exception($"Simulationstakt weicht ab. {tick-start} Schritte in {steps.Count} Bildern");
        if (checkHud) CheckHud(frames.Length,steps.Count,meshes);
        if (gpu<=0 || renderCpu<=0 || cpu<=0)
            throw new Exception($"Unvollständige Zeitmessung CPU {cpu}, Rendering {renderCpu}, GPU {gpu}");
        calls=Policy.Evaluations-calls;
        dispatches=Policy.Dispatches-dispatches;
        evaluation=Policy.EvaluationMs-evaluation;
        metal=Policy.GpuMs-metal;
        if (Policy.Enabled && (Policy.Reason!="" || Policy.Preference==Redoubt.Inference.Device.Gpu &&
            calls>0 && (dispatches!=calls || metal<=0)))
            throw new Exception($"Gerätetest fehlgeschlagen · {Policy.Status} · {metal} ms");
        process.Refresh();
        Array.Sort(frames);
        steps.Sort();
        double median = (frames[frames.Length/2-1]+frames[frames.Length/2])/2;
        double p95 = frames[(int)Math.Ceiling(frames.Length*.95)-1];
        double p99 = frames[(int)Math.Ceiling(frames.Length*.99)-1];
        double step95 = steps[(int)Math.Ceiling(steps.Count*.95)-1];
        string variant = omit=="nichts" ? "vollständig" : $"ohne {omit}";
        if (pan) variant += ", Kamerafahrt";
        if (platoons) variant += ", mit Zügen";
        string report = $"FRONT {Location.Name} {GetWindow().Size}, Graben {Letter(zone)}, {force} Trupps zu Beginn, " +
            $"bis {visible} im Bild, {tick-start} Schritte, Median {median:F2} ms, P95 {p95:F2} ms, " +
            $"P99 {p99:F2} ms, P95 bei Simulationsschritt {step95:F2} ms, " +
            $"CPU {cpu:F2} ms, Renderer {renderCpu:F2} ms, GPU {gpu:F2} ms, {variant}";
        string data = System.Text.Json.JsonSerializer.Serialize(new
        {
            map = Location.Name, width = GetWindow().Size.X, height = GetWindow().Size.Y,
            zone = Letter(zone), force, platoons, visible, zoom = camera.Size, start, tick, fixedClock, omit,
            active, calls, dispatches, evaluation, metal, Policy.LoadMs, Policy.ReferenceOnly,
            Policy.Version, Policy.Actual, rssMiB=process.WorkingSet64/1048576d,
            images = frames.Length, fps = 1000 / frames.Average(), pan, bytes, options, canvas = canvasResult,
            median, p95, p99, step95, cpu, renderCpu, gpu,
            mInstructionsPerSec = PerSecond(usage.Instructions,end.Instructions),
            mCyclesPerSec = PerSecond(usage.Cycles,end.Cycles),
            energyMjPerSec = PerSecond(usage.EnergyNj,end.EnergyNj),
            fieldX=crop.Position.X, fieldY=crop.Position.Y, fieldWidth=crop.Size.X, fieldHeight=crop.Size.Y, fieldGpu, fieldCpu
        });
        if (args.Contains("--feldtest"))
        {
            SetProcess(false);
            await CheckFieldViewport(output);
        }
        else if (output!=null)
        {
            SetProcess(false);
            if (args.Contains("--bildtest"))
                await CheckFrameOptions(output,args.Contains("--kompakt-ao"));
            hud.Hide();
            camera.Size = 5;
            Aim();
            troops.Update(view,false,0,camera.Size);
            await SaveFigures(output,$"{Location.Name}-Front-Nah");
        }
        return $"{report}\nFRONTDATEN {data}";
    }

    // Change exactly one pass in a fresh benchmark process. Keep the
    // terrain mesh, depth buffer and shadows for the material comparison.
    private void OmitEffect(string omit)
    {
        switch (omit)
        {
            case "nichts": break;
            case "vegetation": landscape.Vegetation.Hide(); break;
            case "boden":
                var plain = new StandardMaterial3D { CullMode = BaseMaterial3D.CullModeEnum.Disabled };
                foreach (var tile in landscape.Ground.GetChildren().OfType<MeshInstance3D>())
                    tile.MaterialOverride = plain;
                break;
            case "schatten": GetChildren().OfType<DirectionalLight3D>().Single().ShadowEnabled = false; break;
            case "ssao": GetChildren().OfType<WorldEnvironment>().Single().Environment.SsaoEnabled = false; break;
            case "aa":
                GetViewport().Msaa3D = Viewport.Msaa.Disabled;
                GetViewport().ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Disabled;
                break;
            default: throw new ArgumentException($"Unbekannte Messvariante --ohne={omit}");
        }
    }
}
