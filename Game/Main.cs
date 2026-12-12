using Godot;
using Redoubt;
using System;
using System.Linq;
using System.Threading.Tasks;
using Side = Redoubt.Side;

public partial class Main : Node3D
{
    private readonly Camera3D camera = new() { Projection = Camera3D.ProjectionType.Orthogonal, Size = 18 };
    private readonly Control hud = new() { Name = "Control", MouseFilter = Control.MouseFilterEnum.Ignore };
    private Session session = null!;
    internal Session Current => session;
    private Troops troops = null!;
    private Vector3 focus = new(11, .45f, 7);
    private double elapsed;
    private string message = "";

    public Scenario Location { get; init; } = Somme.Beaumont;
    public Side Player { get; init; }
    public Difficulty Level { get; init; }
    public event Action? Back;
    private bool briefing = true;
    private readonly HBoxContainer actions = new();

    public override void _Ready()
    {
        var args = OS.GetCmdlineUserArgs();
        session = new Session(Location.Create, Player, Level);
        session.Match.Paused = true;
        AddChild(camera);
        Aim();
        AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-42, -50, 0), ShadowEnabled = true, LightEnergy = 1.15f,
            LightColor = new Color("ffe6bc"), DirectionalShadowMaxDistance = 60,
            ShadowBias = .025f, ShadowNormalBias = .4f
        });
        AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = new Color("252922"),
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color("d2e1ff"),
                AmbientLightEnergy = .57f
            }
        });
        new Landscape(Location).Build(this);
        troops = new Troops(this);
        AddChild(hud);
        hud.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        hud.Draw += DrawHud;
        hud.AddChild(actions);
        actions.Alignment = BoxContainer.AlignmentMode.Center;
        actions.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center);
        actions.OffsetLeft = -310;
        actions.OffsetRight = 310;
        actions.OffsetTop = 67;
        actions.OffsetBottom = 112;
        actions.AddThemeConstantOverride("separation", 13);
        ShowActions();
        if (args.Contains("--benchmark"))
        {
            actions.Hide();
            _ = MeasureRendering();
        }
    }

    private void ShowActions()
    {
        foreach (Node child in actions.GetChildren())
        {
            actions.RemoveChild(child);
            child.QueueFree();
        }
        bool stopped = session.Match.Paused || session.Match.Finished;
        actions.Visible = stopped;
        hud.QueueRedraw();
        if (!stopped)
            return;
        if (!session.Match.Finished)
            ActionButton(briefing ? "Losspielen" : "Fortsetzen", Resume);
        if (!briefing)
            ActionButton("Neu starten", Restart);
        ActionButton("Zur Auswahl", () => Back?.Invoke());
        actions.GetChild<Button>(0).GrabFocus();
    }

    private void ActionButton(string title, Action action)
    {
        var button = new Button { Text = title, CustomMinimumSize = new Vector2(158, 44) };
        button.Pressed += action;
        actions.AddChild(button);
    }

    private void Resume()
    {
        briefing = false;
        session.Match.Paused = false;
        ShowActions();
    }

    private void Restart()
    {
        session.Restart();
        elapsed = 0;
        message = "";
        camera.Size = 18;
        focus = new Vector3(11, .45f, 7);
        Aim();
        Resume();
    }

    private async Task MeasureRendering()
    {
        session.Match.Paused = true;
        var first = session.View.Own[0].Cell;
        foreach (float size in new float[] { 18, 10, 5 })
        {
            focus = new Vector3(first.X, .5f, first.Y);
            camera.Size = size;
            Aim();
            var times = new double[60];
            ulong previous = Time.GetTicksUsec();
            for (int i = -15; i < times.Length; i++)
            {
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                ulong now = Time.GetTicksUsec();
                if (i >= 0)
                    times[i] = (now - previous) / 1000.0;
                previous = now;
            }
            Array.Sort(times);
            int visible = session.View.Own.Count(s => camera.IsPositionInFrustum(
                new Vector3(s.Cell.X, Location.Elevation(s.Cell), s.Cell.Y)));
            GD.Print($"{Location.Name} {GetWindow().Size}, Zoom {size}, Trupps {visible}, Median {times[30]:F2} ms, P95 {times[56]:F2} ms");
        }
        GetTree().Quit();
    }

    private void Aim()
    {
        float limit = Mathf.Max(0, 9.5f - camera.Size / 2);
        focus.X = Mathf.Clamp(focus.X, 11 - limit * 1.35f, 11 + limit * 1.35f);
        focus.Z = Mathf.Clamp(focus.Z, 7 - limit, 7 + limit);
        camera.Position = focus + new Vector3(0, 20, 14);
        camera.LookAt(focus);
        hud.QueueRedraw();
    }

    private void Pan(Vector2 shift)
    {
        float scale = camera.Size / GetViewport().GetVisibleRect().Size.Y;
        focus += new Vector3(shift.X * scale, 0, shift.Y * scale * 1.22f);
        Aim();
    }

    private void Zoom(float factor, Vector2 center)
    {
        float before = camera.Size;
        camera.Size = Mathf.Clamp(before * factor, 5, 18);
        Pan((center - GetViewport().GetVisibleRect().Size / 2) * (before / camera.Size - 1));
    }

    public override void _Process(double delta)
    {
        troops.Update(Location, session, delta);
        if (session.Match.Paused || session.Match.Finished)
            return;
        var movement = Input.GetVector("ui_left", "ui_right", "ui_up", "ui_down");
        if (movement != Vector2.Zero)
            Pan(movement * (float)delta * 650);
        elapsed += delta;
        while (elapsed >= Session.StepSeconds)
        {
            elapsed -= Session.StepSeconds;
            session.Step();
            hud.QueueRedraw();
            if (session.Match.Finished)
            {
                ShowActions();
                break;
            }
        }
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (input is InputEventKey { Pressed: true, Echo: false } shortcut)
        {
            if (shortcut.Keycode == Key.R)
                Restart();
            if (shortcut.Keycode is Key.Space or Key.Escape && !session.Match.Finished)
            {
                if (session.Match.Paused)
                    Resume();
                else
                {
                    session.Match.Paused = true;
                    ShowActions();
                }
                return;
            }
        }
        if (session.Match.Paused || session.Match.Finished)
            return;
        if (input is InputEventMouseMotion motion && motion.ButtonMask.HasFlag(MouseButtonMask.Middle))
            Pan(-motion.Relative);
        if (input is InputEventPanGesture pan)
            Pan(pan.Delta * 24);
        if (input is InputEventMagnifyGesture pinch && pinch.Factor > 0)
            Zoom(1 / pinch.Factor, pinch.Position);
        if (input is InputEventKey { Pressed: true, Echo: false, Keycode: Key.S })
            message = session.Command(null);
        if (input is InputEventMouseButton { Pressed: true } button)
        {
            if (button.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
            {
                float amount = button.ButtonIndex == MouseButton.WheelUp ? -.13f : .13f;
                Zoom(1 + amount * button.Factor, button.Position);
                return;
            }
            var cell = Pick(button.Position);
            if (button.ButtonIndex == MouseButton.Left && !button.CtrlPressed)
            {
                session.Select(cell, button.ShiftPressed);
                message = $"{session.Selection.Count} ausgewählt";
            }
            if (button.ButtonIndex == MouseButton.Right || button.ButtonIndex == MouseButton.Left && button.CtrlPressed)
                message = session.Command(cell);
        }
        hud.QueueRedraw();
    }

    internal Vector2 Screen(Cell cell) => camera.UnprojectPosition(new Vector3(cell.X, Location.Elevation(cell), cell.Y));

    private Cell Pick(Vector2 position)
    {
        var board = Location.Board;
        var best = new Cell(-1, -1);
        float distance = GetViewport().GetVisibleRect().Size.Y / camera.Size * .71f;
        for (int x = 0; x < board.Width; x++)
        for (int y = 0; y < board.Height; y++)
        {
            var cell = new Cell(x, y);
            float current = position.DistanceTo(Screen(cell));
            if (current < distance)
            {
                best = cell;
                distance = current;
            }
        }
        return best;
    }

    private void Text(string text, Vector2 position, int size = 18)
    {
        var font = ThemeDB.FallbackFont;
        hud.DrawStringOutline(font, position, text, HorizontalAlignment.Left, -1, size, 5, Colors.Black);
        hud.DrawString(font, position, text, HorizontalAlignment.Left, -1, size, Colors.White);
    }

    private void DrawHud()
    {
        var view = session.View;
        var size = GetViewport().GetVisibleRect().Size;
        var ink = new Color("18201ff5");
        var gold = new Color("edca80");
        var blue = new Color("91d9ea");
        var red = new Color("ef926d");
        float pixels = size.Y / camera.Size;
        for (int i = 0; i < view.Zones.Length; i++)
        {
            var zone = view.Zones[i].Cell;
            var center = Screen(zone);
            bool mine = view.Own.Any(s => s.Cell == zone);
            bool enemy = view.Contacts.Any(c => c.Cell == zone);
            var color = mine == enemy ? gold : mine ? blue : red;
            float radius = pixels * .54f;
            hud.DrawArc(center, radius, 0, Mathf.Tau, 64, color, 3, true);
            string label = i == 0 ? "A" : "B";
            if (mine && enemy)
                label += "  geteilt";
            var origin = center + new Vector2(-14, radius + 5);
            hud.DrawRect(new Rect2(origin, new Vector2(label.Length == 1 ? 28 : 91, 24)), ink);
            Text(label, origin + new Vector2(8, 18), 15);
        }

        foreach (var squad in view.Own)
        {
            var at = Screen(squad.Cell);
            bool selected = session.Selection.Contains(squad.Id);
            if (selected && squad.Target is Cell target && target != squad.Cell)
            {
                hud.DrawDashedLine(at, Screen(target), Colors.White, 2);
                hud.DrawArc(Screen(target), 8, 0, Mathf.Tau, 24, Colors.White, 2, true);
            }
            Token(at, squad.Energy, squad.Rest, true, selected);
        }
        foreach (var contact in view.Contacts)
            Token(Screen(contact.Cell), contact.Energy, contact.Rest, false, false);

        var time = TimeSpan.FromSeconds(Math.Ceiling(view.Remaining * Session.StepSeconds));
        hud.DrawRect(new Rect2(0, 0, size.X, 60), ink);
        hud.DrawLine(new(0, 60), new(size.X, 60), gold, 2);
        Text(Location.Name, new(24, 38), 23);
        Text($"Eigene Punkte   {view.Score}", new(size.X / 2 - 260, 37));
        Text(time.ToString(@"mm\:ss"), new(size.X / 2 - 33, 39), 25);
        Text($"Gegner   {view.RivalScore}", new(size.X / 2 + 95, 37));
        Text(session.Difficulty.ToString(), new(size.X - 106, 37));
        hud.DrawRect(new Rect2(0, size.Y - 82, size.X, 82), ink);
        Text($"{Location.Unit(session.Player)}      {message}", new(24, size.Y - 51), 19);
        Text("Klick   Auswahl      ⇧   Mehrfachwahl      Rechtsklick   Ziel      S   Halt      Pfeile   Kamera      Scrollen   Zoom      Leertaste   Pause      R   Neustart", new(24, size.Y - 18), 15);
        if (actions.Visible)
        {
            string result = session.Match.Finished ? $"{view.Outcome}   ·   Zeit abgelaufen   {view.Score} : {view.RivalScore}" : "Pause";
            hud.DrawRect(new Rect2(size / 2 - new Vector2(345, 144), new Vector2(690, 288)), ink);
            if (briefing)
                result = $"{Location.Name}   ·   {Location.Date}";
            var width = ThemeDB.FallbackFont.GetStringSize(result, fontSize: 26).X;
            Text(result, size / 2 + new Vector2(-width / 2, -88), 26);
            if (briefing)
            {
                Text("Wähle einen Trupp mit Linksklick. Rechtsklick setzt das Ziel.", size / 2 + new Vector2(-292, -41));
                Text("Halte A oder B allein für einen Punkt pro Sekunde.", size / 2 + new Vector2(-292, -10));
                Text("Nach 90 Sekunden gewinnt die Seite mit den meisten Punkten.", size / 2 + new Vector2(-292, 21));
            }
            else
                Text(Location.Unit(Player), size / 2 + new Vector2(-210, -10));
        }
    }

    private void Token(Vector2 at, int energy, int rest, bool own, bool selected)
    {
        float scale = GetViewport().GetVisibleRect().Size.Y / camera.Size;
        var color = own ? new Color("91d9ea") : new Color("ef926d");
        if (own)
            hud.DrawArc(at, scale * .37f, 0, Mathf.Tau, 40, selected ? Colors.White : color, selected ? 4 : 2, true);
        else
            hud.DrawRect(new Rect2(at - Vector2.One * scale * .31f, Vector2.One * scale * .62f), color, false, 2);
        var marker = at + new Vector2(own ? -16 : 16, -scale * .62f - 8);
        hud.DrawRect(new Rect2(marker.X - 14, marker.Y, 28, 7), Colors.Black);
        hud.DrawRect(new Rect2(marker.X - 12, marker.Y + 2, 24f * energy / Squad.Capacity, 3), color);
        if (rest > 0)
            Text("Erholung", marker + new Vector2(-28, -5), 14);
    }
}
