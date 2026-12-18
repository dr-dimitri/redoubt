using Godot;
using Redoubt;
using System;
using System.Linq;
using System.Threading.Tasks;
using Side = Redoubt.Side;

// The --abnahme run uses viewport input and advances the same fixed-step clock
// as interactive play. Disable automatic processing only while driving the clock.
public partial class Lobby
{
    private async Task Capture(string name,bool grayscale=false)
    {
        var output = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--aufnahme="))?.Split('=', 2)[1];
        if (output == null)
            return;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var frame = GetViewport().GetTexture().GetImage();
        if (frame.SavePng($"{output}/{name}.png") != Error.Ok)
            throw new Exception($"Aufnahme {name} fehlgeschlagen");
        if (grayscale)
        {
            frame.AdjustBcs(1,1,0);
            if (frame.SavePng($"{output}/{name}-Grau.png")!=Error.Ok)
                throw new Exception($"Graustufen {name} fehlgeschlagen");
        }
    }

    private static Vector2I? TestSize(string flag)
    {
        var option=OS.GetCmdlineUserArgs().FirstOrDefault(a=>a.StartsWith(flag+"="));
        if (option==null) return null;
        var dimensions=option.Split('=')[1].Split('x');
        return new Vector2I(int.Parse(dimensions[0]),int.Parse(dimensions[1]));
    }

    private async Task WaitFor(Window.ModeEnum expected, Vector2I? target = null, int seconds = 12,
        bool acceptWindow = false)
    {
        var window = GetWindow();
        bool fullscreen = expected==Window.ModeEnum.Fullscreen;
        if (fullscreen) target ??= TestSize("--vollbild") ?? DisplayServer.GetDisplaySafeArea(window.CurrentScreen).Size;
        var previous = (window.Mode,window.Size);
        ulong deadline = Time.GetTicksMsec()+1000UL*(ulong)seconds;
        ulong since = Time.GetTicksMsec();
        while (Time.GetTicksMsec()<deadline)
        {
            await Frame();
            // On the M2 Pro the reported safe area is 3456 × 2170, while
            // the actual full-screen drawable is two pixels shorter.
            bool rightSize = target is not Vector2I size || window.Size.X==size.X &&
                (window.Size.Y==size.Y || fullscreen && size.Y-window.Size.Y is 1 or 2);
            bool matches = (window.Mode,window.Size)==previous && (window.Mode==expected && rightSize ||
                acceptWindow && window.Mode==Window.ModeEnum.Windowed);
            previous = (window.Mode,window.Size);
            // macOS may already report the requested size while ignoring
            // switches back to windowed mode during the transition.
            if (!matches)
                since = Time.GetTicksMsec();
            else if (Time.GetTicksMsec()-since>=1000)
            {
                GD.Print($"ANZEIGE {window.Mode} {window.Size} · MSAA {window.Msaa3D}, " +
                    $"Bildschirm-AA {window.ScreenSpaceAA}, 3D-Faktor {window.Scaling3DScale}");
                return;
            }
        }
        throw new TimeoutException($"Nach {seconds} s erwartet {expected} {target}, erhalten {window.Mode} {window.Size}");
    }

    private async Task TestWindow(bool macbook = false)
    {
        // Exercise the real size selector even when the desktop has less
        // usable height than the larger MacBook window requires.
        var size = !macbook ? new Vector2I(1024,640) :
            OS.GetCmdlineUserArgs().Contains("--kompakt") ? new Vector2I(2880,1800) : new Vector2I(3024,1964);
        var menu = panel.GetChildren().OfType<OptionButton>().Single(b=>b!=frameRate);
        int choice = Enumerable.Range(1,menu.ItemCount-1).First(i=>menu.GetItemText(i).Contains(size.X.ToString()));
        menu.EmitSignal(OptionButton.SignalName.ItemSelected, choice);
        await WaitFor(Window.ModeEnum.Windowed,size);
    }

    // Run input/renderer checks independently of macOS Spaces transitions.
    // The normal display test still requires an actual full-screen surface.
    private async Task CheckStartSize()
    {
        var args=OS.GetCmdlineUserArgs();
        if (!args.Contains("--fensterstart"))
        {
            await InitialFullscreen();
            return;
        }
        // The configured full-screen mode can still win the first frame
        // over --windowed. Let the native animation finish before resizing.
        await ToSignal(GetTree().CreateTimer(1.5),SceneTreeTimer.SignalName.Timeout);
        var window=GetWindow();
        window.Mode=Window.ModeEnum.Windowed;
        await WaitFor(Window.ModeEnum.Windowed);
        if (TestSize("--randlos") is Vector2I size)
        {
            window.Borderless=true;
            window.Size=size;
            await WaitFor(Window.ModeEnum.Windowed,size);
        }
    }

    private async Task InitialFullscreen()
    {
        try
        {
            await WaitFor(Window.ModeEnum.Fullscreen,seconds:4);
        }
        catch (TimeoutException error)
        {
            // A repeated launch can stay at the 1280 × 800 design size
            // despite reporting Fullscreen. On macOS asking for a window
            // can also finish a pending transition to the correct full size.
            GD.Print($"ANZEIGE WIEDERHOLUNG {error.Message}");
            GetWindow().Mode = Window.ModeEnum.Windowed;
            await WaitFor(Window.ModeEnum.Fullscreen,acceptWindow:true);
            if (GetWindow().Mode==Window.ModeEnum.Windowed)
            {
                Press(Key.F11);
                await WaitFor(Window.ModeEnum.Fullscreen);
            }
        }
    }

    private async Task BenchmarkWindow()
    {
        try
        {
            var window = GetWindow();
            var screen = DisplayServer.ScreenGetSize(window.CurrentScreen);
            var safe = DisplayServer.GetDisplaySafeArea(window.CurrentScreen);
            GD.Print($"DISPLAY {screen}, sichere Fläche {safe}, Start {window.Mode} {window.Size}");
            // Do not load a large 3D scene in the middle of the macOS
            // transition. The full-screen surface excludes the camera notch.
            await InitialFullscreen();
            if (OS.GetCmdlineUserArgs().Contains("--macbook"))
                await TestWindow(macbook:true);
            else if (OS.GetCmdlineUserArgs().Contains("--klein"))
                await TestWindow();
            if (!practice && OS.GetCmdlineUserArgs().Contains("--leerlauf"))
                await Main.MeasureIdlePhase(window, $"LEERLAUF Menü {window.Size}");
            Start();
        }
        catch (Exception error)
        {
            GD.PrintErr(error);
            GetTree().Quit(1);
        }
    }

