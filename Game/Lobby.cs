using Godot;
using Redoubt;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Side = Redoubt.Side;

public partial class Lobby : Control
{
    private readonly Button[] places = new Button[Somme.PracticeMaps.Count];
    private ulong frontDeadline;
    private readonly Button[] sides = new Button[2];
    private readonly Button[] levels = new Button[3];
    private readonly Button[] modes = new Button[5];
    private readonly Button[] autonomy = new Button[4];
    private readonly Texture2D[] previews = new Texture2D[Somme.PracticeMaps.Count];
    private readonly Texture2D[] trenchPreviews = new Texture2D[2];
    private Texture2D Preview => campaign ? ChapterPreview : (trenches ? trenchPreviews : previews)[location];
    private readonly Control panel = new() { Size = new Vector2(1280, 800) };
    private readonly Color ink = new("202b2b");
    private readonly Color paper = new("e1d3b1");
    private readonly Color accent = new("e8bb73");
    private readonly Color light = new("f7f0dd");
    private readonly FontVariation bold = new() { VariationEmbolden = .65f };
    private Button start = null!;
    private int location;
    private Side side;
    private Difficulty difficulty = Difficulty.Normal;
    private Main? game;
    private Button exercise => modes[2];
    private bool practice, trenches;
    private Autonomy defaultAutonomy = Autonomy.Support;
    private bool limitFrames;
    private const int DefaultFps = 30;
    private OptionButton frameRate = null!;
    private int activeFps = DefaultFps;
    private double activity;
    private double nextRefresh;
    private bool highResolution;
    private ulong quitDeadline;
    private Scenario Map => campaign ? Stage.Map : (practice ? Somme.PracticeMaps : trenches ? Somme.TrenchMaps : Somme.Maps)[location];

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        bold.BaseFont = ThemeDB.FallbackFont;
        AddChild(panel);
        panel.Draw += Paint;
        Resized += LayoutPanel;
        LayoutPanel();
        previews[0] = GD.Load<Texture2D>("res://Beaumont.png");
        previews[1] = GD.Load<Texture2D>("res://Pozieres.png");
        previews[2] = GD.Load<Texture2D>("res://LaBoisselle.png");
        previews[3] = GD.Load<Texture2D>("res://Longueval.png");
        previews[4] = GD.Load<Texture2D>("res://Serre.png");
        trenchPreviews[0] = GD.Load<Texture2D>("res://Beaumont-Graeben.png");
        trenchPreviews[1] = GD.Load<Texture2D>("res://Pozieres-Graeben.png");
        places[0] = Choice("Beaumont-Hamel", 138, 269, 213, () => Choose(0));
        places[1] = Choice("Pozières", 383, 437, 146, () => Choose(1));
        places[2] = Choice("La Boisselle", 277, 493, 164, () => Choose(2));
        places[3] = Choice("Longueval", 437, 543, 146, () => Choose(3));
        places[4] = Choice("Serre", 124, 183, 125, () => Choose(4));
        modes[0] = Choice("HQ-Gefecht", 46, 646, 154, () => SetMode(0));
        modes[1] = Choice("Grabenherrschaft", 209, 646, 201, () => SetMode(1));
        modes[2] = Choice("Üben", 419, 646, 154, () => SetMode(2));
        modes[3] = Choice("Wechselnde Front",46,698,255,()=>SetMode(3));
        modes[4] = Choice("Kampagne · Die Somme",312,698,261,()=>SetMode(4));
        SetupCampaign();
        SetupBook();
        SetupIntro();
        sides[0] = Choice("Alliierte", 682, 416, 249, () => SetSide(Side.Blue));
        sides[1] = Choice("Deutsches Reich", 941, 416, 249, () => SetSide(Side.Gold));
        foreach (var level in Enum.GetValues<Difficulty>())
        {
            int index = (int)level;
            levels[index] = Choice(level.ToString(), 682 + 172 * index, 502, 164, () =>
            {
                difficulty = level;
                practice = false;
                book = false;
                Refresh();
            });
        }
        foreach (var level in Enum.GetValues<Autonomy>())
        {
            int i = (int)level;
            var button = Choice(level.Title(),682+129*i,621,121,() => { defaultAutonomy=level; Refresh(); });
            button.AddThemeFontSizeOverride("font_size",15);
            autonomy[i] = button;
        }
        var keys = Choice("Tasten  F1",990,86,98,ToggleKeys);
        keys.AddThemeFontSizeOverride("font_size",15);
        keys.AddThemeStyleboxOverride("normal",Box(new Color("374746")));
        SetupKeys();
        SetupSound();
        SetupPolicy();
        start = Choice("Partie starten   →", 682, 697, 221, Start);
        start.Size = new(221, 60);
        SetupNetwork();
        GetTree().AutoAcceptQuit = false;
        GetWindow().CloseRequested += RequestQuit;
        var quit = Choice("Beenden", 1086, 697, 104, RequestQuit);
        quit.Size = new(104, 60);
        quit.AddThemeStyleboxOverride("normal", Box(new Color("3c4c49")));
        start.AddThemeFontSizeOverride("font_size", 21);
        start.AddThemeStyleboxOverride("normal", Box(accent));
        start.AddThemeColorOverride("font_color", ink);
        start.AddThemeColorOverride("font_focus_color", ink);
        var notices = Choice("Lizenzen", 460, 24, 114, ShowLicenses);
        notices.AddThemeStyleboxOverride("normal", Box(ink));
        notices.AddThemeColorOverride("font_color", paper);
        Refresh();
        places[0].GrabFocus();
        var args = OS.GetCmdlineUserArgs();
#if DEBUG
        if (args.Contains("--netzwerktest"))
        {
            _ = CheckNetwork();
            return;
        }
#endif
#if TOOLS
        if (args.Contains("--einheitenbilder"))
        {
            _ = RenderUnitPictures.Run(this);
            return;
        }
#endif
        // Keep the player's frame pacing for idle and practice measurements.
        limitFrames = RenderingServer.RenderLoopEnabled && DisplayServer.GetName() != "headless" &&
            !args.Any(a=>a is "--bedienung" or "--spiele" or "--la-boisselle" or "--uebungskarten") &&
            (!args.Contains("--benchmark") || args.Contains("--uebung") || args.Contains("--leerlauf"));
        SetupFrameRate(!sounds.IsTest && !args.Contains("--anzeigetest"));
        WakeDisplay();
        GetWindow().FocusEntered += WakeDisplay;
        GetWindow().SizeChanged += WakeDisplay;
        DisplayOptions();
        if (args.Contains("--sommetest")) _ = CheckSomme();
        else if (args.Contains("--pakettest")) _ = CheckPackage();
        else if (args.Contains("--bedienung")) _ = CheckControls();
        else if (args.Contains("--ki-test")) _ = CheckPolicy();
        else if (args.Contains("--spiele")) _ = CheckExercises();
        else if (args.Contains("--la-boisselle") || args.Contains("--uebungskarten"))
            _ = CheckPracticeMaps();
        else if (args.Contains("--benchmark"))
        {
            practice = args.Contains("--uebung");
            bool front = args.Contains("--front");
            trenches = !practice && (args.Contains("--graeben") || front);
            if (front)
            {
                difficulty = Difficulty.Schwer;
                if (!args.Contains("--grabenfilm"))
                    frontDeadline = Time.GetTicksMsec()+60_000;
            }
            Choose(args.Contains("--pozieres") ? 1 : 0);
            if (front && args.Contains("--serre"))
            {
                SetMode(2);
                book=true;
                chapter=Array.FindIndex(LessonBook.Entries.ToArray(),e=>e.Id==LessonBook.Mass);
                lessonMode=LessonMode.Challenge;
                defaultAutonomy=Autonomy.Independent;
                unbound=args.Contains("--frei");
                Refresh();
            }
            _ = BenchmarkWindow();
        }
        else if (args.Contains("--abnahme"))
            _ = VerifyExport();
        else if (args.Contains("--beendentest"))
            _ = CheckQuit();
        else if (args.Contains("--anzeigetest"))
            _ = CheckDisplay();
    }

    public override void _Process(double delta)
    {
        if (quitDeadline!=0)
        {
            if (IsFullscreen(GetWindow()))
            {
                if (Time.GetTicksMsec()<quitDeadline) return;
                GD.PushWarning("macOS hat das Verlassen des Vollbilds nicht rechtzeitig bestätigt.");
            }
            GetTree().Quit();
            return;
        }
        // --fixed-fps can advance the menu clock much faster than the macOS
        // full-screen transition. The watchdog always measures wall time.
        if (frontDeadline!=0 && Time.GetTicksMsec()>=frontDeadline)
        {
            GD.PrintErr("Fronttest nach 60 s ohne vollständige Bildausgabe abgebrochen.");
            GetTree().Quit(1);
            return;
        }
        if (accept.Visible && link is { ApprovalExpired:true })
            ResetNetwork("Bestätigung abgelaufen. Verbindung geschlossen.");
        if (audition!=null && (sampleLeft-=delta)<=0) StopSample();
        if (!limitFrames)
            return;
        bool focused = GetWindow().HasFocus();
        bool active = focused && activity > 0;
        activity = Math.Max(0, activity - delta);
        // Poll input independently of drawing. Main presents every simulation
        // step. Even a stopped match or a menu gets a periodic refresh.
        int polls = !focused ? 12 : active ? activeFps : 30;
        if (Engine.MaxFps != polls)
            Engine.MaxFps = polls;
        if (RenderingServer.RenderLoopEnabled) nextRefresh = .5;
        nextRefresh -= delta;
        RenderingServer.RenderLoopEnabled = active || nextRefresh <= 0;
    }

    private static bool IsFullscreen(Window window) =>
        window.Mode is Window.ModeEnum.Fullscreen or Window.ModeEnum.ExclusiveFullscreen;

    private void RequestQuit()
    {
        if (quitDeadline!=0) return;
        var window = GetWindow();
        if (!OperatingSystem.IsMacOS() || !IsFullscreen(window) || DisplayServer.GetName()=="headless")
        {
            GetTree().Quit();
            return;
        }
        // Quitting inside a fullscreen Space can strand its last frame on macOS.
        // Setting Window.Mode in Godot 4.8 reports Windowed immediately. Ask
        // NSWindow directly so Godot updates Mode in windowDidExitFullScreen.
        quitDeadline = Time.GetTicksMsec()+2500;
        window.GuiDisableInput = true;
        game?.SetProcess(false);
        game?.ResetSounds();
        var handle = DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle, window.GetWindowId());
        SendWindowAction((nint)handle, RegisterSelector("toggleFullScreen:"), 0);
    }

    [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint="sel_registerName")]
    private static extern nint RegisterSelector(string name);

    [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint="objc_msgSend")]
    private static extern void SendWindowAction(nint window, nint selector, nint sender);

    private void WakeDisplay()
    {
        if (!limitFrames || !GetWindow().HasFocus()) return;
        // A simulation step can start motion after the lobby has skipped this frame.
        activity = .6;
        RenderingServer.RenderLoopEnabled = true;
        if (Engine.MaxFps != activeFps) Engine.MaxFps = activeFps;
    }

    private void SetupFrameRate(bool persist)
    {
        const string file = "user://anzeige.cfg";
        // The network test exits setup before creating the display controls.
        frameRate = new OptionButton();
        frameRate.Position = new(1096,86);
        frameRate.Size = new(94,45);
        frameRate.MouseDefaultCursorShape = CursorShape.PointingHand;
        frameRate.TooltipText = "Maximale Bildrate. Weniger Bilder sparen Rechenleistung. Das Spieltempo bleibt gleich.";
        var background = Box(new Color("374746"));
        background.ContentMarginLeft = 8;
        frameRate.AddThemeStyleboxOverride("normal",background);
        frameRate.AddThemeFontSizeOverride("font_size",15);
        panel.AddChild(frameRate);
        foreach (int fps in new[] { 30, 40, 60 })
            frameRate.AddItem($"{fps} FPS",fps);
        if (persist)
        {
            using var config = new ConfigFile();
            if (config.Load(file)==Error.Ok)
            {
                int saved = config.GetValue("Anzeige","FPS",DefaultFps).AsInt32();
                if (frameRate.GetItemIndex(saved)>=0) activeFps = saved;
            }
        }
        frameRate.Select(frameRate.GetItemIndex(activeFps));
        frameRate.ItemSelected += index =>
        {
            activeFps = frameRate.GetItemId((int)index);
            WakeDisplay();
            if (!persist) return;
            using var config = new ConfigFile();
            config.SetValue("Anzeige","FPS",activeFps);
            if (config.Save(file)!=Error.Ok) GD.PushWarning("Bildrate konnte nicht gespeichert werden");
        };
    }

    private void DisplayOptions()
    {
        var window = GetWindow();
        window.MinSize = new Vector2I(1024, 640);
        var selector = new OptionButton
        {
            Position = new(990, 12), Size = new(200, 40), FitToLongestItem=false,
            MouseDefaultCursorShape = CursorShape.PointingHand,
            TooltipText = "Bildschirmgröße  ·  F11 für Vollbild"
        };
        var field = Box(new("374746"));
        field.ContentMarginLeft = 10;
        field.ContentMarginRight = 10;
        selector.AddThemeStyleboxOverride("normal", field);
        selector.AddThemeFontSizeOverride("font_size", 15);
        panel.AddChild(selector);
        var modes = new List<Vector2I>();
        void RefreshModes()
        {
            UpdateScale();
            selector.Clear();
            modes.Clear();
            var bounds = DisplayServer.ScreenGetUsableRect(window.CurrentScreen).Size;
            selector.AddItem(window.Mode == Window.ModeEnum.Fullscreen
                ? $"Vollbild   {window.Size.X} × {window.Size.Y}" : "Vollbild   ·   Nativ");
            foreach (var size in new Vector2I[] { new(3024, 1964), new(2880, 1800), new(2560, 1600),
                         new(1920, 1200), new(1512, 982), new(1280, 800), new(1024, 640) })
            {
                if (size.X > bounds.X || size.Y + 40 > bounds.Y)
                    continue;
                modes.Add(size);
                selector.AddItem($"Fenster   {size.X} × {size.Y}");
            }
            if (window.Mode == Window.ModeEnum.Windowed)
            {
                if (!modes.Contains(window.Size))
                {
                    modes.Add(window.Size);
                    selector.AddItem($"Fenster   {window.Size.X} × {window.Size.Y}");
                }
                selector.Select(modes.IndexOf(window.Size) + 1);
            }
        }
        selector.ItemSelected += async index =>
        {
            if (index == 0)
            {
                window.Mode = Window.ModeEnum.Fullscreen;
                return;
            }
            var size = modes[(int)index - 1];
            window.Mode = Window.ModeEnum.Windowed;
            // macOS completes the native full-screen transition asynchronously.
            for (int i = 0; i < 120 && window.Mode != Window.ModeEnum.Windowed; i++)
                await Frame();
            window.Size = size;
            window.MoveToCenter();
        };
        window.SizeChanged += RefreshModes;
        RefreshModes();
    }

    public override void _Input(InputEvent input)
    {
        WakeDisplay();
        if (pairing.Visible)
        {
            if (input is InputEventKey { Pressed:true,Echo:false,Keycode:Key.Escape })
            {
                CloseNetwork();
                GetViewport().SetInputAsHandled();
            }
            return;
        }
        if (game?.RestartInput(input)==true)
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (HandleSound(input) || HandleKeys(input))
            return;
        if (input is InputEventKey { Pressed: true, Echo: false, Keycode: Key.F11 })
        {
            var window = GetWindow();
            window.Mode = window.Mode == Window.ModeEnum.Fullscreen
                ? Window.ModeEnum.Windowed : Window.ModeEnum.Fullscreen;
            GetViewport().SetInputAsHandled();
        }
    }

    // Keep these revisions in sync with THIRD_PARTY_NOTICES.md when upgrading the binaries.
    private static readonly (string Name, string Url)[] MplSources =
    [
        ("Eigen · ONNX Runtime 1.23.2", "https://github.com/eigen-mirror/eigen/tree/1d8b82b0740839c0de7f1242a3585e3390ff5f33"),
        ("CA-Zertifikate · Godot 4.8", "https://github.com/godotengine/godot/blob/4.8-stable/thirdparty/certs/ca-bundle.crt")
    ];

    private void ShowLicenses()
    {
        var window = new AcceptDialog { Title = "Lizenzen", OkButtonText = "Schließen" };
        var content = new VBoxContainer { CustomMinimumSize = new Vector2(620, 420) };
        content.AddThemeConstantOverride("separation", 10);
        var links = new HBoxContainer();
        links.AddThemeConstantOverride("separation", 18);
        links.AddChild(new Label { Text = "Quellcode (MPL 2.0)" });
        foreach (var (name, url) in MplSources)
        {
            var link = new LinkButton { Text = name, Uri = url, TooltipText = url };
            link.AddThemeColorOverride("font_color", accent);
            links.AddChild(link);
        }
        content.AddChild(links);
        var notices = new TextEdit
        {
            Editable = false, WrapMode = TextEdit.LineWrappingMode.Boundary,
            Text = LicenseText(), SizeFlagsVertical = SizeFlags.ExpandFill
        };
        notices.AddThemeColorOverride("font_readonly_color", light);
        content.AddChild(notices);
        window.AddChild(content);
        AddChild(window);
        window.VisibilityChanged += () =>
        {
            if (!window.Visible)
                window.QueueFree();
        };
        window.PopupCenteredRatio(.8f);
    }

    private static string LicenseText()
    {
        static string Read(string name, bool runtime=false)
        {
            var assembly=runtime ? typeof(Redoubt.Inference.Policy).Assembly : typeof(Lobby).Assembly;
            using var stream = assembly.GetManifestResourceStream(name)!;
            using var reader = new System.IO.StreamReader(stream);
            return reader.ReadToEnd();
        }

        var text = new StringBuilder("Redoubt\n").AppendLine(Read("RedoubtLicense"));
        text.AppendLine("Höhenraster Beaumont-Hamel und Pozières · bearbeitet und interpoliert")
            .AppendLine("© IGN (France), RGE ALTI® · Datenstand bis 2024, Katalog vom 01.10.2026")
            .AppendLine("https://www.data.gouv.fr/datasets/rge-alti-r")
            .AppendLine("Licence Ouverte / Open Licence 2.0 · https://github.com/etalab/licence-ouverte/blob/master/LO.md");
        text.AppendLine().AppendLine(Read("Tonquellen"));
        text.AppendLine("\nQuellcode unter der Mozilla Public License 2.0");
        foreach (var (name, url) in MplSources)
            text.AppendLine(name).AppendLine(url);
        text.AppendLine();
        text.AppendLine("Godot Engine").AppendLine(Engine.GetLicenseText());
        foreach (var component in Engine.GetCopyrightInfo())
        {
            text.AppendLine(component["name"].AsString());
            foreach (var item in component["parts"].AsGodotArray())
            {
                var part = item.AsGodotDictionary();
                text.AppendLine(part["copyright"].ToString());
                text.AppendLine(part["license"].AsString());
            }
        }
        foreach (var license in Engine.GetLicenseInfo())
            text.AppendLine(license.Key.ToString()).AppendLine(license.Value.ToString());
        text.AppendLine("ONNX Runtime 1.23.2 · Microsoft").AppendLine(Read("OrtLicense",true))
            .AppendLine(Read("OrtNotices",true)).AppendLine($".NET {System.Environment.Version}");
        if (typeof(Lobby).Assembly.GetManifestResourceInfo("DotnetLicense")!=null)
            text.AppendLine(Read("DotnetLicense"));
        return text.AppendLine(Read("DotnetNotices")).ToString();
    }

    private void LayoutPanel()
    {
        panel.Position = (Size - panel.Size) * .5f;
        QueueRedraw();
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (pairing.Visible || soundShade.Visible || !Visible || book || input is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click)
            return;
        for (int i = 0; i < places.Length; i++)
        {
            if (!places[i].Visible) continue;
            var dot = panel.Position + places[i].Position + new Vector2(-19, 22);
            if (click.Position.DistanceTo(dot) <= 18)
            {
                Choose(i);
                places[i].GrabFocus();
                GetViewport().SetInputAsHandled();
            }
        }
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), ink);
    }

    internal static StyleBoxFlat Box(Color fill, int border = 0) => new()
    {
        BgColor = fill, BorderColor = new("efd299"),
        BorderWidthBottom = border, BorderWidthTop = border,
        BorderWidthLeft = border, BorderWidthRight = border,
        CornerRadiusTopLeft = 4, CornerRadiusTopRight = 4,
        CornerRadiusBottomLeft = 4, CornerRadiusBottomRight = 4
    };

    private Button Choice(string text, int x, int y, int width, Action action)
    {
        var button = new Button
        {
            Text = text, Position = new(x, y), Size = new(width, 45),
            MouseDefaultCursorShape = CursorShape.PointingHand
        };
        button.AddThemeFontSizeOverride("font_size", 17);
        button.AddThemeStyleboxOverride("hover", Box(new Color("f5d399")));
        button.AddThemeStyleboxOverride("pressed", Box(new Color("f9dea9")));
        button.AddThemeStyleboxOverride("focus", Box(Colors.Transparent, 3));
        button.AddThemeColorOverride("font_hover_color", ink);
        button.AddThemeColorOverride("font_pressed_color", ink);
        button.Pressed += action;
        panel.AddChild(button);
        return button;
    }

    private void Choose(int index)
    {
        location = index;
        Refresh();
    }

    private void SetSide(Side value)
    {
        side = value;
        Refresh();
    }

    private void SetMode(int mode)
    {
        practice = mode == 2;
        book = false;
        campaign = mode == 4;
        moving = mode == 3;
        trenches = mode == 1 || moving;
        if (campaign) missionIndex=Unlocked;
        Refresh();
    }

    private void Refresh()
    {
        if (!practice && location>=Somme.Maps.Count) location = 0;
        Highlight(places, location);
        Highlight(sides, (int)side);
        Highlight(levels, practice ? -1 : (int)difficulty);
        Highlight(modes,campaign ? 4 : moving ? 3 : practice ? 2 : trenches ? 1 : 0);
        Highlight(autonomy,(int)(book ? SelectedLesson.Start.Level : defaultAutonomy));
        bool trenchRules = book ? SelectedLesson.Map.TrenchVictory : Map.TrenchVictory;
        foreach (var level in Enum.GetValues<Autonomy>())
            autonomy[(int)level].TooltipText = level.Description(trenchRules,practice && !book);
        RefreshBook();
        RefreshIntro();
        RefreshCampaign();
        start.Text = campaign ? "Mission starten   →" : book ? "Aufgabe starten   →" : practice ? "Übung starten   →" : "Partie starten   →";
        network.Visible=!practice && !campaign;
        start.Size=new(network.Visible ? 221 : 390,60);
        start.Disabled = !book && (Map.Zones.Count != (Map.TrenchVictory ? 3 : 2) || Preview == null);
        panel.QueueRedraw();
    }

    private void Highlight(Button[] buttons, int selected)
    {
        for (int i = 0; i < buttons.Length; i++)
        {
            bool active = i == selected;
            buttons[i].AddThemeStyleboxOverride("normal", Box(active ? accent : new Color("374746")));
            buttons[i].AddThemeColorOverride("font_color", active ? ink : light);
            buttons[i].AddThemeColorOverride("font_focus_color", active ? ink : light);
        }
    }

    // Scale only the controls. Godot maps pointer events to the same canvas.
    private void UpdateScale()
    {
        var window = GetWindow();
        // Keep the 3D framebuffer and HUD at native resolution. On large
        // displays use the extra pixels for edge detection instead of a
        // second MSAA sample per pixel. Never switch modes during a zoom.
        bool dense = (long)window.Size.X*window.Size.Y>=4_000_000;
        if (highResolution!=dense)
        {
            highResolution = dense;
            window.Msaa3D = dense ? Viewport.Msaa.Disabled : Viewport.Msaa.Msaa2X;
            window.ScreenSpaceAA = dense ? Viewport.ScreenSpaceAAEnum.Fxaa : Viewport.ScreenSpaceAAEnum.Disabled;
            RenderingServer.EnvironmentSetSsaoQuality(dense ? RenderingServer.EnvironmentSsaoQuality.Low :
                RenderingServer.EnvironmentSsaoQuality.Medium, true,.5f,dense ? 1 : 2,50,300);
        }
        var design = game==null ? new Vector2I(1280,800) :
            window.Size.X<1400 || window.Size.Y<875 ? new Vector2I(1408,880) : new Vector2I(1664,1040);
        if (window.ContentScaleSize!=design)
            window.ContentScaleSize = design;
    }

    private void Start() => Launch(book ? SelectedLesson : null);

    private void Launch(Lesson? lesson,bool intro=false,DuelLink? connection=null)
    {
        if (quitDeadline!=0 || start.Disabled || game != null || pairing.Visible)
        {
            connection?.Dispose();
            return;
        }
        WakeDisplay();
        panel.Hide();
        Hide();
        introActive=intro;
        game = new Main { Connection=connection, Location = connection?.Settings.Map ?? lesson?.Map ?? Map,
            InitialSide = connection?.Player ?? side, Level = lesson?.Start.Opponent ?? difficulty,
            Practice = practice && lesson==null, Exercise = lesson,
            FrontMode = connection!=null ? connection.Settings.Mode==DuelMode.Front : moving && lesson==null, Stage = campaign && lesson==null ? Stage : null,
            InitialAutonomy = defaultAutonomy, Policy=policy, Preferences=preferences, Sounds=sounds };
        UpdateScale();
        game.NewLayout += seed => { Return(); variant=seed; Refresh(); Start(); };
        game.Help += ToggleKeys;
        if (limitFrames) game.Motion += WakeDisplay;
        game.OpenSound += ToggleSound;
        game.FinishMission = SaveCampaign;
        game.NextMission += () => { Return(); missionIndex++; Refresh(); Start(); };
        game.Back += Return;
        game.Quit += RequestQuit;
        GetParent().AddChild(game);
    }

    private void Return()
    {
        if (game == null)
            return;
        WakeDisplay();
        repeatIntro=introActive;
        if (game.Current.Attempt is { } run)
        {
            game.Current.Abort();
            if (run.Lesson.Start.Id==LessonBook.Mass) unbound=run.Lesson.Start.Unbound;
            if (run.Lesson.Start.Mode==LessonMode.Challenge)
                variant = run.Lesson.Start.Seed;
        }
        else if (game.Connection==null) defaultAutonomy = game.Current.View.DefaultAutonomy;
        game.Connection?.Dispose();
        policy.Bind(null);
        policyMenu.Refresh();
        game.ResetSounds();
        game.QueueFree();
        game = null;
        UpdateScale();
        Show();
        panel.Show();
        Refresh();
        (repeatIntro ? learn : start).GrabFocus();
    }

    private void MapTitle(Scenario map)
    {
        // Leave room for the help and frame-rate controls, also in the exercise book.
        int size = bold.GetStringSize(map.Name,fontSize:38).X>296 ? 33 : 38;
        Label(map.Name,682,111,size,light,true);
        Label(map.Date,682,143,18,paper);
    }

    private void Label(string text, float x, float y, int size, Color color, bool strong = false)
    {
        panel.DrawString(strong ? bold : ThemeDB.FallbackFont, new(x, y), text,
            HorizontalAlignment.Left, -1, size, color);
    }

    private void Paragraph(string text, int x, int y, int size, Color color)
    {
        panel.DrawMultilineString(ThemeDB.FallbackFont, new(x, y), text,
            HorizontalAlignment.Left, 510, size, -1, color);
    }

    private void Paint()
    {
        if (campaign) PaintCampaign();
        else if (book) PaintBook();
        else MapArt();
        Label("REDOUBT", 55, 85, 52, ink, true);
        Label(campaign ? "Die Somme" : book ? "Übungsheft" : "Somme 1916", 58, 126, 28, ink);
        panel.DrawRect(new Rect2(0,638,610,162),paper);
        panel.DrawLine(new(45,638),new(573,638),new Color("ac976f"),1.5f);
        if (moving)
        {
            Label("75 s pro Ziel. Halte den markierten Graben länger als der Gegner.",46,765,16,ink);
            Label("Das nächste Ziel erscheint 15 s vorher. Zwei Rundensiege zählen.",46,787,16,ink);
        }
        else if (campaign)
        {
            Label("Jeder Sieg öffnet die nächste Mission. Dein bestes Ergebnis bleibt.",46,768,16,ink);
        }
        else if (!practice)
        {
            Label(trenches ?
                "Besetze die Gräben A, B und C jeweils 10 Sekunden allein." :
                "Sichere A und B für mehr Nachschub und Baufläche.", 46, 765, 16, ink);
            Label(trenches ?
                $"Jeder Graben bringt 1 Punkt pro Sekunde. Ziel sind {Battle.VictoryScore} Punkte." :
                "Zerstöre das gegnerische Hauptquartier und schütze deins.", 46, 787, 16, ink);
        }
        Label(PolicyControls.Hint,682,686,14,paper);
        if (book) return;
        if (!campaign) Label(repeatIntro ? "Zwei Abschnitte   ·   Ohne Gegner" : "Geführt   ·   Ohne Computergegner",308,155,15,ink);
        MapTitle(Map);
        if (Preview is Texture2D preview)
            panel.DrawTextureRect(preview, new Rect2(682, 155, 508, 150), false);
        if (campaign)
        {
            Label(Stage.Objective,682,335,17,light,true);
            string hintText=Stage.Id switch
            {
                Chapter.Beaumont or Chapter.Pozieres => "Plane Verstärkung aus der Kaserne mit ein.",
                Chapter.Serre => "Klicke auf die Zugschilder, um deine Verbände auszuwählen.",
                Chapter.Longueval => "Jeder der beiden Trupps muss zuerst A erreichen.",
                _ => "Wähle einen Trupp. Halte den Zeiger über A für die Wegzeit."
            };
            Label(hintText,682,365,15,paper);
        }
        else Paragraph(Map.Introduction,682,329,16,light);
        Label(practice ? "Start" : "Seite", 682, 403, 18, light, true);
        Label(Map.Unit(side), 774, 403, 16, paper);
        Label(campaign && !Stage.Opponent ? "Etappe ohne Computergegner" : practice ? "Ohne Gegner   ·   Stufenwahl wechselt zum HQ-Gefecht" : "Gegner", 682, 491, 18, light, true);
        string hint = campaign ? Stage.Limit==0 ? "Finale   ·   Kein Zeitlimit" : $"Zeitlimit   {Stage.Limit} s   ·   Zwei optionale Sternziele" :
            moving ? "Der Computer kennt das nächste Ziel ab derselben Ankündigung wie du." : practice ? "Je drei Züge   ·   F3 wechselt die Seite   ·   Kein Zeitlimit" : difficulty switch
        {
            Difficulty.Leicht => "Plant in größeren Abständen und baut langsamer.",
            Difficulty.Normal => trenches ? "Verstärkt umkämpfte Gräben." : "Sichert Zonen und verteidigt das Hauptquartier.",
            _ => trenches ? "Plant nach Punktestand und reagiert auf Rückeroberungen." :
                "Verstärkt früh und konzentriert sich auf ein geschwächtes HQ."
        };
        Paragraph(start.Disabled ? "Kartendaten fehlen. Bitte anderen Ort wählen." : hint, 682, 571, 15, paper);
        Label("Autonomie der Bodentrupps",682,610,18,light,true);
        Label("Im Spiel ändern   F2",1034,610,15,paper);
    }

    private void MapArt()
    {
        panel.DrawRect(new Rect2(0, 0, 610, 800), paper);
        var contour = new Color("79593832");
        for (int x = 25; x < 610; x += 56)
            panel.DrawLine(new(x, 0), new(x, 800), new Color("6b6d5b29"));
        for (int y = 8; y < 800; y += 56)
            panel.DrawLine(new(0, y), new(610, y), new Color("6b6d5b29"));
        for (int line = 0; line < 48; line++)
        {
            var points = new Vector2[123];
            for (int i = 0; i < points.Length; i++)
            {
                float y = 170 + line * 10 + 25 * Mathf.Sin(i * .094f + line * .1f)
                    + 18 * Mathf.Cos(i * .19f - line * .08f) + 10 * Mathf.Sin(i * .36f + line * .14f);
                points[i] = new Vector2(i * 5, y);
            }
            panel.DrawPolyline(points, contour, line % 5 == 0 ? 1.6f : .8f, true);
        }
        var random = new Random(1916);
        for (int i = 0; i < 1800; i++)
        {
            var p = new Vector2(random.Next(608), random.Next(800));
            panel.DrawCircle(p, random.NextSingle() * 1.4f, new Color("6c4a2926"));
        }
        panel.DrawPolyline([new(345, 154), new(293, 199), new(280, 248), new(224, 317),
            new(231, 358), new(196, 408), new(147, 453), new(152, 506), new(101, 575), new(56, 687)],
            new Color("758f91"), 5, true);
        var road = new Color("92664b");
        panel.DrawPolyline([new(42, 675), new(114, 597), new(263, 514), new(366, 459), new(599, 339)], road, 3, true);
        panel.DrawPolyline([new(114, 597), new(106, 507), new(159, 415), new(117, 291), new(181, 184)], road, 2, true);
        panel.DrawPolyline([new(159, 415), new(234, 393), new(313, 390), new(366, 459)], road, 2, true);
        foreach (var town in new Vector2[] { new(114,597), new(313,390), new(117,291), new(366,459) })
            for (int n = 0; n < 20; n++)
                panel.DrawRect(new Rect2(town + new Vector2(random.Next(-17, 18), random.Next(-11, 12)), new(5, 4)), ink);
        Label("Albert", 128, 629, 18, ink);
        Label("Thiepval", 323, 376, 16, ink);
        Label("Ancre", 204, 447, 15, new Color("44656d"));
        Label("N", 542, 192, 17, ink, true);
        panel.DrawColoredPolygon([new(549, 200), new(558, 238), new(549, 231), new(540, 238)], ink);
        for (int i = 0; i < places.Length; i++)
        {
            if (!places[i].Visible) continue;
            var at = places[i].Position + new Vector2(-19, 22);
            panel.DrawCircle(at, 13, paper);
            panel.DrawCircle(at, 9, i == location ? new Color("993f29") : ink);
            if (i == location)
                panel.DrawArc(at, 17, 0, Mathf.Tau, 48, new Color("993f29"), 2, true);
        }
    }
}
