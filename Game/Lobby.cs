using Godot;
using Redoubt;
using System;
using System.Linq;
using System.Text;
using Side = Redoubt.Side;

public partial class Lobby : Control
{
    private readonly Button[] places = new Button[2];
    private readonly Button[] sides = new Button[2];
    private readonly Button[] levels = new Button[3];
    private readonly Texture2D[] previews = new Texture2D[2];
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
    private Scenario Map => Somme.Maps[location];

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
        places[0] = Choice("Beaumont-Hamel", 138, 269, 213, () => Choose(0));
        places[1] = Choice("Pozières", 383, 437, 146, () => Choose(1));
        sides[0] = Choice("Alliierte", 682, 464, 249, () => SetSide(Side.Blue));
        sides[1] = Choice("Deutsches Reich", 941, 464, 249, () => SetSide(Side.Gold));
        foreach (var level in Enum.GetValues<Difficulty>())
        {
            int index = (int)level;
            levels[index] = Choice(level.ToString(), 682 + 173 * index, 583, 162, () =>
            {
                difficulty = level;
                Refresh();
            });
        }
        start = Choice("Partie starten   →", 682, 697, 508, Start);
        start.Size = new(508, 60);
        start.AddThemeFontSizeOverride("font_size", 21);
        start.AddThemeStyleboxOverride("normal", Box(accent));
        start.AddThemeColorOverride("font_color", ink);
        start.AddThemeColorOverride("font_focus_color", ink);
        var notices = Choice("Lizenzen", 1090, 24, 100, ShowLicenses);
        notices.AddThemeStyleboxOverride("normal", Box(ink));
        notices.AddThemeColorOverride("font_color", paper);
        Refresh();
        places[0].GrabFocus();
        var args = OS.GetCmdlineUserArgs();
        if (args.Contains("--benchmark"))
        {
            Choose(args.Contains("--pozieres") ? 1 : 0);
            Callable.From(Start).CallDeferred();
        }
        else if (args.Contains("--abnahme"))
            _ = VerifyExport();
    }

    private void ShowLicenses()
    {
        var window = new AcceptDialog { Title = "Lizenzen", OkButtonText = "Schließen" };
        var content = new TextEdit
        {
            Editable = false, WrapMode = TextEdit.LineWrappingMode.Boundary,
            Text = LicenseText(), CustomMinimumSize = new Vector2(620, 420)
        };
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
        static string Read(string name)
        {
            using var stream = typeof(Lobby).Assembly.GetManifestResourceStream(name)!;
            using var reader = new System.IO.StreamReader(stream);
            return reader.ReadToEnd();
        }

        var text = new StringBuilder("Redoubt\n").AppendLine(Read("RedoubtLicense"));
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
        return text.AppendLine(Read("DotnetNotices")).ToString();
    }

    private void LayoutPanel()
    {
        panel.Position = (Size - panel.Size) * .5f;
        QueueRedraw();
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (!Visible || input is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click)
            return;
        for (int i = 0; i < places.Length; i++)
        {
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

    private static StyleBoxFlat Box(Color fill, int border = 0) => new()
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

    private void Refresh()
    {
        Highlight(places, location);
        Highlight(sides, (int)side);
        Highlight(levels, (int)difficulty);
        start.Disabled = Map.Zones.Count != 2 || previews[location] == null;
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

    private void Start()
    {
        if (start.Disabled || game != null)
            return;
        panel.Hide();
        Hide();
        game = new Main { Location = Map, Player = side, Level = difficulty };
        game.Back += Return;
        GetParent().AddChild(game);
    }

    private void Return()
    {
        if (game == null)
            return;
        game.QueueFree();
        game = null;
        Show();
        panel.Show();
        start.GrabFocus();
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
        MapArt();
        Label("REDOUBT", 55, 85, 52, ink, true);
        Label("Somme 1916", 58, 126, 28, ink);
        Label("Schauplatz auf der Karte wählen", 57, 728, 18, ink, true);
        string area = Map.IsVillage ? "im Dorf" : "am Hang";
        Label($"Halte A und B {area} und sammle in 90 Sekunden", 57, 755, 16, ink);
        Label("mehr Punkte als der Gegner.", 57, 776, 16, ink);
        Label("SOMME   /   FRANKREICH", 682, 58, 15, accent, true);
        Label(Map.Name, 682, 111, 38, light, true);
        Label(Map.Date, 682, 143, 18, paper);
        if (previews[location] is Texture2D preview)
            panel.DrawTextureRectRegion(preview, new Rect2(682, 166, 508, 150), new Rect2(0, 110, 768, 226));
        Paragraph(Map.Introduction, 682, 346, 17, light);
        Label("Seite", 682, 449, 19, light, true);
        Label(Map.Unit(side), 682, 535, 16, paper);
        Label("Schwierigkeit", 682, 568, 19, light, true);
        string hint = difficulty switch
        {
            Difficulty.Leicht => "Reagiert langsam und wählt Ziele für jeden Trupp einzeln.",
            Difficulty.Normal => "Koordiniert die Trupps und verteilt sie auf beide Zonen.",
            _ => "Plant voraus und reagiert sofort auf Veränderungen."
        };
        Paragraph(start.Disabled ? "Kartendaten fehlen. Bitte anderen Ort wählen." : hint, 682, 657, 16, paper);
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
        Label("N", 539, 75, 17, ink, true);
        panel.DrawColoredPolygon([new(546, 83), new(555, 121), new(546, 114), new(537, 121)], ink);
        for (int i = 0; i < places.Length; i++)
        {
            var at = places[i].Position + new Vector2(-19, 22);
            panel.DrawCircle(at, 13, paper);
            panel.DrawCircle(at, 9, i == location ? new Color("993f29") : ink);
            if (i == location)
                panel.DrawArc(at, 17, 0, Mathf.Tau, 48, new Color("993f29"), 2, true);
        }
    }
}