    private async Task CheckFramePacing(Main active)
    {
        async Task Idle()
        {
            await ToSignal(GetTree().CreateTimer(1), SceneTreeTimer.SignalName.Timeout);
            int before = Engine.GetFramesDrawn();
            int tick = active.Current.Match.Tick;
            await ToSignal(GetTree().CreateTimer(1), SceneTreeTimer.SignalName.Timeout);
            int frames = Engine.GetFramesDrawn() - before;
            int steps = active.Current.Match.Tick - tick;
            if (frames is < 1 or > 12 || Math.Abs(steps - Battle.TicksPerSecond) > 1)
                throw new Exception($"Leerlauf mit {frames} Bildern und {steps} Schritten");
            for (int i = 0; i < 10 && RenderingServer.RenderLoopEnabled; i++) await Frame();
            if (RenderingServer.RenderLoopEnabled)
                throw new Exception("Kein ausgelassenes Bild im Leerlauf");
        }

        await Idle();
        var point = active.FieldArea.GetCenter();
        using var move = new InputEventMouseMotion { Position = point, GlobalPosition = point };
        GetViewport().PushInput(move, true);
        if (Engine.MaxFps != DefaultFps || !RenderingServer.RenderLoopEnabled)
            throw new Exception("Mausbewegung hat die Bildausgabe nicht sofort aktiviert");
        await Idle();
        Press(Key.H);
        if (Engine.MaxFps != DefaultFps || !RenderingServer.RenderLoopEnabled || active.CameraState.Item2 != 10)
            throw new Exception("Kamera hat die Bildausgabe nicht sofort aktiviert");
        await Idle();
        // Start a real move without sending input or touching the camera.
        var battle = active.Current.Match;
        var unit = active.Current.View.Own.First(p => p.Kind == Kind.Infantry);
        if (battle.Command(active.Player, [unit.Id], active.Location.Zones[0].Cell) is string failure)
            throw new Exception(failure);
        await ToSignal(GetTree().CreateTimer(1), SceneTreeTimer.SignalName.Timeout);
        if (active.Current.View.Own.Single(p => p.Id == unit.Id).Cell == unit.Cell ||
            Engine.MaxFps != DefaultFps || !RenderingServer.RenderLoopEnabled)
            throw new Exception("Truppbewegung ohne Eingabe hat die Bildausgabe nicht aktiviert");
        GD.Print("LEERLAUF UND BEWEGUNG OK");
    }

    private async Task CheckDisplay()
    {
        try
        {
            await InitialFullscreen();
            if (frameRate.GetSelectedId()!=DefaultFps) throw new Exception("Falsche Standardbildrate");
            foreach (int fps in new[] { 60, 40, DefaultFps })
            {
                int index = frameRate.GetItemIndex(fps);
                frameRate.Select(index);
                frameRate.EmitSignal(OptionButton.SignalName.ItemSelected,index);
                await Frame();
                if (activeFps!=fps || Engine.MaxFps!=fps) throw new Exception($"Bildrate {fps} nicht übernommen");
            }
            await TestWindow();
            Press(Key.F11);
            await WaitFor(Window.ModeEnum.Fullscreen);
            Click(start.GetGlobalRect().GetCenter());
            await Frame();
            Press(Key.Enter);
            await Frame();
            var active = game ?? throw new Exception("Testpartie fehlt");
            await CheckFramePacing(active);
            Press(Key.Escape);
            int tick = active.Current.View.Tick;
            foreach (var mode in new[] { Window.ModeEnum.Windowed, Window.ModeEnum.Fullscreen })
            {
                Press(Key.F11);
                await WaitFor(mode);
                var window = GetWindow();
                bool dense = (long)window.Size.X*window.Size.Y>=4_000_000;
                if (window.Scaling3DScale!=1 ||
                    window.Msaa3D!=(dense ? Viewport.Msaa.Disabled : Viewport.Msaa.Msaa2X) ||
                    window.ScreenSpaceAA!=(dense ? Viewport.ScreenSpaceAAEnum.Fxaa : Viewport.ScreenSpaceAAEnum.Disabled))
                    throw new Exception($"Rendergröße oder Kantenglättung nach F11 falsch bei {window.Size}");
                if (!active.Current.Match.Paused || active.Current.View.Tick!=tick)
                    throw new Exception("F11 hat die Pause unterbrochen");
                await Capture($"F11-{mode}");
            }
            Press(Key.Escape);
            active.SetProcess(false);
            active._Process(1);
            if (active.Current.View.Tick!=tick+Battle.TicksPerSecond)
                throw new Exception("Simulationstakt nach F11 falsch");
            GD.Print("ANZEIGE OK");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PrintErr(error);
            GetTree().Quit(1);
        }
    }

    // Train five more platoons in free practice and pause during combat.
    private async Task FightBeforeQuit(Main active)
    {
        active.SetProcess(false);
        var session = active.Current;
        var battle = session.Match;
        var player = session.Player;
        Require(active.Practice && !battle.Paused, "Freie Übung vor dem Beenden");
        for (int i=0; i<5; i++)
        {
            var view = session.View;
            var site = view.Board.Cells().Where(c=>Battle.PlacementError(view,Kind.Barracks,c)==null)
                .MinBy(c=>c.Distance(active.Location.Base(player)));
            Require(battle.Build(player,Kind.Barracks,site)==null, "Kaserne für Großübung");
        }
        active._Process(Kind.Barracks.Info().BuildTicks*Session.StepSeconds);
        var plan = new PlatoonPlan([..Enumerable.Repeat(Kind.Infantry,Platoon.Limit)]);
        foreach (var post in session.View.Own.Where(p=>p.Kind==Kind.Barracks))
            Require(battle.PlanOfficer(player,post.Id,plan)==null, "Verstärkung für Großübung");
        for (int i=0; i<180 && session.View.Training.Count>0; i++)
        {
            active._Process(1);
            if (i%5==0) await Frame();
        }
        var force = session.View;
        int count = force.Own.Count(p=>p.Kind.GroundTroop());
        Require(force.Platoons.Length==8 && count==104, $"Großübung mit {force.Platoons.Length} Zügen und {count} Trupps");
        Press(Key.G,shift:true);
        Require(session.View.Platoons.All(g=>g.Order?.Task==Mission.Assault), "Gemeinsamer Grabenangriff");
        Press(Key.F3);
        Press(Key.G,shift:true);
        Press(Key.F3);
        Require(session.Player==player, "Zurück zur Ausgangsseite");
        int hits = 0;
        for (int i=0; i<240 && hits<12; i++)
        {
            active._Process(Session.StepSeconds);
            hits += session.View.Impacts.Length;
            await Frame();
        }
        Require(hits>=12, "Feindkontakt vor dem Beenden");
        GD.Print($"GROSSÜBUNG {active.Location.Name} · {count} Trupps beim Angriff · Schritt {battle.Tick}");
    }

