using Godot;
using Redoubt;
using System;
using Side = Redoubt.Side;

public partial class Main : Node3D
{
    private readonly Camera3D camera = new() { Projection = Camera3D.ProjectionType.Orthogonal, Size = 14 };
    private readonly Control hud = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
    private Session session = null!;
    private double elapsed;
    private string message = "";

    private static Match Create() => new(new Board(17, 11, [new(8, 3), new(8, 4), new(8, 6), new(8, 7)]),
        [new Zone(new(6, 3)), new Zone(new(10, 7))],
        [new(1, Side.Blue, new(1, 3)), new(2, Side.Blue, new(1, 7)), new(3, Side.Blue, new(1, 5)),
         new(4, Side.Gold, new(15, 3)), new(5, Side.Gold, new(15, 7)), new(6, Side.Gold, new(15, 5))], 240, 4);

    public override void _Ready()
    {
        session = new Session(Create, Side.Blue, Difficulty.Normal);
        AddChild(camera);
        camera.Position = new Vector3(8, 16, 16);
        camera.LookAt(new Vector3(8, 0, 5));
        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-55, -30, 0), ShadowEnabled = true });
        var board = session.View.Board;
        for (int x = 0; x < board.Width; x++)
        for (int y = 0; y < board.Height; y++)
        {
            bool open = board.Open(new Cell(x, y));
            var mesh = new BoxMesh { Size = new Vector3(.98f, open ? .1f : .9f, .98f) };
            mesh.Material = new StandardMaterial3D { AlbedoColor = new Color(open ? "707952" : "433729") };
            AddChild(new MeshInstance3D { Mesh = mesh, Position = new Vector3(x, -.05f, y) });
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
            var hit = new Plane(Vector3.Up, 0).IntersectsRay(camera.ProjectRayOrigin(button.Position),
                camera.ProjectRayNormal(button.Position));
            if (hit is not Vector3 point)
                return;
            var cell = new Cell(Mathf.RoundToInt(point.X), Mathf.RoundToInt(point.Z));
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

    private Vector2 Screen(Cell cell) => camera.UnprojectPosition(new Vector3(cell.X, 0, cell.Y));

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
        Text(message, new(24, size.Y - 56));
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
