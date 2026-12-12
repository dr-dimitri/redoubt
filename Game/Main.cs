using Godot;
using Redoubt;
using System;
using Side = Redoubt.Side;

public partial class Main : Node3D
{
    private readonly Camera3D camera = new() { Projection = Camera3D.ProjectionType.Orthogonal, Size = 18 };
    private readonly Control hud = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
    private Session session = null!;
    private double elapsed;
    private string message = "";

    private Scenario scenario = Somme.Beaumont;

    public override void _Ready()
    {
        var args = OS.GetCmdlineUserArgs();
        scenario = Array.IndexOf(args, "--pozieres") >= 0 ? Somme.Pozieres : Somme.Beaumont;
        var player = Array.IndexOf(args, "--deutsch") >= 0 ? Side.Gold : Side.Blue;
        session = new Session(scenario.Create, player, Difficulty.Normal);
        AddChild(camera);
        camera.Position = new Vector3(11, 20, 21);
        camera.LookAt(new Vector3(11, 0, 7));
        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-55, -30, 0), ShadowEnabled = true });
        var board = session.View.Board;
        for (int x = 0; x < board.Width; x++)
        for (int y = 0; y < board.Height; y++)
        {
            bool open = board.Open(new Cell(x, y));
            var cell = new Cell(x, y);
            float elevation = scenario.Elevation(cell);
            var mesh = new BoxMesh { Size = new Vector3(.98f, open ? 1f : 1.9f, .98f) };
            mesh.Material = new StandardMaterial3D { AlbedoColor = new Color(scenario.Terrain(cell) switch
            {
                '=' => "c2ad8d", '~' or 'v' => "564435", _ => open ? "707952" : "433729"
            }) };
            AddChild(new MeshInstance3D { Mesh = mesh, Position = new Vector3(x, elevation - .5f, y) });
        }
        AddChild(hud);
        hud.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        hud.Draw += DrawHud;
    }

    public override void _Process(double delta)
    {
        if (session.Match.Paused || session.Match.Finished)
            return;
        elapsed += delta;
        while (elapsed >= Session.StepSeconds)
        {
            elapsed -= Session.StepSeconds;
            session.Step();
            hud.QueueRedraw();
        }
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (input is InputEventKey { Pressed: true, Echo: false } key)
        {
            switch (key.Keycode)
            {
                case Key.R:
                    session.Restart();
                    elapsed = 0;
                    message = "";
                    break;
                case Key.Space:
                    session.Match.Paused = !session.Match.Paused;
                    break;
                case Key.S:
                    message = session.Command(null);
                    break;
            }
        }
        if (input is InputEventMouseButton { Pressed: true } button && !session.Match.Paused && !session.Match.Finished)
        {
            var cell = Pick(button.Position);
            if (button.ButtonIndex == MouseButton.Left)
            {
                session.Select(cell, button.ShiftPressed);
                message = $"{session.Selection.Count} ausgewählt";
            }
            if (button.ButtonIndex == MouseButton.Right)
                message = session.Command(cell);
        }
        hud.QueueRedraw();
    }

    private Vector2 Screen(Cell cell) => camera.UnprojectPosition(new Vector3(cell.X, scenario.Elevation(cell), cell.Y));

    private Cell Pick(Vector2 position)
    {
        var board = scenario.Board;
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
        foreach (var zone in view.Zones)
            hud.DrawArc(Screen(zone.Cell), 29, 0, Mathf.Tau, 48, Colors.Gold, 4, true);
        foreach (var squad in view.Own)
        {
            var at = Screen(squad.Cell);
            if (session.Selection.Contains(squad.Id))
            {
                hud.DrawArc(at, 21, 0, Mathf.Tau, 40, Colors.White, 2, true);
                if (squad.Target is Cell target)
                    hud.DrawDashedLine(at, Screen(target), Colors.White, 2);
            }
            Token(at, squad.Energy, squad.Rest, true);
        }
        foreach (var contact in view.Contacts)
            Token(Screen(contact.Cell) + new Vector2(16, 0), contact.Energy, contact.Rest, false);

        var time = TimeSpan.FromSeconds(view.Remaining * Session.StepSeconds);
        Text($"REDOUBT     {time:mm\\:ss}      Eigene Punkte {view.Score}     Gegner {view.RivalScore}     {session.Difficulty}", new(25, 38), 22);
        Text("Klick  Auswählen     ⇧  Mehrfachwahl     Rechtsklick  Bewegen     S  Halt     Leertaste  Pause     R  Neustart", new(24, size.Y - 24));
        Text($"{scenario.Name}   ·   {scenario.Unit(session.Player)}     {message}", new(24, size.Y - 56));
        if (session.Match.Finished || session.Match.Paused)
        {
            string result = session.Match.Finished ? $"{view.Outcome}   ·   Zeit abgelaufen   {view.Score} : {view.RivalScore}" : "Pause";
            Text(result, size / 2 - new Vector2(220, 0), 26);
        }
    }

    private void Token(Vector2 at, int energy, int rest, bool own)
    {
        var color = own ? Colors.LightSkyBlue : Colors.OrangeRed;
        if (own)
            hud.DrawCircle(at, 12, color);
        else
            hud.DrawRect(new Rect2(at - Vector2.One * 10, Vector2.One * 20), color);
        hud.DrawRect(new Rect2(at.X - 12, at.Y - 18, 24, 4), Colors.Black);
        hud.DrawRect(new Rect2(at.X - 12, at.Y - 18, 24f * energy / Squad.Capacity, 4), color);
        if (rest > 0)
            Text("Erholung", at + new Vector2(-30, 25), 14);
    }
}