    private async Task CheckQuit()
    {
        try
        {
            var args = OS.GetCmdlineUserArgs();
            await CheckStartSize();
            if (!args.Contains("--menue"))
            {
                if (args.Contains("--uebung"))
                {
                    Click(exercise.GetGlobalRect().GetCenter());
                    if (args.Contains("--pozieres")) Click(places[1].GetGlobalRect().GetCenter());
                    await Frame();
                }
                Click(start.GetGlobalRect().GetCenter());
                await Frame();
                Press(Key.Enter);
                await Frame();
                if (args.Contains("--uebung")) await FightBeforeQuit(game!);
                Press(Key.Escape);
                await Frame();
                await Drawn();
                if (game?.Current.Match.Paused != true)
                    throw new Exception("Pause vor dem Beenden fehlt");
                await Capture("Pause");
            }
            Node root = game is null ? panel : game;
            var button = root.FindChildren("*", "Button", true, false).OfType<Button>()
                .Single(b => b.Text == "Beenden" && b.IsVisibleInTree());
            var window = GetWindow();
            bool fullscreen = IsFullscreen(window);
            GD.Print($"BEENDEN IM {(fullscreen ? "VOLLBILD" : "FENSTER")} {(game == null ? "Menü" : "Pause")}");
            ulong clicked = Time.GetTicksMsec();
            Click(button.GetGlobalRect().GetCenter());
            if (fullscreen && OperatingSystem.IsMacOS())
            {
                Require(quitDeadline!=0 && window.GuiDisableInput, "Vollbildwechsel beim Beenden fehlt");
                // A second quit request during the animation must not toggle back.
                window.EmitSignal(Window.SignalName.CloseRequested);
                while (IsFullscreen(window) && Time.GetTicksMsec()<quitDeadline) await Frame();
                Require(!IsFullscreen(window), "Vollbild beim Beenden hängen geblieben");
                GD.Print($"VOLLBILD VERLASSEN nach {Time.GetTicksMsec()-clicked} ms");
            }
            for (int i=0; i<10; i++)
                await Frame();
            throw new Exception("Fenster noch geöffnet");
        }
        catch (Exception error)
        {
            quitDeadline = 0; // Do not overwrite the failure code in _Process.
            GD.PrintErr(error);
            GetTree().Quit(1);
        }
    }

    private static bool HasVoiceCredits(string text) =>
        text.Contains("Jeuwre") && text.Contains("CC BY-SA 4.0") && text.Contains("commons.wikimedia.org/wiki/File:De-jawohl.ogg") &&
        text.Contains("balloonhead") && text.Contains("CC0 1.0") && text.Contains("freesound.org/people/balloonhead/sounds/443434/");

    private async Task CheckLicenses()
    {
        var button = panel.GetChildren().OfType<Button>().Single(b => b.Text == "Lizenzen");
        Click(button.GetGlobalRect().GetCenter());
        await Frame();
        var dialog = GetChildren().OfType<AcceptDialog>().Single(d => d.Visible);
        var licenses = dialog.FindChildren("*", "TextEdit", true, false).OfType<TextEdit>().Single().Text;
        if (!licenses.Contains("dr-dimitri") || !licenses.Contains("Godot Engine") ||
            !licenses.Contains("© IGN") || !licenses.Contains("Licence Ouverte") ||
            !licenses.Contains($".NET {System.Environment.Version}") || !licenses.Contains("ONNX Runtime 1.23.2 · Microsoft") ||
            !licenses.Contains("Mozilla Public License Version 2.0") || !HasVoiceCredits(licenses))
            throw new Exception("Lizenztexte fehlen");

        // Inspect the targets without opening the user's browser.
        var links = dialog.FindChildren("*", "LinkButton", true, false).OfType<LinkButton>()
            .Where(link => link.IsVisibleInTree()).Select(link => link.Uri).ToHashSet();
        if (!links.Contains("https://github.com/eigen-mirror/eigen/tree/1d8b82b0740839c0de7f1242a3585e3390ff5f33") ||
            !links.Contains("https://github.com/godotengine/godot/blob/4.8-stable/thirdparty/certs/ca-bundle.crt") ||
            !links.All(url => licenses.Contains(url)))
            throw new Exception("Quellcodeverweise zur MPL 2.0 fehlen");
        await Capture("Lizenzen");
        dialog.Hide();
    }

    // CI runs the unpacked executable without a window or graphics device.
    private async Task CheckPackage()
    {
        try
        {
            await Frame();
            var credits=LicenseText();
            if (previews.Concat(trenchPreviews).Any(texture => texture == null) ||
                !credits.Contains("ONNX Runtime 1.23.2") || !credits.Contains(".NET Foundation and Contributors") ||
                !credits.Contains(".NET Runtime uses third-party") || !HasVoiceCredits(credits))
                throw new Exception("Kartenvorschau oder Lizenzen fehlen");
            foreach (var (mode, count) in new[] { (0, Somme.Maps.Count), (1, Somme.TrenchMaps.Count),
                                                 (2, Somme.PracticeMaps.Count), (3, Somme.TrenchMaps.Count),
                                                 (4, CampaignMission.All.Count) })
            for (int index = 0; index < count; index++)
            {
                SetMode(mode);
                if (campaign) { missionIndex=index; Refresh(); }
                else Choose(index);
                Start();
                var active = game ?? throw new Exception($"Start fehlgeschlagen · {Map.Name}");
                active.SetProcess(false);
                Press(Key.Enter);
                active._Process(1);
                if (active.Location != Map || active.Current.View.Tick != Battle.TicksPerSecond)
                    throw new Exception($"Fehler beim Start · {Map.Name}");
                GD.Print($"PAKETTEST {modes[mode].Text} · {Map.Name}");
                Return();
                await Frame();
            }
            GD.Print("PAKETTEST OK");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PrintErr(error);
            GetTree().Quit(1);
        }
    }

