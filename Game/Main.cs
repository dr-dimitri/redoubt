using Godot;
using Redoubt;
using System;
using System.Linq;
using Side = Redoubt.Side;

public partial class Main : Node3D
{
    private readonly Camera3D camera = new() { Projection = Camera3D.ProjectionType.Orthogonal, Near = 1, Far = 110 };
    private readonly Control hud = new()
    {
        MouseFilter = Control.MouseFilterEnum.Ignore, TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps
    };
    private readonly HBoxContainer actions = new();
    private Session session = null!;
    private BattleView view = null!;
    internal Session Current => session;
    private Troops troops = null!;
    private Landscape landscape = null!;
    private Vector3 focus;
    private const float InitialYaw = -.155f;
    private const float OcclusionRadius = .49f;
    private float yaw = InitialYaw;
    private bool overhead;
    private Vector3 BackAxis => new(Mathf.Sin(yaw), 0, Mathf.Cos(yaw));
    private Vector3 RightAxis => new(BackAxis.Z, 0, -BackAxis.X);
    private float overview;
    private double elapsed;
    private bool briefing = true;
    internal bool Inspecting { get; private set; }
    private string message = "";
    private double messageTime;
    private Kind? blueprint;
    private static readonly Kind[] NumberKeys =
        [Kind.Biplane,Kind.Infantry,Kind.Sniper,Kind.Flame,Kind.Sandbags,Kind.Nest,
         Kind.Light,Kind.Field,Kind.Heavy,Kind.Airfield];
    private Cell? airfieldSite;
    private Cell? VisibleAirfieldSite => blueprint == Kind.Airfield && airfieldSite is Cell site &&
        OnMap(Screen(site)) ? site : null;
    private Vector2 cursor = new(-1, -1);
    private Vector2? drag;
    private Cell hover = new(-1, -1);
    private bool Stopped => leaveMenu || session.Match.Paused || session.Ended || AutonomyOpen || PlannerOpen;
    internal event Action? Motion;
    private double skippedTime;
    private Vector2 Size => GetViewport().GetVisibleRect().Size;
    private float Pixels => Size.Y / camera.Size;
    private float Inclination => overhead ? 1 : Mathf.Lerp(.48f, .70f, Mathf.SmoothStep(1.5f, 30, camera.Size));
    public Scenario Location { get; init; } = Somme.Beaumont;
    public Side InitialSide { get; init; }
    public Side Player => session.Player;
    public Difficulty Level { get; init; }
    public event Action? Back;
    internal event Action? Quit;
    public event Action? Help;
    internal event Action<int>? NewLayout;
    public bool Practice { get; init; }
    public Lesson? Exercise { get; init; }
    public bool FrontMode { get; init; }
    public CampaignMission? Stage { get; init; }
    internal Func<CampaignRun,string>? FinishMission;
    internal event Action? NextMission;
    private bool CanSwitch => session.Match.Rules.SwitchSides;
    private string ModeName => Connection!=null ? "1 gegen 1" : session.Attempt?.Lesson.ModeName ?? (Stage is {Opponent:false} ? "Ohne Gegner" : Practice ? "Freie Übung" : Level.ToString());

