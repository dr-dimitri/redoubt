using Godot;
using Redoubt;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class Main
{
    private async Task SavePreview(string output, string file)
    {
        for (int i = 0; i < 3; i++)
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var frame = GetViewport().GetTexture().GetImage();
        var size = frame.GetSize();
        int height = size.X * 150 / 508;
        using var strip = frame.GetRegion(new Rect2I(0, (size.Y - height) / 2, size.X, height));
        if (strip.GetWidth() > 1524)
            strip.Resize(1524, 450, Image.Interpolation.Lanczos);
        if (strip.SavePng($"{output}/{file}.png") != Error.Ok)
            throw new Exception("Vorschaubild konnte nicht gespeichert werden");
    }

    internal async Task SaveFilmFrame(string file)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var frame = GetViewport().GetTexture().GetImage();
        if (frame.GetWidth() > 1920)
            frame.Resize(1920,1920*frame.GetHeight()/frame.GetWidth(),Image.Interpolation.Bilinear);
        if (frame.SaveJpg(file,.96f) != Error.Ok)
            throw new Exception("Filmaufnahme fehlgeschlagen");
    }

    private async Task SaveFigures(string output, string name)
    {
        for (int i = 0; i < 4; i++)
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var frame = GetViewport().GetTexture().GetImage();
        if (frame.SavePng($"{output}/{name}.png") != Error.Ok)
            throw new Exception("Modellansicht konnte nicht gespeichert werden");
    }

    // Display two copies of the live infantry mesh beside each other off the map.
    // The light, materials, animated pieces and faces are the ones used by the game.
    private async Task CaptureFigures(string output)
    {
        landscape.Detail(2);
        var stage = new Node3D { Position = new(-100, 0, 0) };
        AddChild(stage);
        var backdrop = new MeshInstance3D
        {
            Mesh = new PlaneMesh
            {
                Size = new(25, 25),
                Material = new StandardMaterial3D { AlbedoColor = new("a79f9d"), Roughness = 1 }
            }
        };
        stage.AddChild(backdrop);
        camera.Near = 1;
        camera.Far = 18;
        foreach (var side in new[] { Player, Player.Other() })
        {
            view = session.Match.Observe(side);
            troops.Reset();
            var soldier = view.Own.First(p => p.Kind == Kind.Infantry);
            var point = new Vector3(soldier.Cell.X, view.Ground(soldier.Cell) + .21f, soldier.Cell.Y);
            camera.Size = .68f;
            camera.Position = point + new Vector3(side == Redoubt.Side.Blue ? 6.15f : -6.15f, 2.25f, 3.45f);
            camera.LookAt(point);
            troops.Update(view, false, 0, camera.Size);
            var title = side == Redoubt.Side.Blue ? "Khaki" : "Feldgrau";
            await SaveFigures(output, title);

            var pair = new Node3D();
            stage.AddChild(pair);
            var source = troops.InspectionModel(soldier.Id);
            for (int i = 0; i < 2; i++)
            {
                var figure = (MeshInstance3D)source.Duplicate();
                pair.AddChild(figure);
                figure.Position = new(i == 0 ? -.31f : .31f, 0, 0);
                figure.Rotation = new(0, i == 0 ? 2.63f : -.67f, 0);
                figure.Scale = Vector3.One * (i == 0 ? 1 : .86f);
                figure.SetInstanceShaderParameter("portrait", side == Redoubt.Side.Blue ? 0f : 2f);
                figure.SetInstanceShaderParameter("posture", source.GetInstanceShaderParameter("posture"));
            }
            camera.Size = .88f;
            camera.Position = stage.Position + new Vector3(0, 1.77f, 8);
            camera.LookAt(stage.Position + Vector3.Up * .37f);
            await SaveFigures(output, title + "-Modell");
            pair.QueueFree();

            var poses = new Node3D();
            stage.AddChild(poses);
            int index = 0;
            foreach (var posture in new[] { Posture.Stand, Posture.Kneel, Posture.Prone })
            {
                var demo = soldier with { Preference = posture, LastAttack = view.Tick };
                var frame = view with { Own = [demo] };
                for (int step = 0; step < 36; step++)
                    troops.Update(frame, true, 1f / 60, camera.Size);
                var figure = (MeshInstance3D)source.Duplicate();
                poses.AddChild(figure);
                figure.Position = new(index == 1 ? -.116f : -.65f + index * .66f, source.Position.Y / source.Scale.Y, index * .24f);
                figure.Rotation = new(0, index == 0 ? 2.45f : index == 1 ? -2.37f : -1.93f, 0);
                figure.Scale = Vector3.One;
                foreach (string key in new[] { "portrait", "posture", "motion" })
                    figure.SetInstanceShaderParameter(key, source.GetInstanceShaderParameter(key));
                index++;
            }
            camera.Size = 1.47f;
            camera.Position = stage.Position + new Vector3(.19f, 2.86f, 8);
            camera.LookAt(stage.Position + new Vector3(.09f, .31f, .22f));
            await SaveFigures(output, title + "-Haltungen");
            poses.QueueFree();
        }
        stage.QueueFree();

        view = session.View;
        var unit = view.Own.First(p => p.Kind == Kind.Infantry);
        foreach (bool crater in new[] { true, false })
        {
            var cell = crater ? Location.Board.Cells().First(c => Location.Crater(c) && c.Y > 8) :
                Location.Board.Trenches.First(c => c.Y > 8 && Location.Board.Ladders.Contains(c));
            view = view with { Own = [unit with { Cell = cell }], Contacts = [] };
            troops.Reset();
            camera.Size = 1.83f;
            var target = new Vector3(cell.X, view.Ground(cell) + .21f, cell.Y);
            camera.Position = target + new Vector3(3.35f, 6, 3.7f);
            camera.LookAt(target);
            for (int step = 0; step < 36; step++)
                troops.Update(view, true, 1f / 60, camera.Size);
            await SaveFigures(output, crater ? "Granattrichter" : "Grabendeckung");
        }
        view = session.View;
        troops.Reset();
        troops.Update(view, false, 0, 10);
        fogView = null;
    }

    // Deterministic animation reel. Feed scripted snapshots to the regular renderer,
    // keeping animation time independent of the speed of saving frames.
    private async Task CaptureMotion(string output)
    {
        SetProcess(false);
        camera.Near = 1;
        camera.Far = 18;
        hud.Hide();
        for (int i = 0; i < 360; i++)
        {
            bool trench = i >= 246;
            if (i is 0 or 246)
            {
                view = session.Match.Observe(trench ? Player.Other() : Player);
                troops.Reset();
            }
            int tick = i * Battle.TicksPerSecond / 30;
            int x = i switch
            {
                < 12 => 18, < 35 => 19, < 148 => 20, < 201 => 21, < 246 => 22, < 258 => 16, _ => 15
            };
            var preference = i switch
            {
                >= 60 and < 93 => Posture.Kneel,
                >= 93 and < 129 => Posture.Prone,
                _ => Posture.Auto
            };
            var cell = new Cell(x, trench ? 11 : 10);
            var unit = view.Own.First(p => p.Kind == Kind.Infantry) with
            {
                Cell = cell, Preference = preference, LastAttack = i switch
                {
                    >= 67 and < 102 => 9, >= 102 and < 129 => 14,
                    >= 302 => 40, _ => -100
                }
            };
            view = view with { Own = [unit], Contacts = [], Tick = tick };
            troops.Update(view, true, 1f / 30, 1);
            float overhead = trench ? 1 : Mathf.SmoothStep(126, 175, i);
            var center = troops.Position(unit, view) + Vector3.Up * .186f;
            camera.Size = Mathf.Lerp(.79f, 1.63f, overhead);
            camera.Position = center + new Vector3(trench ? -2.35f : 3.64f, 2.67f + overhead * 5, 6);
            camera.LookAt(center);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var frame = GetViewport().GetTexture().GetImage();
            if (frame.SaveJpg($"{output}/Bewegung-{i:D3}.jpg", .96f) != Error.Ok)
                throw new Exception($"Animationsbild {i} konnte nicht gespeichert werden");
        }
        GD.Print("BEWEGUNG OK");
    }

    private void CheckBadges()
    {
        using var image = badgeAtlas.GetImage();
        foreach (var kind in Enum.GetValues<Kind>())
        {
            if (!kind.Mobile() && kind!=Kind.Balloon) continue;
            for (int row=0; row<2; row++)
            {
                bool colored = false;
                for (int y=0; y<BadgePixels; y++)
                for (int x=0; x<BadgePixels; x++)
                {
                    var pixel = image.GetPixel((int)kind*BadgePixels+x,row*BadgePixels+y);
                    if ((x==0 || y==0 || x==BadgePixels-1 || y==BadgePixels-1) && pixel.A!=0)
                        throw new Exception($"Kein Filterrand am Symbol {kind}");
                    if (row==0 ? pixel.B-pixel.R>.2f : pixel.R-pixel.B>.2f) colored = true;
                }
                if (!colored) throw new Exception($"Truppsymbol {kind}, Reihe {row} fehlt");
            }
        }
        GD.Print("TRUPPSYMBOLE OK");
    }

    private static void CheckFigures()
    {
        var shapes = new FigureMesh();
        foreach (var side in Enum.GetValues<Redoubt.Side>())
        foreach (var kind in Roster.Menu.Where(k => k.GroundTroop()).Concat(new[]{Kind.Medic,Kind.Officer}))
        for (int grade=0;grade<(kind==Kind.Officer ? 3 : 1);grade++)
        {
            int previous = 0;
            foreach (var level in Enum.GetValues<FigureMesh.Quality>())
            {
                int triangles = 0;
                foreach (var part in Enum.GetValues<FigureMesh.Part>())
                {
                    var mesh = shapes.Get(kind, side, level, part,grade);
                    var arrays = mesh.SurfaceGetArrays(0);
                    var positions = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                    var normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
                    var indices = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
                    var bounds = mesh.GetAabb();
                    if (positions.Length == 0 || normals.Length != positions.Length ||
                        positions.Any(v => !v.IsFinite()) || normals.Any(v => !v.IsFinite() || v.LengthSquared() < .9f) ||
                        indices.Length % 3 != 0 || indices.Any(i => i < 0 || i >= positions.Length) ||
                        part == FigureMesh.Part.Torso && (bounds.End.Y < .72f || bounds.End.Y > .78f))
                        throw new Exception($"Ungültige Geometrie {side} {kind} {level} {part}");
                    triangles += indices.Length / 3 * (part == FigureMesh.Part.Torso ? 1 : 2);
                }
                if (triangles <= previous)
                    throw new Exception($"Detailstufe ohne zusätzliche Geometrie {side} {kind} {level}");
                previous = triangles;
            }
        }
        GD.Print("FIGUREN OK");
    }

    // Measure real elapsed time (including frame pacing) and all process threads.
    // Include the field viewport as well as the window displaying its texture.
    internal static async Task MeasureIdlePhase(Window window, string phase, Main? game = null)
    {
        var playing = game?.session;
        var field = game?.fieldViewport?.GetViewportRid() ?? default;
        var viewport = window.GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
        if (field.IsValid) RenderingServer.ViewportSetMeasureRenderTime(field,true);
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        var tree = window.GetTree();
        await window.ToSignal(tree.CreateTimer(1), SceneTreeTimer.SignalName.Timeout);
        int frames = 0, tick = playing?.Match.Tick ?? 0;
        bool running = playing?.Match.Paused == false;
        bool focused = window.HasFocus();
        double gpu = 0;
        void LostFocus() => focused = false;
        void Drawn()
        {
            gpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewport);
            if (game?.fieldRect.HasArea()==true)
                gpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(field);
            frames++;
        }
        var cpu = process.TotalProcessorTime;
        ulong start = Time.GetTicksUsec();
        window.FocusExited += LostFocus;
        RenderingServer.FramePostDraw += Drawn;
        try
        {
            // Count presented frames independently of input and simulation updates.
            await window.ToSignal(tree.CreateTimer(5), SceneTreeTimer.SignalName.Timeout);
        }
        finally
        {
            window.FocusExited -= LostFocus;
            RenderingServer.FramePostDraw -= Drawn;
            RenderingServer.ViewportSetMeasureRenderTime(viewport, false);
            if (field.IsValid) RenderingServer.ViewportSetMeasureRenderTime(field,false);
        }
        double seconds = (Time.GetTicksUsec() - start) / 1e6;
        var used = process.TotalProcessorTime - cpu;
        int steps = (playing?.Match.Tick ?? 0) - tick;
        bool timed = running ? Math.Abs(steps - seconds * Battle.TicksPerSecond) <= 1 : steps == 0;
        if (!focused || frames == 0 || gpu <= 0 || !timed)
            throw new Exception($"Ungültige Messung {phase}, Fokus {focused}, " +
                $"{frames} Bilder, GPU {gpu:F2} ms, {steps} Schritte in {seconds:F2} s");
        GD.Print($"{phase} {frames/seconds:F1} FPS, CPU {used.TotalMilliseconds/seconds:F1} ms/s, " +
            $"GPU {gpu/seconds:F1} ms/s ({gpu/frames:F2} ms/Bild), {steps} Schritte in {seconds:F2} s");
    }

    private async Task MeasureIdle()
    {
        string mode = Practice ? "ÜBUNG" : "LEERLAUF";
        Resume();
        // The free exercise starts with platoons moving into formation.
        // Keep --uebung as a motion test, use both flags for a stationary force.
        if (Practice && OS.GetCmdlineUserArgs().Contains("--leerlauf"))
        {
            mode = "LEERLAUF Übung";
            foreach (var side in new[] { Player, Player.Other() })
            {
                var units = session.Match.Observe(side).Own.Where(p => p.Kind.GroundTroop());
                if (session.Match.Command(side, units.Select(p => p.Id), null) is string error)
                    throw new Exception(error);
            }
            view = session.View;
        }
        foreach (string phase in new[] { "Übersicht", "HQ", "Pause" })
        {
            if (phase == "HQ")
                Center(Location.Base(Player));
            if (phase == "Pause")
                Pause();
            var pose = camera.Transform;
            await MeasureIdlePhase(GetWindow(), $"{mode} {Location.Name} {GetWindow().Size} {phase} Zoom {camera.Size:F1}", this);
            if (camera.Transform != pose)
                throw new Exception("Kamera während der Leerlaufmessung verschoben");
        }
    }

    private void CheckTrails()
    {
        // A newly visible or lost contact must leave no trail in the fog.
        var cell = Location.Zones[0].Cell;
        var contact = view.Own.First(p=>p.Kind.GroundTroop()) with { Id = 12345, Side = Player.Other(), Cell = cell };
        var visible = view with { Tick=1, Contacts=[contact] };
        var shifted = view with { Tick=2, Contacts=[contact with { Cell=cell with { X=cell.X+1 } }] };
        var hidden = view with { Tick=2, Contacts=[] };
        landscape.Update(visible,view);
        landscape.Update(hidden,visible);
        landscape.Update(shifted with { Tick=3 },visible);
        if (landscape.HasTracks)
            throw new Exception("Spur bei unterbrochenem Sichtkontakt");
        landscape.Update(shifted,visible);
        if (!landscape.HasTracks)
            throw new Exception("Spur bei sichtbarer Bewegung fehlt");
        landscape.Update(view);
        if (landscape.HasTracks)
            throw new Exception("Spur nach Neustart");
        GD.Print("BODENSPUREN OK");
    }

    // Cross both tree/rim and grass transitions at a constant rate.
    // Readbacks are outside all timing runs.
    private async Task CheckGrassTransitions(string? output)
    {
        SetProcess(false);
        hud.Hide();
        foreach (float end in new[] { 3.8f, Landscape.NearGrassEnd, Landscape.FarGrassEnd })
        {
            var frames = new Image[17];
            try
            {
                for (int i=-8; i<=8; i++)
                {
                    camera.Size = end+.05f*i;
                    yaw = InitialYaw+.002f*i;
                    focus = end<Landscape.NearGrassEnd ? new(TreeSample.X+.025f*i,0,TreeSample.Y)
                        : new(32+.025f*i,0,15);
                    Aim();
                    troops.Update(view,false,0,camera.Size);
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    var frame = frames[i+8] = GetViewport().GetTexture().GetImage();
                    frame.Resize(960,960*frame.GetHeight()/frame.GetWidth(),Image.Interpolation.Lanczos);
                }
                var change = new double[frames.Length-1];
                for (int i=0; i<change.Length; i++)
                {
                    using var metrics = frames[i].ComputeImageMetrics(frames[i+1],false);
                    change[i] = metrics["root_mean_squared"].AsDouble();
                }
                if (!change.All(d=>double.IsFinite(d) && d>0))
                    throw new Exception("Fehlende Bilder in der Zoomfahrt");
                double crossing = change[7];
                Array.Sort(change);
                GD.Print($"ZOOMFAHRT {Location.Name} bei {end}, RMS am Wechsel {crossing:F4}, " +
                    $"Median {(change[7]+change[8])/2:F4}, Maximum {change[^1]:F4}");
                if (output!=null)
                    for (int i=0; i<3; i++)
                        if (frames[7+i].SaveJpg($"{output}/{Location.Name}-Zoom-{end}-{i}.jpg",.94f)!=Error.Ok)
                            throw new Exception("Zoomaufnahme fehlgeschlagen");
            }
            finally
            {
                foreach (var frame in frames) frame?.Dispose();
            }
        }
    }

    private async Task MeasureRendering()
    {
        try
        {
            // Check the physical render target after switching from the menu
            // canvas to the game. Logical control sizes are scaled separately.
            var window = GetWindow();
            var sizeAtStart = window.Size;
            var modeAtStart = window.Mode;
            bool idle = Practice || OS.GetCmdlineUserArgs().Contains("--leerlauf");
            for (int i = 0; i < (idle ? 4 : 92); i++)
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            void CheckOutput()
            {
                if (window.Size!=sizeAtStart || window.Mode!=modeAtStart)
                    throw new Exception($"Bildausgabe geändert. Erwartet {modeAtStart} {sizeAtStart}, " +
                        $"erhalten {window.Mode} {window.Size}");
            }
            void CheckFrame()
            {
                CheckOutput();
                // ViewportTexture.GetSize can include the canvas scale.
                // Read back a physical frame outside the timed interval.
                using var frame = window.GetTexture().GetImage();
                if (frame==null || frame.IsEmpty() || frame.GetSize()!=sizeAtStart)
                    throw new Exception($"Bildgröße {frame?.GetSize()} weicht von {sizeAtStart} ab");
                GD.Print($"BILDAUSGABE {window.Mode} {frame.GetSize()}");
            }
            CheckFrame();
            if (idle)
            {
                await MeasureIdle();
                CheckFrame();
                GetTree().Quit();
                return;
            }
            CheckBadges();
            CheckFigures();
            CheckModels();
            CheckBuildings();
            CheckWorkshop();
            CheckTrails();
            // Assemble a representative force via the same build rules, without AI orders.
            var match = session.Match;
            var output = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--aufnahme="))?.Split('=', 2)[1];
            if (OS.GetCmdlineUserArgs().Contains("--waffen"))
            {
                await CheckOrdnance(output);
                CheckFrame();
                GetTree().Quit();
                return;
            }
            if (OS.GetCmdlineUserArgs().Contains("--produktion"))
            {
                await CaptureProduction(output);
                CheckFrame();
                GetTree().Quit();
                return;
            }
            if (OS.GetCmdlineUserArgs().Contains("--effekte"))
            {
                await CheckEffects(output);
                CheckFrame();
                GetTree().Quit();
                return;
            }
            if (OS.GetCmdlineUserArgs().Contains("--werkstatt"))
            {
                await MeasureDetails(output,CheckOutput);
                CheckFrame();
                GetTree().Quit();
                return;
            }
            if (OS.GetCmdlineUserArgs().Contains("--zoomfahrt"))
            {
                await CheckGrassTransitions(output);
                GetTree().Quit();
                return;
            }
            if (OS.GetCmdlineUserArgs().Contains("--front"))
            {
                var report = await MeasureFront(output,CheckOutput);
                CheckFrame();
                GD.Print(report);
                GetTree().Quit();
                return;
            }
            CheckRelief();
            if (OS.GetCmdlineUserArgs().Contains("--ausstattung"))
            {
                await CheckWorks(output);
                CheckFrame();
                GetTree().Quit();
                return;
            }
            if (OS.GetCmdlineUserArgs().Contains("--landschaft"))
            {
                if (output!=null) await CaptureLandscape(output);
                CheckFrame();
                GetTree().Quit();
                return;
            }
            if (output!=null) await CaptureRelief(output);
            if (output != null && !Location.IsVillage)
            {
                if (OS.GetCmdlineUserArgs().Contains("--explosion"))
                {
                    await CaptureBlast(output+"/Einschlag");
                    GetTree().Quit();
                    return;
                }
                if (OS.GetCmdlineUserArgs().Contains("--besetzung"))
                {
                    await CaptureGarrison(output,OS.GetCmdlineUserArgs().Contains("--besetzungsfilm"));
                    GetTree().Quit();
                    return;
                }
                if (OS.GetCmdlineUserArgs().Contains("--gebaeude"))
                {
                    await CaptureBuildings(output, OS.GetCmdlineUserArgs().Contains("--hausfilm"));
                    GetTree().Quit();
                    return;
                }
                if (OS.GetCmdlineUserArgs().Contains("--flugmodelle"))
                {
                    await CaptureAirfields(output, OS.GetCmdlineUserArgs().Contains("--flugfilm"));
                    GetTree().Quit();
                    return;
                }
                if (OS.GetCmdlineUserArgs().Contains("--modellfilm"))
                {
                    await CaptureModelFilm(output);
                    GetTree().Quit();
                    return;
                }
                if (OS.GetCmdlineUserArgs().Contains("--modelle"))
                {
                    await CaptureModels(output);
                    GetTree().Quit();
                    return;
                }
                if (OS.GetCmdlineUserArgs().Contains("--bewegung"))
                {
                    await CaptureMotion(output);
                    GetTree().Quit();
                    return;
                }
                hud.Hide();
                await CaptureFigures(output);
                hud.Show();
                if (OS.GetCmdlineUserArgs().Contains("--figuren"))
                {
                    GetTree().Quit();
                    return;
                }
            }
            match.Paused = false;
            int cost = Roster.Menu.Sum(kind => kind.Info().Cost);
            int seconds = (cost - Battle.StartingSupply + Battle.BaseIncome - 1) / Battle.BaseIncome;
            for (int i = 0; i < seconds * Battle.TicksPerSecond; i++)
                match.Advance();
            var home = Location.Base(Player);
            var clear = new System.Collections.Generic.HashSet<Cell>();
            foreach (var kind in Roster.Construction.Where(k=>!k.Barrier()))
            {
                view = session.View;
                var cell = view.Board.Cells().Where(c=>Battle.PlacementError(view,kind,c)==null &&
                    !Footprint.Site(kind,c).Cells().Any(clear.Contains))
                    .OrderBy(c=>c.Distance(home)).First();
                if (match.Build(Player,kind,cell) is string failure)
                    throw new Exception(failure);
                if (kind==Kind.Barracks) clear.UnionWith(Board.Cardinal(cell));
                if (kind==Kind.Factory) clear.UnionWith(Battle.Exits(Footprint.Site(kind,cell)));
            }
            if (Location.IsVillage)
            {
                var infantry = session.View.Own.First(p=>p.Kind == Kind.Infantry);
                var house = session.View.Houses.Keys.MinBy(c=>c.Distance(home));
                if (match.Command(Player,[infantry.Id],house,occupy:true) is string failure)
                    throw new Exception(failure);
            }
            for (int i = 0; i < 50; i++)
                match.Advance();
            if (Location.IsVillage && !session.View.Own.Any(p=>p.Garrisoned))
                throw new Exception("Testtrupp fehlt im Dorfhaus");
            var factory = session.View.Own.Single(p=>p.Kind==Kind.Factory);
            foreach (var kind in Guns)
                if (match.Train(Player,factory.Id,kind) is string failure)
                    throw new Exception(failure);
            var post = session.View.Own.Single(p=>p.Kind == Kind.Barracks);
            foreach (var kind in Roster.Menu.Where(k=>k.Trained()))
                if (match.Train(Player,post.Id,kind) is string failure)
                    throw new Exception(failure);
            int duration = Math.Max(Guns.Sum(k=>k.Info().BuildTicks),Roster.Menu.Where(k=>k.Trained()).Sum(k=>k.Info().BuildTicks));
            for (int i=0;i<duration;i++)
                match.Advance();
            if (session.View.Training.Count!=0)
                throw new Exception("Ausgang der Kaserne oder Waffenfabrik blockiert");
            var runway = session.View.Own.Single(p => p.Kind == Kind.Airfield).Cell;
            if (match.Build(Player, Kind.Biplane, runway) is string error)
                throw new Exception(error);
            for (int i = 0; i < Kind.Biplane.Info().BuildTicks + 16; i++)
                match.Advance();
            match.Paused = true;
            view = session.View;
            // Setup advanced the simulation without drawing intermediate movement.
            troops.Reset();
            foreach (float size in new float[] { overview, 10, 5, 2 })
            {
                var subject = view.Own.First(p => p.Kind == Kind.Infantry).Cell;
                focus = size < 3 ? new Vector3(subject.X, .5f, subject.Y) : new Vector3(home.X + 2, .5f, home.Y);
                camera.Size = size;
                Aim();
                troops.Update(view, false, 0, size);
                var times = new double[60];
                ulong previous = Time.GetTicksUsec();
                for (int i = -20; i < times.Length; i++)
                {
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    ulong now = Time.GetTicksUsec();
                    if (i >= 0)
                        times[i] = (now - previous) / 1000.0;
                    previous = now;
                }
                Array.Sort(times);
                int visible = view.Own.Count(s => OnMap(Marker(s)));
                if (size == 2 && !OnMap(Marker(view.Own.First(p=>p.Kind == Kind.Infantry))))
                    throw new Exception("Testtrupp außerhalb der Nahaufnahme");
                GD.Print($"{Location.Name} {GetWindow().Size}, Zoom {size:0.#}, sichtbar {visible}/{view.Own.Length}, Median {times[30]:F2} ms, P95 {times[56]:F2} ms");
                if (output != null)
                {
                    using var frame = GetViewport().GetTexture().GetImage();
                    if (frame.SavePng($"{output}/{Location.Name}-{size:0.#}.png") != Error.Ok)
                        throw new Exception("Bild konnte nicht gespeichert werden");
                }
            }
            if (output != null)
            {
                hud.Hide();
                if (Location.TrenchVictory)
                {
                    var objective = Location.Zones[1].Cell;
                    yaw = Location.IsVillage ? 1.52f : -1.32f;
                    focus = Location.IsVillage ? new(objective.X-.97f,0,objective.Y+.68f)
                        : new(objective.X,0,objective.Y);
                    camera.Size = 6.1f;
                }
                else
                {
                    focus = Location.IsVillage ? new Vector3(37.7f,.5f,14.3f) : new Vector3(10.75f,.5f,19.8f);
                    camera.Size = 7.5f;
                }
                Aim();
                var file = Location.IsVillage ? "Pozieres" : "Beaumont";
                if (Location.TrenchVictory) file += "-Graeben";
                await SavePreview(output,file);
            }
            hud.Show();
            yaw = InitialYaw;
            focus = new Vector3(home.X + 3, .5f, home.Y);
            camera.Size = 10;
            Aim();
            session.Selection.Clear();
            session.Select(view.Own.Where(p => p.Kind.Mobile()).Select(p => p.Id), false);
            match.Paused = false;
            if (Location.TrenchVictory)
                match.Order(Player,session.Selection,OrderKind.Capture,1);
            else
                session.Command(Location.Base(Player.Other()));
            if (!session.View.Own.Any(p=>p.Kind.GroundTroop() && p.Target!=null))
                throw new Exception("Kein Marschziel für die Bewegungsmessung");
            var active = new double[180];
            ulong last = Time.GetTicksUsec();
            for (int i = -20; i < active.Length; i++)
            {
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                ulong now = Time.GetTicksUsec();
                if (i >= 0)
                    active[i] = (now - last) / 1000.0;
                last = now;
            }
            Array.Sort(active);
            GD.Print($"{Location.Name} {GetWindow().Size}, in Bewegung, Zoom 10, Median {active[90]:F2} ms, P95 {active[170]:F2} ms");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PrintErr(error);
            GetTree().Quit(1);
        }
    }
}