    private async Task VerifyExport()
    {
        try
        {
            bool macbook = OS.GetCmdlineUserArgs().Contains("--macbook");
            await CheckStartSize();
            if (macbook || OS.GetCmdlineUserArgs().Contains("--klein"))
                await TestWindow(macbook);
            await CheckLicenses();
            await Frame();
            await Capture("Menü");
            await CheckLessonBook();
            if (OS.GetCmdlineUserArgs().Contains("--nur-heft"))
            {
                GetTree().Quit();
                return;
            }
            await CheckExercise();
            GD.Print($"ABNAHME {GetWindow().Size}, Display {DisplayServer.ScreenGetSize(GetWindow().CurrentScreen)}");
            for (int mapIndex = 0; mapIndex < Somme.Maps.Count; mapIndex++)
            foreach (var player in Enum.GetValues<Side>())
            foreach (var level in Enum.GetValues<Difficulty>())
                await CheckMatch(mapIndex, player, level);
            for (int mapIndex = 0; mapIndex < Somme.TrenchMaps.Count; mapIndex++)
            foreach (var player in Enum.GetValues<Side>())
            foreach (var level in Enum.GetValues<Difficulty>())
                await CheckTrenchMatch(mapIndex,player,level);
            GD.Print("ABNAHME OK");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PrintErr(error);
            GetTree().Quit(1);
        }
    }

    private async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

    private void Click(Vector2 position, MouseButton button = MouseButton.Left, bool alt = false, bool shift = false, bool twice = false, bool ctrl = false)
    {
        foreach (bool pressed in new[] { true, false })
        {
            using var input = new InputEventMouseButton
            {
                ButtonIndex = button, Pressed = pressed, Position = position, GlobalPosition = position,
                AltPressed = alt, ShiftPressed = shift, CtrlPressed=ctrl, DoubleClick = twice && pressed
            };
            GetViewport().PushInput(input, true);
        }
    }

    private void ScrollMap(Main active, Cell anchor, MouseButton wheel, int ticks)
    {
        for (int i=0; i<ticks; i++)
        {
            Click(active.Screen(anchor),wheel);
            active.AdvanceCamera(.055f);
        }
        // Finish easing without advancing the simulation used by the match checks.
        for (int i=0; i<60; i++)
            active.AdvanceCamera(1f/60);
    }

    private void RestartGame()
    {
        var active=game!;
        bool confirm=!active.Practice && active.Exercise==null && !active.Current.Ended;
        Press(Key.R);
        Require(active.ConfirmingRestart==confirm,"Neustartabfrage im richtigen Modus");
        if (!confirm) return;
        Press(Key.Right);
        Press(Key.Enter);
    }

    private void Press(Key key, bool meta = false, bool alt = false, bool shift = false, bool ctrl = false)
    {
        foreach (bool pressed in new[] { true, false })
        {
            using var input = new InputEventKey { Keycode = key, Pressed = pressed, MetaPressed = meta,
                AltPressed = alt, ShiftPressed = shift, CtrlPressed=ctrl };
            GetViewport().PushInput(input, true);
        }
    }

    private async Task CheckAirfieldKey(Main active, bool capture)
    {
        var match = active.Current;
        var map = active.Location;
        var home = map.Base(match.Player);
        var proposed = Battle.AirfieldNearHQ(match.View) ?? throw new Exception("Kein Bauplatz am HQ");
        Click(active.MiniMap.GetCenter());
        active.AdvanceCamera(.5f);
        Press(Key.Key9);
        if (!active.FieldArea.HasPoint(active.Screen(proposed)))
            throw new Exception("Vorgeschlagener Flugplatz außerhalb des Bilds");
        var supply = match.View.Supply;
        Press(Key.Enter);
        if (!match.View.Own.Any(p=>p.Kind==Kind.Airfield && p.Cell==proposed) ||
            match.View.Supply != supply - (active.Practice ? 0 : Kind.Airfield.Info().Cost))
            throw new Exception("Flugplatz am HQ mit Eingabe nicht gebaut");
        RestartGame();
        var area = map.Headquarters(match.Player);
        var site = home with { Y = area.Top - 1 };
        Press(Key.H);
        var hq = match.View.Own.Single(p=>p.Kind==Kind.HQ);
        foreach (var tile in area.Cells())
        {
            Click(active.Screen(tile));
            if (!match.Selection.SetEquals([hq.Id]))
                throw new Exception($"HQ nicht ausgewählt · {tile}");
        }
        Press(Key.Key9);
        foreach (var tile in area.Cells())
        {
            Click(active.Screen(tile));
            if (match.View.Own.Any(p=>p.Kind==Kind.Airfield))
                throw new Exception($"HQ überbaut · {tile}");
        }
        var point = active.Screen(site);
        using var move = new InputEventMouseMotion { Position = point, GlobalPosition = point };
        GetViewport().PushInput(move,true);
        await Frame();
        if (capture)
            await Capture($"{map.Name}-Flugplatz");
        Click(point);
        if (!match.View.Own.Any(p=>p.Kind==Kind.Airfield && p.Cell==site))
            throw new Exception($"Flugplatz mit 9 neben HQ fehlt · {site} · {Battle.PlacementError(match.View,Kind.Airfield,site)}");
        RestartGame();
        Press(Key.H);
        using var turn = new InputEventPanGesture { Position = active.FieldArea.GetCenter(),
            Delta = Vector2.Left * 22.5f, ShiftPressed = true };
        GetViewport().PushInput(turn,true);
        Press(Key.Key9);
        // Just inside the projected corner at the edge of HQ territory.
        // Both neighbouring centres are closer on screen but out of bounds.
        var edge = new Cell(area.Right,area.Bottom+Battle.BaseRadius);
        var beyond = new Cell(edge.X+1,edge.Y+1);
        Click(active.Screen(beyond));
        if (match.View.Own.Any(p=>p.Kind==Kind.Airfield))
            throw new Exception("Flugplatz außerhalb des Baugebiets");
        var corner = active.Screen(edge).Lerp(active.Screen(beyond),.43f);
        Click(corner);
        if (!match.View.Own.Any(p=>p.Kind==Kind.Airfield && p.Cell==edge))
            throw new Exception($"Ecke des erlaubten Baufelds verfehlt · {edge}");
        GD.Print($"FLUGPLATZ MIT 9 OK {map.Name} {match.Player} {site}");
        RestartGame();
    }