    public override void _Ready()
    {
        var args=OS.GetCmdlineUserArgs();
        bool benchmark = args.Contains("--benchmark");
        bool scripted = benchmark || args.Any(a=>a is "--bedienung" or "--abnahme" or "--pakettest"
            or "--la-boisselle" or "--uebungskarten" or "--beendentest");
        if (Connection!=null)
            StartNetwork(Connection);
        else if (Exercise!=null)
            session = new Session(Exercise);
        else
        {
            Battle CreateMatch()
            {
                int seed=scripted || args.Contains("--sommetest") ? 1916 : System.Random.Shared.Next();
                if (Stage!=null) return Stage.Create(InitialSide,seed);
                return FrontMode ? Battle.FrontMatch(Location,seed) : new Battle(Location,seed,Practice);
            }
            session = new Session(CreateMatch,InitialSide,Level);
            session.Match.SetAutonomy(Player, InitialAutonomy);
            if (Practice)
                session.Match.SetAutonomy(Player.Other(),InitialAutonomy);
        }
        if (!Sounds.IsTest) platoonBook.Load();
        if (duel==null) session.Match.SetSuccession(Player,platoonBook.Mode);
        else session.Submit(new(PlayerAction.Succession,(int)platoonBook.Mode));
        if (CanSwitch) session.Match.SetSuccession(Player.Other(),platoonBook.Mode);
        session.Match.Paused = Connection==null;
        view = session.View;
        BeginPlaytest();
        lastCapture = new int[Location.Zones.Count];
        GetWindow().MouseExited += StopEdge;
        GetWindow().MouseEntered += RecheckPointer;
        GetWindow().FocusEntered += RecheckPointer;
        GetWindow().FocusExited += PrepareHelp;
        AddChild(camera);
        SetupSounds();
        AddChild(new DirectionalLight3D
        {
            RotationDegrees = Location.IsVillage ? new(-46,-37,0) : new(-31,-55,0),
            ShadowEnabled = true, LightEnergy = Location.IsVillage ? 1.51f : 1.92f,
            LightColor = new Color(Location.IsVillage ? "fff3df" : "ffe5bf"), DirectionalShadowMaxDistance = 89,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal,
            ShadowBias = .029f, ShadowNormalBias = .56f, ShadowBlur = 1.25f
        });
        AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = new Color("202624"),
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color("c8daee"), AmbientLightEnergy = .59f,
                FogEnabled = true, FogMode = Godot.Environment.FogModeEnum.Depth,
                // In the orthographic view the pivot is always 50 units away.
                FogDepthBegin = 47, FogDepthEnd = 82, FogDepthCurve = .87f, FogSkyAffect = 0,
                FogDensity = Location.IsVillage ? .16f : .22f,
                FogLightColor = new Color(Location.IsVillage ? "d4c7af" : "acbdcd"),
                SsaoEnabled = true, SsaoRadius = OcclusionRadius, SsaoIntensity = 2.4f, SsaoPower = 1.6f,
                SsaoLightAffect = .28f,
                AdjustmentEnabled = true, AdjustmentContrast = 1.085f, AdjustmentSaturation = .94f
            }
        });
        landscape = new Landscape(Location);
        landscape.Build(this);
        troops = new Troops(this, landscape, camera);
        interfaceFont.BaseFont = ThemeDB.FallbackFont;
        SetupField(args);
        AddChild(hud);
        hud.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        SetupHudLayers();
        SetupPlanName();
        SetupFrameOptions(args);
        hud.VisibilityChanged += UpdateGroundArea;
        hud.Resized += () => { ResizeCamera(); hud.QueueRedraw(); };
        hud.AddChild(actions);
        actions.Alignment = BoxContainer.AlignmentMode.Center;
        actions.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center);
        actions.OffsetLeft = Exercise!=null ? -456 : -342;
        actions.OffsetRight = -actions.OffsetLeft;
        actions.OffsetTop = Exercise!=null ? 129 : 90;
        actions.OffsetBottom = actions.OffsetTop+45;
        actions.AddThemeConstantOverride("separation", 13);
        SetupPolicy();
        ResizeCamera();
        FocusExercise();
        troops.Update(view, false, 0, camera.Size);
        ShowActions();
        if (benchmark)
        {
            actions.Hide();
            _ = MeasureRendering();
        }
    }

    private void ShowActions()
    {
        CancelTactical();
        foreach (Node child in actions.GetChildren())
        {
            actions.RemoveChild(child);
            child.QueueFree();
        }
        actions.Visible = Stopped;
        PausePolicy.Root.Visible=Connection==null && Stopped && !session.Ended;
        if (Stopped) PausePolicy.Refresh();
        hud.QueueRedraw();
        if (!Stopped)
            return;
        expanded = null;
        drag = null;
        CancelPlot();
        blueprint = null;
        troops.Preview(view, null, hover);
        if (Connection!=null && (disconnected!=null || resultCheck!=null || leaveMenu))
        {
            if (leaveMenu) ActionButton("Weiterspielen",Resume);
            ActionButton("Zur Auswahl",()=>Back?.Invoke());
            actions.GetChild<Button>(0).GrabFocus();
            return;
        }
        if (session.Attempt is { AwaitingPrediction:true } quiz)
        {
            for (int i=0;i<quiz.Options.Count;i++)
            {
                int choice=i;
                ActionButton(quiz.Options[i],()=>{ if (quiz.Predict(choice)) Resume(); });
            }
        }
        else if (!session.Ended)
            ActionButton(briefing ? "Losspielen" : "Fortsetzen", Resume);
        if (session.Ended && view.Outcome=="Sieg" && Stage!=null && Stage.Id!=Chapter.Pozieres)
            ActionButton("Weiter   →",()=>NextMission?.Invoke());
        if (!briefing && Connection==null)
            ActionButton("Neu starten", RequestRestart);
        if (session.Attempt is { AwaitingPrediction:false } run && !briefing)
            LessonActions(run);
        ActionButton("Zur Auswahl", () => Back?.Invoke());
        if (view.Finished && Exercise==null)
            ActionButton("Schlachtfeld", InspectRuins);
        if (!session.Ended && !briefing) ActionButton("Ton   F4",()=>OpenSound?.Invoke());
        if (Exercise==null && Stage==null)
            ActionButton("Beenden", () => Quit?.Invoke());
        actions.GetChild<Button>(0).GrabFocus();
    }

    private void ActionButton(string title, Action action)
    {
        bool pause=!session.Ended && !briefing;
        var button = new Button { Text = title, CustomMinimumSize = new Vector2(pause ? 125 : 158, 44) };
        button.Pressed += action;
        button.AddThemeStyleboxOverride("normal", Lobby.Box(new Color("3c4c49")));
        button.AddThemeStyleboxOverride("hover", Lobby.Box(new Color("586c64")));
        button.AddThemeStyleboxOverride("focus", Lobby.Box(Colors.Transparent, 2));
        actions.AddChild(button);
    }

    private void Resume()
    {
        if (session.Attempt?.AwaitingPrediction==true) return;
        if (disconnected!=null) return;
        leaveMenu=false;
        briefing = false;
        session.Match.Paused = false;
        ShowActions();
    }

    private void InspectRuins()
    {
        Inspecting = true;
        actions.Hide();
        camera.Size = 3.25f;
        Center(Location.TrenchVictory ? Location.Zones[1].Cell :
            Location.Base(view.Outcome == "Sieg" ? Player.Other() : Player));
        hud.QueueRedraw();
    }

    private void EndInspection()
    {
        Inspecting = false;
        ShowActions();
    }

    private void Restart()
    {
        Inspecting = false;
        EndPlaytest("Neustart");
        session.Restart();
        ResetAttempt();
    }

    private void ResetAttempt()
    {
        Policy.Bind(session.Match);
        slow = false;
        recordMessage = "";
        MarchTrials=null;
        Array.Clear(lastCapture);
        ResetSideView();
        BeginPlaytest();
        elapsed = messageTime = 0;
        yaw = InitialYaw;
        overhead = false;
        overview = 0;
        ResizeCamera();
        FocusExercise();
        if (session.Attempt?.Lesson.Plan!=null)
        {
            session.Match.Paused=true;
            briefing=true;
            ShowActions();
        }
        else Resume();
    }

    private void SwitchSide()
    {
        if (!session.SwitchSide()) return;
        StopCamera();
        ResetSideView();
        Notify($"Du steuerst jetzt {Location.Unit(Player)}   ·   H zum Hauptquartier");
    }

    private void ResetSideView()
    {
        zKey = ZKey.Up;
        expanded = null;
        ResetSounds();
        CancelPlot();
        firstRow = firstBatch = 0;
        scrollDelta = 0;
        collapsedBuilding = null;
        dismissedByClick = false;
        routes.Clear();
        view = session.View;
        drag = null;
        blueprint = null;
        airfieldSite = null;
        previewTrench = [];
        skippedTime = 0;
        landscape.Update(view);
        fogView = null;
        troops.Reset();
        troops.Update(view, false, 0, camera.Size);
        UpdateCursor();
    }

    // Both map and selection bounds are projections of rectangles. Include
    // all four corners even when an axis points west or north.
    private float FitSize(float width, float height, float margin = 0, float relief = 0)
    {
        var axis = RightAxis.Abs();
        float w = width * axis.X + height * axis.Z + margin;
        float sin = overhead ? 1 : .7f;
        float h = (height * axis.X + width * axis.Z) * sin + margin
            + 2 * relief * Mathf.Sqrt(1 - sin * sin);
        return Mathf.Max(w * Size.Y / FieldArea.Size.X, h * Size.Y / FieldArea.Size.Y);
    }

    private void ResizeCamera()
    {
        StopCamera();
        freeFocus=false;
        bool fit = overview == 0 || camera.Size >= overview - .01f;
        var b = Location.Board;
        overview = FitSize(b.Width, b.Height, 2, landscape.VerticalRadius);
        camera.Size = fit ? overview : Mathf.Min(camera.Size, overview);
        Aim();
    }

    private void Aim()
    {
        landscape.Detail(camera.Size);
        var b = Location.Board;
        // At tactical zoom the pivot may reach the outermost tile, even
        // while the projected size of the full map changes during a turn.
        float zoom = freeFocus ? 1 : Mathf.Clamp((1 - camera.Size / overview) / .78f, 0, 1);
        float midX = (b.Width - 1) * .5f, midZ = (b.Height - 1) * .5f;
        float limitX = zoom * midX;
        float limitZ = zoom * midZ;
        focus.X = Mathf.Clamp(focus.X, midX - limitX, midX + limitX);
        focus.Z = Mathf.Clamp(focus.Z, midZ - limitZ, midZ + limitZ);
        focus.Y = Location.Grade(focus.X, focus.Z);
        var center = focus - RightAxis * (LeftEdge/(2*Pixels))
            + BackAxis * ((Size.Y - BottomEdge - Header) / (2 * Pixels * Inclination));
        // A tight depth interval improves contact shadows at portrait zoom.
        camera.Near = Mathf.Max(1, 50 - Mathf.Max(9, camera.Size * 1.55f));
        camera.Far = 50 + Mathf.Max(9, camera.Size * 1.55f);
        float sin = Inclination, cos = Mathf.Sqrt(1 - sin * sin);
        var back = BackAxis * cos + Vector3.Up * sin;
        // LookAt with a world-up vector is singular when looking straight down.
        var transform = new Transform3D(new Basis(RightAxis, Vector3.Up * cos - BackAxis * sin, back), center + back * 50);
        if (camera.Transform != transform)
        {
            Motion?.Invoke();
            camera.Transform = transform;
        }
        AimListener();
        UpdateCursor(fieldOnly:true,cameraMoved:true);
    }

    private void Pan(Vector2 shift)
    {
        focus += (RightAxis * shift.X + BackAxis * (shift.Y / Inclination)) / Pixels;
        Aim();
    }

    private void Zoom(float factor, Vector2 center)
    {
        var anchor = GroundPoint(center);
        camera.Size = Mathf.Clamp(camera.Size * factor, .92f, overview);
        if (camera.Size>=overview) freeFocus=false;
        Aim();
        focus += anchor - GroundPoint(center);
        Aim();
    }

    private void Center(Cell cell)
    {
        StopCamera();
        camera.Size = Math.Min(10, camera.Size);
        focus = new Vector3(cell.X, .45f, cell.Y);
        Aim();
    }

    public override void _Process(double delta)
    {
        CheckResult();
        AdvanceTab(delta);
        if (tabSeconds==null && (!Stopped || Inspecting))
        {
            int turn = (Input.IsKeyPressed(Key.Period) ? 1 : 0) - (Input.IsKeyPressed(Key.Comma) ? 1 : 0);
            if (turn != 0 && !Input.IsKeyPressed(Key.Meta) && !Input.IsKeyPressed(Key.Ctrl))
                RotateMap(turn * Mathf.Min(.06f, (float)delta) * 1.65f);
            var movement = Input.GetVector("ui_left", "ui_right", "ui_up", "ui_down");
            if (movement != Vector2.Zero)
            {
                StopCamera();
                Pan(movement * (float)delta * 650);
            }
            else
                AdvanceCamera((float)delta);
        }
        bool stepped = false;
        bool updateHud = messageTime > 0 && messageTime <= delta;
        if (!Stopped || duel!=null && !session.Ended && disconnected==null)
        {
            elapsed += slow ? delta*.5 : delta;
            // The current step is still due while both network phases run.
            // Credit up to one more step, matching the 250 ms allowance,
            // without building up a backlog during a longer interruption.
            if (duel!=null) elapsed=Math.Min(elapsed,Session.StepSeconds*2);
            messageTime -= delta;
            while (elapsed >= Session.StepSeconds)
            {
                // A delivery must not turn a selected platoon into a manual
                // subset. Keep an individual selection (including its leader)
                // and the six saved selection slots unchanged.
                var selected = session.Selection.Count>1 ? Battle.SelectedPlatoon(view,session.Selection) : null;
                string previousReason=Policy.Reason;
                if (duel==null) session.Step();
                else if (!AdvanceNetwork()) break;
                stepped = true;
                elapsed -= Session.StepSeconds;
                if (previousReason!=Policy.Reason && duel==null)
                {
                    Notify(Policy.Status);
                    if (!Policy.Active) Policy.Bind(session.Match);
                }
                var previous = view;
                view = session.View;
                updateHud |= HudChanged(previous);
                if (expanded is OrderMenu menu && !ShowList(menu)) expanded=null;
                if (selected!=null)
                    session.Selection.UnionWith(view.Members(selected.Number).Select(p=>p.Id));
                LeadershipChanges(previous);
                if (duel!=null) RefreshNetworkPanels(previous);
                if (Location.TrenchVictory)
                    for (int i=0; i<view.Control.Length; i++)
                        if (view.Control[i] is Side owner && owner!=previous.Control[i])
                        {
                            lastCapture[i] = view.Tick;
                            playtest?.Change(view.Tick,i,previous.Control[i],owner);
                        }
                Listen(previous);
                if (view.Front is { } current && previous.Front is { } old && old.Round!=current.Round)
                    Notify($"Runde {old.Round}   ·   "+(current.Wins(Player)>old.Wins(Player) ? "Gewonnen" :
                        current.Wins(Player.Other())>old.Wins(Player.Other()) ? "Verloren" : "Unentschieden"));
                landscape.Update(view,previous);
                if (session.Attempt?.AwaitingPrediction==true)
                {
                    Pause();
                    break;
                }
                if (session.Ended)
                {
                    if (session.Attempt is { } attempt)
                    {
                        recordMessage = LessonRecords.Finish(attempt,view.Tick);
                        if (attempt.March!=null) CompareMarch(attempt.Lesson);
                    }
                    if (session.Match.Campaign is { Stars:>0 } completed)
                        recordMessage=FinishMission?.Invoke(completed) ?? "";
                    if (duel!=null)
                    {
                        CloseNetworkPanels();
                        resultCheck=duel.ConfirmResultAsync(Connection!);
                    }
                    EndPlaytest("Ende");
                    ShowActions();
                    break;
                }
                if (plotting is OrderKind kind && !CanPlot(kind,plotList) ||
                    assisting is Kind role && !Commands.Units.Any(p=>p.Kind==role))
                    CancelPlot();
                if (blueprint == Kind.Airfield && (airfieldSite is not Cell suggested ||
                    Battle.PlacementError(view, Kind.Airfield, suggested) != null))
                    airfieldSite = Battle.AirfieldNearHQ(view);
                if (blueprint != null)
                    UpdateCursor();
            }
        }
        Mix((float)delta);
        // Always inspect fresh simulation states. Between them only animate
        // when drawing, carrying elapsed time into the next visible frame.
        if (Motion != null && !RenderingServer.RenderLoopEnabled && IsProcessing())
        {
            if (!stepped && !updateHud)
            {
                if (!Stopped) skippedTime += delta;
                return;
            }
            RenderingServer.RenderLoopEnabled = true;
        }
        troops.Update(view, !Stopped, (float)delta, camera.Size, skippedTime);
        skippedTime = 0;
        UpdateRings();
        bool action = drag != null || lineDrag != null || troops.VisibleMotion || troops.ShownShots > 0 ||
            view.Impacts.Length > 0 || view.Throws.Count > 0 || view.Explosions.Count > 0;
        if (Stopped ? view.Finished && troops.EffectsMoving : action || troops.EffectsMoving)
            Motion?.Invoke();
        if (canvasProbe?.Frozen==true) return;
        if ((!Stopped || duel!=null) && updateHud)
            hud.QueueRedraw();
        else if (!Stopped && (troops.MarkersMoving || view.Impacts.Length > 0))
        {
            effects.QueueRedraw();
            if (troops.MarkersMoving) markers.QueueRedraw();
            // The piece under a stationary pointer can change between ticks.
            if (troops.MarkersMoving && OnMap(cursor)) deck.QueueRedraw();
        }
    }

    private void Notify(string text)
    {
        message = text;
        messageTime = 3;
        hud.QueueRedraw();
    }

    private void Choose(Kind? kind)
    {
        expanded = null;
        CancelPlot();
        blueprint = blueprint == kind ? null : kind;
        drag = null;
        messageTime = 0;
        airfieldSite = blueprint == Kind.Airfield ? Battle.AirfieldNearHQ(view) : null;
        if (airfieldSite is Cell site)
        {
            StopCamera();
            // Preserve a local build area (e.g. at a pioneer) when zoomed in.
            if (Pixels < 32 || !OnMap(Screen(site)) && !view.Board.Cells().Any(c =>
                Battle.PlacementError(view,Kind.Airfield,c)==null && OnMap(Screen(c))))
                Center(site);
        }
        UpdateCursor();
    }

    private void PlaceBuilding(Kind type, Cell site, bool repeat)
    {
        if (type.Barrier())
        {
            if (plotStart is not Cell first)
            {
                if (Battle.SectionError(view,type,site) is string failure)
                {
                    Notify(failure);
                    return;
                }
                plotStart = site;
                lineDrag = cursor;
                UpdateCursor();
                messageTime = 0;
                return;
            }
            var issue = session.Submit(new(PlayerAction.Line,(int)type,Point:first,End:site));
            RecordInput(view.Tick,$"OrderLine {type} {first}",[],issue ?? "OK",site);
            if (issue==null)
            {
                view = session.View;
                CancelPlot();
                if (!repeat) Choose(null);
            }
            Notify(issue ?? $"{type.Info().Name}   ·   {first.Distance(site)+1} Abschnitte beauftragt");
            return;
        }
        var error = session.Submit(new(PlayerAction.Build,(int)type,Point:site));
        RecordInput(view.Tick,$"Build {type}",[],error ?? "OK",site);
        if (error == null)
        {
            view = session.View;
            if (!repeat)
                Choose(null);
            else
            {
                if (type == Kind.Airfield)
                    airfieldSite = Battle.AirfieldNearHQ(view);
                UpdateCursor();
            }
        }
        Notify(error ?? $"{type.Info().Name} in Auftrag gegeben");
    }

    private void RecheckPointer()
    {
        cursor = GetViewport().GetMousePosition();
        RearmEdge();
    }

    private void UpdateCursor(bool fieldOnly=false, bool cameraMoved=false)
    {
        hover = OnMap(cursor) ? Pick(cursor) : new Cell(-1, -1);
        if (Battle.EnemyTrench(Location,Player,hover) && !previewTrench.Contains(hover))
            previewTrench = Battle.TrenchSection(Location,Player,hover);
        troops.Preview(view, blueprint, hover, plotStart);
        if (fieldOnly) RefreshField(cameraMoved);
        else hud.QueueRedraw();
    }

    private void GiveOrder(Cell target, bool attackBuilding = false)
    {
        CancelPlot();
        string result = session.Command(target,attackBuilding);
        var after=session.View;
        ConfirmOrder(after);
        view = after;
        if (session.Selection.Any(id => view.Own.Any(p => p.Id == id && p.RepairOrder != null && p.Target == target)))
            result = "Reparatur beauftragt";
        playtest?.Record(view.Tick,attackBuilding ? "AttackBuilding" : "Command",session.Selection,result,target);
        Notify(result);
    }

    private void ExitHouse(Piece unit)
    {
        var site = unit.Cell;
        foreach (var cell in new[] { site with { Y=site.Y+1 }, site with { X=site.X-1 },
            site with { X=site.X+1 }, site with { Y=site.Y-1 } })
        {
            if (!view.Board.Open(cell) || view.Own.Concat(view.Contacts).Any(p=>p.Occupies(cell) && p.Kind!=Kind.Biplane))
                continue;
            GiveOrder(cell);
            return;
        }
        Notify("Alle Ausgänge belegt");
    }

    private void SetPosture(Posture preference)
    {
        Choose(null);
        string? error = session.Submit(new(PlayerAction.Posture,(int)preference,Units:[..session.Selection]));
        RecordInput(view.Tick,$"Posture {preference}",session.Selection,error ?? "OK");
        view = session.View;
        Notify(error ?? $"Haltung   {preference.Label()}");
    }

    internal void PrepareHelp()
    {
        zKey = ZKey.Up;
        CancelTactical();
        drag = null;
        lineDrag = null;
    }

    private void Pause()
    {
        if (Connection!=null) leaveMenu=true;
        else session.Match.Paused = true;
        ShowActions();
    }

    private static bool HasCommandModifier(InputEventKey key) => key.MetaPressed || key.CtrlPressed || key.AltPressed;

    public override void _UnhandledInput(InputEvent input)
    {
        if (SoundOpen || tabSeconds!=null && TacticalInput(input)) return;
        if (PlannerOpen)
        {
            PlannerInput(input);
            return;
        }
        if (input is InputEventWithModifiers modifiers)
        {
            shiftDown=modifiers.ShiftPressed;
            altDown=modifiers.AltPressed;
            if (input is InputEventKey mod && mod.Keycode is Key.Shift or Key.Alt)
            {
                if (mod.Keycode==Key.Shift) shiftDown=mod.Pressed;
                else altDown=mod.Pressed;
                markers.QueueRedraw();
            }
        }
        if (PlatoonShortcut(input)) return;
        if (!leaveMenu && !session.Match.Paused && !session.Ended && AutonomyInput(input))
            return;
        if (input is InputEventKey { Pressed: true, Echo: false } key)
        {
            // Only group shortcuts use these modifiers. In particular, a
            // system shortcut must not also train a unit or dismantle a site.
            if (HasCommandModifier(key))
            {
                int slot=(int)key.Keycode-(int)Key.Key1;
                if (!Stopped && !key.CtrlPressed && key.MetaPressed!=key.AltPressed && slot>=0 && slot<Session.GroupCount)
                    UseGroup(slot,key.MetaPressed,key.ShiftPressed,false);
                return;
            }
            hud.QueueRedraw();
            if (Inspecting && key.Keycode is Key.Escape or Key.Enter or Key.Space)
            {
                EndInspection();
                return;
            }
            if (key.Keycode == Key.R)
            {
                if (!key.ShiftPressed) RequestRestart();
                return;
            }
            if (key.Keycode==Key.Tab && TacticalInput(input)) return;
            if (key.Keycode==Key.Escape && expanded!=null)
            {
                expanded = null;
                hud.QueueRedraw();
                return;
            }
            if (!Stopped && key.Keycode == Key.Escape && SelectedBuilding != null)
            {
                CloseBuilding();
                return;
            }
            if (key.Keycode == Key.Escape && (blueprint != null || drag != null || Targeting))
            {
                DiscardPlot();
                return;
            }
            if (key.Keycode is Key.Space or Key.Escape && !session.Ended)
            {
                if (session.Match.Paused || leaveMenu)
                    Resume();
                else
                    Pause();
                return;
            }
            if (Stopped)
                return;
            if (key.Keycode is Key.Enter or Key.KpEnter && VisibleAirfieldSite is Cell site)
            {
                PlaceBuilding(Kind.Airfield, site, false);
                return;
            }
            if (key.Keycode == Key.E && SelectedOccupant is Piece occupant)
            {
                ExitHouse(occupant);
                return;
            }
            if (CommandKey(key))
                return;
            if (key.Keycode is Key.Backspace or Key.Delete && session.Selection.Count == 1)
            {
                int id = session.Selection.Single();
                string? error = session.DismantleSelected();
                RecordInput(view.Tick,"Dismantle",[id],error ?? "OK");
                if (error == null)
                    view = session.View;
                Notify(error ?? "Bau entfernt");
            }
            if (key.Keycode == Key.N)
                BuildCard(key.ShiftPressed ? Kind.Factory : Kind.Barracks);
            if (key.Keycode == Key.B)
                BuildCard(Kind.Balloon);
            if (key.Keycode is Key.O or Key.Y)
                BuildCard(key.Keycode==Key.O ? Kind.Officer : Kind.Medic);
            if (key.Keycode == Key.P)
                BuildCard(Kind.Pioneer);
            if (key.Keycode is Key.K or Key.L or Key.A)
                SetPosture(key.Keycode == Key.K ? Posture.Kneel : key.Keycode == Key.L ? Posture.Prone : Posture.Auto);
            if (key.Keycode == Key.W)
                BuildCard(Kind.Wire);
            if (key.Keycode == Key.H)
                Center(blueprint == Kind.Airfield && airfieldSite is Cell strip ? strip : Location.Base(Player));
            if (key.Keycode == Key.Q)
                SelectMobile();
            if (key.Keycode is >= Key.Key0 and <= Key.Key9)
                BuildCard(NumberKeys[(int)key.Keycode-(int)Key.Key0]);
        }
        if (Stopped && !Inspecting)
            return;
        if (input is InputEventMouseMotion motion)
        {
            bool overField = OnMap(cursor) && OnMap(motion.Position);
            cursor = motion.Position;
            if (motion.ButtonMask==0)
                RearmEdge();
            else
                StopEdge();
            if (motion.ButtonMask.HasFlag(MouseButtonMask.Middle) && (Inspecting || OnMap(cursor)))
            {
                if (motion.ShiftPressed)
                    RotateMap(motion.Relative.X * .006f);
                else
                    DragMap(-motion.Relative*.55f);
            }
            UpdateCursor(fieldOnly:overField);
        }
        if (input is InputEventPanGesture pan)
        {
            if (!Inspecting && InSidebar(pan.Position))
            {
                scrollDelta += pan.Delta.Y;
                if (Mathf.Abs(scrollDelta)>=1)
                {
                    ScrollSidebar((int)scrollDelta);
                    scrollDelta %= 1;
                    hud.QueueRedraw();
                }
            }
            else if (Inspecting || OnMap(pan.Position))
            {
                cursor = pan.Position;
                if (pan.ShiftPressed)
                    RotateMap(pan.Delta.X * .028f);
                else
                    ScrollTrackpad(pan.Delta);
            }
        }
        if (input is InputEventMagnifyGesture pinch && pinch.Factor > 0 && (Inspecting || OnMap(pinch.Position)))
            RequestZoom(-Mathf.Log(pinch.Factor)*.5f,pinch.Position);
        if (input is InputEventMouseButton button)
        {
            cursor = button.Position;
            UpdateCursor();
            if (button.Pressed)
                MouseDown(button);
            else if (button.ButtonIndex == MouseButton.Left && lineDrag is Vector2 origin)
            {
                lineDrag = null;
                bool mini = MiniMap.HasPoint(origin);
                var end = PlotHover;
                if (mini==MiniMap.HasPoint(cursor) && origin.DistanceTo(cursor)>(mini ? 1 : 3) &&
                    end!=plotStart && view.Board.Contains(end))
                {
                    if (blueprint is Kind type && type.Barrier())
                        PlaceBuilding(type,end,button.ShiftPressed);
                    else
                        PlotPoint(end);
                }
            }
            else if (button.ButtonIndex == MouseButton.Left && drag is Vector2 start)
            {
                drag = null;
                messageTime = 0;
                if (start.DistanceTo(cursor) > 6)
                {
                    var rect = new Rect2(start, cursor - start).Abs().Intersection(FieldArea);
                    session.Select(view.Own.Where(p => p.Kind.Mobile() && p.Ready(view.Tick) &&
                        rect.HasPoint(Marker(p))).Select(p => p.Id), button.ShiftPressed);
                }
                else if (OnMap(cursor))
                {
                    var selected = AtCursor(view.Own);
                    if (selected==null && !button.ShiftPressed && CanOrderAssault)
                    {
                        Notify(IssueOrder(Participants(UnitScope.Ground),OrderKind.Assault,point:hover));
                        view = session.View;
                        routes.Clear();
                    }
                    else
                        SelectPiece(selected,button.ShiftPressed);
                }
            }
            // Releasing the minimap click alone is not a request to pan.
            if (!button.Pressed && button.ButtonMask==0 && trip==null)
                RearmEdge();
            hud.QueueRedraw();
        }
    }

    private void MouseDown(InputEventMouseButton button)
    {
        if (button.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
        {
            if (!Inspecting && !OnMap(cursor))
            {
                if (InSidebar(cursor))
                    ScrollSidebar(button.ButtonIndex == MouseButton.WheelUp ? -1 : 1);
                return;
            }
            float amount = button.ButtonIndex == MouseButton.WheelUp ? -.08f : .08f;
            RequestZoom(amount * button.Factor,cursor);
            return;
        }
        StopCamera();
        if (Inspecting)
        {
            if (button.ButtonIndex == MouseButton.Left && ResultsButton.HasPoint(cursor))
                EndInspection();
            return;
        }
        bool right = button.ButtonIndex == MouseButton.Right || button.ButtonIndex == MouseButton.Left && button.CtrlPressed;
        if (!right && button.ButtonIndex != MouseButton.Left)
            return;
        if (right && (blueprint != null || Targeting))
        {
            DiscardPlot();
            return;
        }
        if (right && button.ShiftPressed && AtCursor(view.Own) is { Kind:Kind.Officer } leader)
        {
            EnlistAt(leader.Id);
            return;
        }
        if (!right && Exercise!=null && SlowButton.HasPoint(cursor))
        {
            slow = !slow;
            if (slow) session.Attempt!.Assist();
            hud.QueueRedraw();
            return;
        }
        if (!right && CanSwitch && SideButton.HasPoint(cursor))
        {
            SwitchSide();
            return;
        }
        if (BuildingMenuClick(right,button.DoubleClick) || TrainingClick(right) || PanelClick(button,right) ||
            OrderClick(right) || OfficerClick(right))
            return;
        if (!right && AutonomyButton.HasPoint(cursor))
        {
            ToggleAutonomy();
            return;
        }
        if (ZoneAt(cursor) is int zone)
        {
            if (right)
                Issue(ButtonFor(OrderKind.Capture) with { Scope=UnitScope.Ground },zone);
            else if (MiniMap.HasPoint(cursor))
                MapTrip(Location.Zones[zone].Cell);
            else
                Center(Location.Zones[zone].Cell);
            return;
        }
        if (!right && KeyButton.HasPoint(cursor))
        {
            Help?.Invoke();
            return;
        }
        if (PauseButton.HasPoint(cursor))
        {
            Pause();
            return;
        }
        if (MiniMap.HasPoint(cursor))
        {
            var cell = MiniCell();
            if (Targeting)
                PlotPoint(cell);
            else if (right)
                GiveOrder(cell,button.AltPressed);
            else
                MapTrip(cell);
            return;
        }
        if (!right && SelectedOccupant is Piece occupant && ExitHouseButton.HasPoint(cursor))
        {
            ExitHouse(occupant);
            return;
        }
        if (ShowStances && SelectedOccupant == null && !right)
            for (int i = 0; i < Stances.Length; i++)
                if (StanceButton(i).HasPoint(cursor))
                {
                    SetPosture(Stances[i].Mode);
                    return;
                }
        if (!OnMap(cursor))
            return;
        if (!right && HoveredPlatoon is int number)
            PickPlatoon(number,button.ShiftPressed,button.DoubleClick);
        else if (Targeting)
            PlotPoint(PlotHover);
        else if (blueprint is Kind type)
            PlaceBuilding(type,hover,button.ShiftPressed);
        else if (right)
            GiveOrder(RightPoint(),button.AltPressed);
        else
            drag = cursor;
    }

    private System.Collections.Immutable.ImmutableArray<Cell> previewTrench = [];
    private bool TrenchHover => !Stopped && blueprint==null && assisting==null && plotting is null or OrderKind.Assault && drag==null &&
        Battle.EnemyTrench(Location,Player,hover);
    private bool SelectedAttacker(Piece p) => plotList==UnitScope.Artillery
        ? p.Kind.Artillery() && session.Selection.Contains(p.Id) && p.Commandable(view.Tick)
        : Commands.Assault.Contains(p.Id);
    private bool CanOrderAssault => TrenchHover && (plotList==UnitScope.Artillery
        ? view.Own.Any(SelectedAttacker) : Commands.Assault.Count>0);
    private bool InTrenchRange(Piece p) => !p.Kind.Artillery() ||
        previewTrench.Any(c=>p.Stats.Reaches(p.Cell,c));

    private bool CanAttackHouses => view.Own.Any(p =>
        p.Stats.Power > 0 && p.Ready(view.Tick) && session.Selection.Contains(p.Id));

    private Cell? HouseAtCursor()
    {
        if (!OnMap(cursor))
            return null;
        foreach (var member in view.Own.Concat(view.Contacts))
            if (member.Garrisoned && Screen(member.Cell).Y >= Header-Pixels*.2f &&
                OccupantBadge(member,session.Selection.Contains(member.Id)).HasPoint(cursor))
                return member.Cell;
        if (overhead)
            return view.Houses.ContainsKey(hover) ? hover : null;
        // At an oblique angle the front windows can project onto the next
        // row. Test the occupied facade before falling back to the tile.
        foreach (var member in view.Own.Concat(view.Contacts))
        {
            if (!member.Garrisoned)
                continue;
            var offset = (cursor-Screen(member.Cell))/Pixels;
            if (Mathf.Abs(offset.X) < .41f && offset.Y is > -.32f and < .17f)
                return member.Cell;
        }
        if (view.Houses.ContainsKey(hover))
            return hover;
        Cell? hit = null;
        float best = .45f * Pixels;
        foreach (var (cell, hp) in view.Houses)
        {
            if (hp == 0)
                continue;
            var delta = cursor - Screen(cell);
            float top = hp*3 <= Buildings.HouseHealth ? .31f : .63f;
            float distance = new Vector2(delta.X, delta.Y+Pixels*top*.62f).Length();
            if (distance < best)
            {
                hit = cell;
                best = distance;
            }
        }
        return hit;
    }

    internal Rect2 FieldArea => new(LeftEdge,Header,Size.X-LeftEdge,BottomEdge-Header);
    private bool OnMap(Vector2 p) => FieldArea.HasPoint(p) &&
        (Inspecting || !FoldButton.HasPoint(p) && !MenuArea.HasPoint(p) && !OverBuildingMenu(p));
    internal Vector2 Screen(Cell cell) => camera.UnprojectPosition(new(cell.X, view.Ground(cell), cell.Y));
    internal Vector2 Marker(Piece p) => camera.UnprojectPosition(troops.Position(p, view));

    private Piece? AtCursor(System.Collections.Generic.IEnumerable<Piece> units)
    {
        if (!OnMap(cursor))
            return null;
        if (HouseAtCursor() is Cell cell && view.Occupant(cell) is Piece member &&
            units.Any(p => p.Id == member.Id))
            return member;
        // The envelope projects several tiles away from its mooring at shallow zoom.
        float Distance(Piece p)
        {
            if (p.Garrisoned)
                return float.MaxValue;
            if (p.Flight != null)
                return Marker(p).DistanceTo(cursor);
            if (p.Kind != Kind.Balloon)
            {
                var feet=Marker(p);
                float body=(feet - new Vector2(0, overhead ? 0 : Pixels * .18f)).DistanceTo(cursor);
                // During a passage the other squad's torso can lie over the
                // selection ring. A click at either squad's feet picks it too.
                return p.Kind.GroundTroop() ? Mathf.Min(body,feet.DistanceTo(cursor)) : body;
            }
            // Project the tilted long axis of the envelope into this view.
            var center = troops.Position(p, view);
            var at = camera.UnprojectPosition(center);
            var axis = camera.UnprojectPosition(center + new Vector3(1, .161f, 0)) - at;
            var delta = (cursor - at).Rotated(-axis.Angle());
            float hull = new Vector2(delta.X * .57f / Mathf.Max(.38f, axis.Length() / Pixels),
                delta.Y * 1.56f).Length();
            return Mathf.Min(hull, Screen(p.Cell).DistanceTo(cursor));
        }
        return units.Where(p => !p.Underground(view.Tick) && (p.Flight == null || p.Ready(view.Tick)))
            .Select(p => (Unit: p, Distance: Distance(p)))
            .Where(item => item.Distance < Pixels * (item.Unit.Flight is { OnGround: true } ? .296f : .59f)
                || item.Unit.Occupies(hover) && item.Unit.Flight == null && item.Unit.Kind != Kind.Balloon)
            .OrderBy(item => item.Distance).FirstOrDefault().Unit;
    }

    private Vector3 GroundPoint(Vector2 position, bool detail = false) =>
        landscape.Intersect(camera.ProjectRayOrigin(position),camera.ProjectRayNormal(position),detail);

    private Cell Pick(Vector2 position)
    {
        var board = Location.Board;
        bool construction = blueprint is Kind building && !building.Mobile();
        var point = GroundPoint(position,!construction);
        int column = Mathf.RoundToInt(point.X), row = Mathf.RoundToInt(point.Z);
        var best = board.Contains(new(column,row)) ? new Cell(column,row) : new Cell(-1,-1);
        if (construction) return best;
        // A bank can obscure the floor at shallow angles. Keep a direct
        // click on a cell marker reliable, including after a breach.
        float distance = Pixels*.14f;
        for (int x = column - 2; x <= column + 2; x++)
        for (int y = row - 2; y <= row + 2; y++)
        {
            var cell = new Cell(x, y);
            if (!board.Contains(cell))
                continue;
            float current = position.DistanceTo(Screen(cell));
            if (current < distance)
            {
                best = cell;
                distance = current;
            }
        }
        return best;
    }
}