    private async Task CheckAmmunition(Main active,bool capture)
    {
        var match=active.Current;
        var gun=match.View.Own.Single(p=>p.Kind==Kind.Field);
        Require(match.Selection.SetEquals([gun.Id]) && gun.Assignment is FireOrder,"Feldartillerie im Dauerfeuer");
        await Drawn();
        Require(active.ArtilleryStatus?.Contains("Munition für ca.")==true,"Reichdauer in der Befehlsleiste");
        for (int i=0;i<3*Battle.DeliveryTicks && match.View.HasAmmunition(gun);i++)
            active._Process(Session.StepSeconds);
        var empty=match.View;
        var point=active.AmmunitionArea.GetCenter();
        using var motion=new InputEventMouseMotion { Position=point, GlobalPosition=point };
        GetViewport().PushInput(motion,true);
        await Drawn();
        Require(active.DeckText.Contains("plus 1 je eigener Zone") && active.DeckText.Contains("Schwer 4"),
            $"Munitionshinweis · {active.DeckText}");
        Require(!empty.HasAmmunition(gun) &&
            active.ArtilleryStatus==$"Dauerfeuer · Warte auf Munition · {empty.DeliverySeconds} s",
            $"Munitionspause · {active.ArtilleryStatus}");
        if (capture) await Capture($"{empty.Map.Name}-Feuerpause");
        int delivery=Battle.DeliveryTicks-empty.Tick%Battle.DeliveryTicks;
        active._Process(delivery*Session.StepSeconds);
        Require(match.View.Ammunition==empty.Ammunition+match.View.AmmunitionDelivery,"Munitionslieferung");
        active._Process(Session.StepSeconds);
        await Drawn();
        var resumed=match.View;
        Require(resumed.Own.Single(p=>p.Id==gun.Id) is { Assignment:FireOrder, LastAttack:var shot } &&
            shot==resumed.Tick && active.ArtilleryStatus?.Contains("Munition für ca.")==true,
            "Automatische Fortsetzung des Feuerauftrags");
        if (capture) await Capture($"{empty.Map.Name}-Lieferung");
        GD.Print($"MUNITION {empty.Map.Name} {empty.Side} · Pause {empty.Tick} · Weiter {resumed.Tick}");
    }

    private async Task CheckMatch(int mapIndex, Side player, Difficulty level)
    {
        await Frame();
        Click(places[mapIndex].GetGlobalRect().GetCenter());
        Click(sides[(int)player].GetGlobalRect().GetCenter());
        Click(levels[(int)level].GetGlobalRect().GetCenter());
        Click(start.GetGlobalRect().GetCenter());
        await Frame();
        var active = game ?? throw new Exception("Start fehlgeschlagen");
        active.SetProcess(false);
        var match = active.Current;
        var map = Somme.Maps[mapIndex];
        if (active.Location != map || match.Player != player || match.Difficulty != level ||
            !match.Match.Paused || match.View.Tick != 0 || match.View.Supply != Battle.StartingSupply ||
            match.View.Ammunition != Battle.StartingAmmunition)
            throw new Exception($"Startzustand {active.Location.Name} {match.Player} {match.Difficulty} " +
                $"Pause {match.Match.Paused}, Schritt {match.View.Tick}, Vorrat {match.View.Supply}. " +
                $"Erwartet {map.Name} {player} {level}");

        bool capture = player == Side.Blue && level == Difficulty.Leicht;
        if (capture)
            await Capture($"{map.Name}-Einweisung");
        Press(Key.Enter);
        await Frame();
        var units = match.View.Own.Where(p => p.Kind.GroundTroop()).ToArray();
        if (level == Difficulty.Leicht)
        {
            CheckInfantrySwitch(active);
            await CheckAirfieldKey(active,capture);
            await CheckMarch(active,units[0],capture);
            await CheckPositionOrders(active,capture);
            await CheckCommandPanel(active,units,capture);
        }
        for (int i = 0; i < units.Length; i++)
        {
            Click(active.Screen(units[i].Cell));
            var target = map.Zones[i % 2].Cell;
            Click(active.Screen(target), MouseButton.Right);
            if (match.View.Own.Single(p => p.Id == units[i].Id).Target != target)
                throw new Exception($"Befehl für {units[i]} abgelehnt");
        }

        active._Process(1);
        if (match.View.Tick != 4 || units[0].Cell == match.View.Own.Single(p => p.Id == units[0].Id).Cell)
            throw new Exception("Bewegung fehlt");
        Press(Key.Escape);
        active._Process(1);
        if (!match.Match.Paused || match.View.Tick != 4)
            throw new Exception("Pause fehlgeschlagen");
        await Frame();
        Press(Key.Enter);
        await Frame();
        var home = map.Base(player);
        Cell Site(Kind kind, Cell near)
        {
            var current = match.View;
            return map.Board.Cells().Where(c => Battle.PlacementError(current, kind, c) == null)
                .MinBy(c => c.Distance(near));
        }
        void Build(Kind kind, Cell site)
        {
            if (kind==Kind.Biplane)
            {
                Click(active.Screen(site));
                Click(active.RecruitButton(0,0).GetCenter());
                Press(Key.Escape);
            }
            else
            {
                int index = Roster.Construction.ToList().IndexOf(kind);
                Click(active.SidebarRow(match.View.Platoons.Length).GetCenter());
                Click(active.CheckBuildMenu(Kind.HQ).Row(index).GetCenter());
                Click(active.Screen(site));
                if (kind.Barrier())
                {
                    var current = match.View;
                    var end = Board.Cardinal(site).First(c=>Battle.SectionError(current,kind,c)==null);
                    Click(active.Screen(end));
                }
            }
            if (!match.View.Own.Any(p => p.Kind == kind && p.Cell == site))
                throw new Exception($"Bau fehlgeschlagen {kind} {site}");
            active._Process(kind.Info().Seconds);
            if (kind==Kind.Biplane)
            {
                if (match.View.Aircraft(site)?.Flight?.Phase!=FlightPhase.Taxi)
                    throw new Exception("Doppeldecker rollt nicht aus dem Hangar");
                active._Process(3);
                if (match.View.Aircraft(site)?.Flight?.Phase!=FlightPhase.Parked)
                    throw new Exception("Doppeldecker wartet nicht auf Startauftrag");
            }
        }
        if (level == Difficulty.Leicht)
        {
            Press(Key.H);
            var nest=Site(Kind.Nest,home);
            Build(Kind.Nest,nest);
            Click(active.Screen(nest));
            active.CheckSection(Main.OrderMenu.General,"Halt","Angreifen");
            Require(!active.OrderRect(OrderKind.Retreat).HasArea() && !active.OrderRect(OrderKind.Advance).HasArea(),
                "Unbewegliches MG-Nest mit Marschbefehl");
            RestartGame();
            Press(Key.H);
            var buildSite = Site(Kind.Barracks,home with { Y=home.Y+2 });
            await CheckTraining(active,buildSite,capture);
            RestartGame();
            Press(Key.H);
            await CheckLine(active,capture);
            RestartGame();
            Press(Key.H);
            Build(Kind.Barracks,buildSite);
            Piece Pioneer() => match.View.Own.Single(p => p.Kind == Kind.Pioneer);
            void SendPioneer()
            {
                Click(active.Screen(match.View.Own.Single(p=>p.Kind==Kind.Barracks).Cell));
                Press(Key.P);
                active._Process(Kind.Pioneer.Info().Seconds);
                Press(Key.Escape);
                Click(active.Screen(Pioneer().Cell));
                Press(Key.S);
            }
            SendPioneer();
            void CheckPosture(Posture preference)
            {
                if (Pioneer().Preference != preference)
                    throw new Exception($"Haltung {preference} fehlt");
            }
            Press(Key.K);
            CheckPosture(Posture.Kneel);
            Click(active.StanceButton(2).GetCenter());
            CheckPosture(Posture.Prone);
            Press(Key.A);
            CheckPosture(Posture.Auto);
            Press(Key.L);
            CheckPosture(Posture.Prone);
            Click(active.StanceButton(1).GetCenter());
            CheckPosture(Posture.Kneel);
            active._Process(.5);
            if (capture)
                await Capture($"{map.Name}-Pionier");
            Click(active.StanceButton(0).GetCenter());
            CheckPosture(Posture.Auto);
            RestartGame();
            Press(Key.H);
            var mooring = Site(Kind.Balloon, new(home.X + (player == Side.Blue ? 2 : -2), home.Y + 1));
            Press(Key.B);
            Click(active.Screen(mooring));
            active._Process(Kind.Balloon.Info().Seconds);
            var balloon = match.View.Own.Single(p => p.Kind == Kind.Balloon);
            if (!balloon.Ready(match.View.Tick) || balloon.Cell != mooring)
                throw new Exception("Ballon nicht gestartet");
            Click(active.Marker(balloon));
            if (!match.Selection.SetEquals([balloon.Id]))
                throw new Exception("Ballonhülle nicht auswählbar");
            Press(Key.Q);
            Click(active.Screen(mooring));
            if (!match.Selection.SetEquals([balloon.Id]))
                throw new Exception("Bodenstation nicht auswählbar");
            if (capture)
                await Capture($"{map.Name}-Ballon");
            Press(Key.Backspace);
            if (match.View.Own.Any(p => p.Kind == Kind.Balloon))
                throw new Exception("Rückbau des Ballons fehlgeschlagen");
            Build(Kind.Balloon, mooring);
            RestartGame();
            Press(Key.H);
            if (player == Side.Blue && !map.IsVillage)
            {
                Build(Kind.Barracks, new(1,11));
                SendPioneer();
                Build(Kind.Balloon, new(5,11));
                var enemy = match.Match.Observe(player.Other()).Own.Single(p => p.Kind == Kind.Infantry);
                Piece Balloon() => match.View.Own.Single(p => p.Kind == Kind.Balloon);
                // Advance without AI replanning until the first damage to the balloon.
                match.Match.Command(player.Other(),[enemy.Id],Balloon().Cell);
                for (int i = 0; i < 540 && !Balloon().Damaged(match.View.Tick); i++)
                    match.Match.Advance();
                match.Match.Command(player.Other(),[enemy.Id],enemy.Cell);
                active._Process(.25);
                Click(active.Screen(Pioneer().Cell));
                active.CheckSection(Main.OrderMenu.Skills,"Reparieren");
                CheckPointer(active,active.Marker(Balloon()),"Reparieren");
                Click(active.Marker(Balloon()),MouseButton.Right);
                if (Pioneer().RepairOrder != Balloon().Id)
                    throw new Exception("Reparatur über die Hülle fehlt");
                Click(active.Special("Reparieren").GetCenter());
                Click(active.Screen(Pioneer().Cell));
                Require(Pioneer().RepairOrder==Balloon().Id,"Ungültiges Ziel unterbricht die Reparatur");
                Press(Key.Escape);
                Press(Key.S);
                Click(active.Special("Reparieren").GetCenter());
                Click(active.Marker(Balloon()));
                Require(Pioneer().RepairOrder==Balloon().Id,"Reparatur über die Befehlsleiste");
                for (int i = 0; i < 15 && Pioneer().Repairing == null; i++)
                    active._Process(.25);
                if (Pioneer().Repairing != Balloon().Id)
                    throw new Exception("Pionier hat Reparatur nicht begonnen");
                if (capture)
                    await Capture("Reparatur");
                RestartGame();
                Press(Key.H);
            }
            var strip = Site(Kind.Airfield, home with { Y = home.Y + 2 });
            Build(Kind.Airfield,strip);
            Build(Kind.Biplane,strip);
            Piece Plane() => match.View.Own.Single(p => p.Kind == Kind.Biplane);
            // Keep the landing check separate from the contested zone in the full match.
            Click(active.Marker(Plane()));
            var waypoint = new Cell(home.X + (player == Side.Blue ? 6 : -6), home.Y);
            Click(active.Screen(waypoint), MouseButton.Right);
            if (Plane().Target != waypoint)
                throw new Exception($"Flugziel fehlt {Plane()}");
            for (int i = 0; i < 140 && (i==0 || Plane().Flight?.Phase != FlightPhase.Parked); i++)
                active._Process(.25);
            Click(active.Marker(Plane()));
            if (Plane().Flight?.Phase != FlightPhase.Parked || !match.Selection.SetEquals([Plane().Id]))
                throw new Exception($"Gelandeter Doppeldecker nicht auswählbar {Plane()}");
            active.CheckSection(Main.OrderMenu.General,"Halt","Angreifen","Rückflug");
            if (capture)
                await Capture($"{map.Name}-Landung");
            var goal = Site(Kind.Wire,home);
            Click(active.Screen(goal),MouseButton.Right);
            active._Process(1);
            if (Plane().Flight?.Phase != FlightPhase.Takeoff)
                throw new Exception("Erneuter Start fehlt");
            RestartGame();
            active._Process(1);
            Press(Key.H);
            var trench = map.Board.Trenches.Where(c => !map.Board.Ladders.Contains(c) && !map.Bunkers.Contains(c))
                .MinBy(c => c.Distance(home));
            Cell FieldPost(Cell aim)
            {
                var current = match.View;
                var factory = map.Board.Cells().Where(c=>Battle.PlacementError(current,Kind.Factory,c)==null &&
                    Battle.Exits(Footprint.Site(Kind.Factory,c)).Where(n=>Battle.PlacementError(current,Kind.Nest,n)==null)
                        .Take(1).Any(n=>map.Info(Kind.Field).Reaches(n,aim))).MinBy(c=>c.Distance(home));
                Build(Kind.Factory,factory);
                var works = match.View.Own.Single(p=>p.Kind==Kind.Factory);
                foreach (var corner in works.Area.Cells())
                {
                    Click(active.Screen(corner));
                    if (!match.Selection.SetEquals([works.Id]))
                        throw new Exception($"Waffenfabrik nicht über alle vier Felder auswählbar {corner}");
                }
                Click(active.RecruitButton(1,0).GetCenter());
                Press(Key.Escape);
                active._Process(Kind.Field.Info().Seconds);
                var gun = match.View.Own.Single(p=>p.Kind==Kind.Field);
                if (!gun.InTransit(match.View.Tick) || gun.RollFrom!=factory || !gun.Stats.Reaches(gun.Cell,aim))
                    throw new Exception($"Ausfahrt oder Reichweite {factory} {gun.Cell} → {aim}");
                match.Match.Command(player,[gun.Id],null);
                active._Process(2);
                var parked = match.View;
                var next = Board.Cardinal(gun.Cell).First(c=>Battle.GunRoute(parked,gun.Cell,c) is {Length:1});
                Click(active.Screen(gun.Cell));
                Click(active.Screen(next),MouseButton.Right);
                var ordered = match.View.Own.Single(p=>p.Id==gun.Id);
                if (ordered.Assignment is not GunMove {Automatic:false} || ordered.Target!=next)
                    throw new Exception($"Rechtsklick verlegt das Geschütz nicht {gun.Cell} → {next}");
                Press(Key.S);
                if (match.View.Own.Single(p=>p.Id==gun.Id).InTransit(match.View.Tick))
                    throw new Exception("Fahrbefehl nach Halt noch aktiv");
                return gun.Cell;
            }
            var position = FieldPost(trench);
            Press(Key.W);
            var plan = match.View;
            var fence = plan.Board.Cells().Where(c=>Battle.SectionError(plan,Kind.Wire,c)==null &&
                Board.Cardinal(c).Any(n=>Battle.SectionError(plan,Kind.Wire,n)==null)).MinBy(c=>c.Distance(home));
            var lastSection = Board.Cardinal(fence).First(c=>Battle.SectionError(plan,Kind.Wire,c)==null);
            Click(active.Screen(fence));
            if (match.View.Own.Any(p=>p.Kind==Kind.Wire)) throw new Exception("Einzelner Drahtabschnitt");
            Click(active.Screen(lastSection));
            active._Process(2);
            if (!match.View.Own.Any(p => p.Kind == Kind.Wire && p.Cell == fence && p.Ready(match.View.Tick)))
                throw new Exception("Stacheldraht fehlt");
            Click(active.Screen(position));
            ScrollMap(active,position,MouseButton.WheelDown,8);
            Press(Key.F,shift:true);
            Click(active.Screen(trench));
            active._Process(.25);
            if (match.View.Breaches.Contains(trench))
                throw new Exception("Grabenschaden vor Einschlag");
            active._Process(Battle.WarningTicks*Session.StepSeconds);
            if (!match.View.Breaches.Contains(trench))
                throw new Exception($"Grabenschaden fehlt {position} → {trench}");
            if (capture)
                await Capture($"{map.Name}-Ausstieg");
            await CheckAmmunition(active,capture);
            RestartGame();
            if (match.View.Breaches.Count > 0 || match.View.Tick != 0 || match.View.Ammunition!=Battle.StartingAmmunition)
                throw new Exception("Grabenschaden oder Munitionsstand nach Neustart");
            if (map.IsVillage)
            {
                var house = match.View.Houses.Keys.MinBy(c => c.Distance(home));
                int original = match.View.Houses[house];
                var post = FieldPost(house);
                Click(active.Screen(post));
                Press(Key.F,shift:true);
                Click(active.Screen(house));
                active._Process((1+Battle.WarningTicks)*Session.StepSeconds);
                if (match.View.Houses[house] >= original)
                    throw new Exception($"Haus nicht getroffen {house}");
                active._Process(15);
                if (match.View.Houses[house] != 0 || !match.View.Cover(house) || !match.View.Board.Open(house))
                    throw new Exception("Dorfhaus nicht eingestürzt");
                // This is a movement check. A direct march into an ongoing
                // friendly barrage is no longer interrupted by self-preservation.
                Click(active.BarrageStop.GetCenter());
                active._Process(Battle.WarningTicks*Session.StepSeconds);
                var troop = units.MinBy(u => u.Cell.Distance(house))!;
                Click(active.Screen(troop.Cell));
                Click(active.Screen(house), MouseButton.Right);
                active._Process(11);
                if (match.View.Own.Single(p => p.Id == troop.Id).Cell != house)
                    throw new Exception($"Trupp erreicht Ruine nicht {player} {house} · {match.View.Own.Single(p=>p.Id==troop.Id)}");
                for (int i = 0; i < 10; i++)
                    active._Process(.1);
                if (capture)
                {
                    ScrollMap(active,house,MouseButton.WheelUp,38);
                    active._Process(.1);
                    await Capture("Pozières-Deckung");
                }
                RestartGame();
                Click(active.Screen(troop.Cell));
                CheckPointer(active,active.Screen(house),"Besetzen");
                CheckPointer(active,active.Screen(house),"Angreifen",alt:true);
                Click(active.Screen(house), MouseButton.Right);
                if (!match.View.Own.Single(p => p.Id == troop.Id).Entering)
                    throw new Exception($"Besetzung abgewiesen {house} {troop.Kind}");
                active._Process(11);
                for (int i = 0; i < 12; i++)
                    active._Process(.1);
                if (match.View.Occupant(house)?.Id != troop.Id || match.View.Houses[house] != original)
                    throw new Exception($"Besetzung nicht abgeschlossen {house}");
                Click(active.Screen(home));
                Click(active.Screen(house).Lerp(active.Screen(house with { Y=house.Y-1 }),.28f));
                if (!match.Selection.SetEquals([troop.Id]))
                    throw new Exception("Besatzung lässt sich nicht auswählen");
                if (capture)
                {
                    ScrollMap(active,house,MouseButton.WheelUp,38);
                    active._Process(.1);
                    await Capture("Pozières-Besetzung");
                    ScrollMap(active,house,MouseButton.WheelDown,42);
                }
                if (player == Side.Gold)
                    Click(active.ExitHouseButton.GetCenter());
                else
                    Click(active.Screen(troop.Cell),MouseButton.Right);
                active._Process(11);
                if (match.View.Occupant(house) != null || player == Side.Blue &&
                    match.View.Own.Single(p=>p.Id==troop.Id).Cell != troop.Cell)
                    throw new Exception($"Besatzung bleibt im Haus {house}");
                RestartGame();
                Click(active.Screen(troop.Cell));
                Click(active.Screen(house), MouseButton.Right,alt:true);
                active._Process(20);
                if (match.View.Houses[house] != 0)
                    throw new Exception($"Trupp erreicht Hausziel nicht {house}");
                Build(Kind.Sandbags,house);
                if (match.View.Houses.ContainsKey(house) || match.View.Ruin(house))
                    throw new Exception("Neubau hat Trümmer nicht geräumt");
                RestartGame();
                if (match.View.Houses[house] != original)
                    throw new Exception("Hausschaden nach Neustart");
            }
            foreach (var unit in units)
            {
                Click(active.Screen(unit.Cell));
                Click(active.Screen(map.Zones[Array.IndexOf(units, unit) % 2].Cell), MouseButton.Right);
            }
            active._Process(1);
        }
        Click(active.SidebarRow(match.View.Platoons.Length).GetCenter());
        Click(active.CheckBuildMenu(Kind.HQ).Row(0).GetCenter());
        if (capture)
            await Capture($"{map.Name}-Bau");
        int supply = match.View.Supply;
        Press(Key.Escape);
        if (match.Match.Paused || match.View.Supply != supply)
            throw new Exception("Abbruch der Bauvorschau fehlgeschlagen");
        Press(Key.H);
        var site = Site(Kind.Airfield, home);
        Build(Kind.Airfield, site);
        Build(Kind.Biplane, site);
        var ready = match.View.Aircraft(site)!;
        Click(active.Marker(ready));
        Click(active.Screen(new(home.X+(player==Side.Blue ? 6 : -6),home.Y)),MouseButton.Right);
        active._Process(2);
        ScrollMap(active,home,MouseButton.WheelDown,36);
        if (!match.View.Own.Any(p => p.Kind == Kind.Biplane && p.Cell != site))
            throw new Exception("Flugplatzstart fehlt");
        // Stopping for combat can prolong a sustained attack. Allow a second
        // ten-minute interval only while the HQ battle is making progress.
        const int interval = 600;
        int lastDamage = 0, health = 2*Kind.HQ.Info().Health;
        for (int second = 0; second < 2*interval && !match.Match.Finished; second++)
        {
            // Exercise a sustained attack as well as a passive defence.
            if (level != Difficulty.Schwer && second % 6 == 0)
            {
                var goal = map.Base(player.Other());
                var kind = second % 12 == 0 ? Kind.Flame : Kind.Infantry;
                var post = match.View.Own.FirstOrDefault(p=>p.Kind==Kind.Barracks);
                if (post==null && match.View.Supply>=Kind.Barracks.Info().Cost)
                    Build(Kind.Barracks,Site(Kind.Barracks,home with { Y=home.Y+1 }));
                else if (post!=null && match.View.Supply>=kind.Info().Cost)
                {
                    if (post.Ready(match.View.Tick))
                    {
                        Click(active.Screen(post.Cell));
                        Press(kind==Kind.Flame ? Key.Key3 : Key.Key1);
                        Press(Key.Escape);
                    }
                }
                if (!match.Match.Finished)
                {
                    Press(Key.Q);
                    Click(active.Screen(goal), MouseButton.Right);
                }
            }
            int tick = match.Match.Tick;
            active._Process(1);
            if (!match.Match.Finished)
            {
                var state = match.View;
                int remaining = state.Own.Single(p=>p.Kind==Kind.HQ).Health +
                    state.Contacts.Single(p=>p.Kind==Kind.HQ).Health;
                if (remaining<health)
                {
                    health = remaining;
                    lastDamage = second+1;
                }
                if (state.Tick<=tick || second+1-lastDamage>=interval)
                    throw new Exception($"Kein Fortschritt · {map.Name} {player} {level} Schritt {state.Tick}");
            }
            if (capture && second == 10)
                await Capture($"{map.Name}-Gefecht");
            if (second % 10 == 0)
                await Frame();
        }
        await Frame();
        var end = match.View;
        if (!end.Finished || end.Outcome == "")
            throw new Exception($"Kein Ergebnis nach {2*interval} s · {map.Name} {player} {level} Schritt {end.Tick}");
        var destroyed = map.Base(end.Outcome == "Sieg" ? player.Other() : player);
        if (!end.Wrecks.TryGetValue(destroyed, out var remains) || remains.Kind != Kind.HQ ||
            !map.Headquarters(remains.Side).Cells().All(end.Ruin))
            throw new Exception("Hauptquartier ohne Ruine");
        if (level == Difficulty.Leicht)
        {
            Press(Key.Tab);
            Press(Key.Tab);
            Press(Key.Enter);
            await Frame();
            active._Process(1.6);
            if (!active.Inspecting || match.View.Tick != end.Tick)
                throw new Exception("Schlachtfeldansicht fehlt");
            if (capture)
                await Capture($"{map.Name}-HQ-Ruine");
            Click(active.ResultsButton.GetCenter());
            await Frame();
            if (active.Inspecting)
                throw new Exception("Rückkehr zur Auswertung fehlt");
        }
        GD.Print($"ERGEBNIS {map.Name} {player} {match.Difficulty} Schritt {end.Tick} {end.Outcome}");
        Press(Key.Enter);
        await Frame();
        if (match.View.Tick != 0 || match.View.Wrecks.Count != 0 || match.View.Own.Any(s => s.Target != null) || match.Match.Finished)
            throw new Exception("Neustart fehlgeschlagen");
        Press(Key.Escape);
        await Frame();
        Press(Key.Tab);
        Press(Key.Tab);
        Press(Key.Enter);
        await Frame();
        if (game != null || !Visible || location != mapIndex || side != player || difficulty != level)
            throw new Exception("Rückkehr zur Auswahl fehlgeschlagen");
    }
}
