using Godot;
using Redoubt;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class Main
{
    private float Header => Exercise!=null ? 118 : Stage!=null || FrontMode ? 104 : 62;
    private const float Deck = 94;
    private float DeckTop => Size.Y-Deck;
    private readonly FontVariation interfaceFont = new() { VariationEmbolden = -.14f };
    private static readonly Color Ink = new("151e20");
    private static readonly Color Brass = new("e8bd78");
    private static readonly Color Ivory = new("f4eddc");
    private static readonly Color Muted = new("b2bbb0");
    private static readonly Color Mine = new("71dded");
    private static readonly Color Enemy = new("ff8865");
    private static readonly Color Hairline = new("636656");
    internal Rect2 MiniMap => new(8,DeckTop+6,Rail-16,Deck-12);
    internal Rect2 SideButton => Exercise==null ? new(Size.X*.5f+67,9,193,44) : new(Size.X-209,66,193,44);
    internal Rect2 KeyButton => new(Size.X-119,12,44,38);
    internal Rect2 AmmunitionArea => new(Size.X-266,5,142,52);
    private string AmmunitionHint => view.UnlimitedSupply ? "In der freien Übung ist die Artilleriemunition unbegrenzt." :
        $"Alle {Battle.DeliveryTicks/Battle.TicksPerSecond} s kommen {Battle.BaseAmmunitionDelivery} plus 1 je eigener Zone. " +
        $"Pro Schuss   ·   Leicht {Kind.Light.Info().AmmunitionCost}   ·   Feld {Kind.Field.Info().AmmunitionCost}" +
        $"   ·   Schwer {Kind.Heavy.Info().AmmunitionCost}";
    private Rect2 PauseButton => new(Size.X - 65, 12, 47, 38);
    private Rect2 DeckButton(float x,float width) => new(x,DeckTop+3,width,22);
    internal Rect2 Card(int index) => DeckCard(index,Roster.Construction.Count);
    private Rect2 DeckCard(int index,int columns)
    {
        float step = (Size.X-Rail-4)/columns;
        return new Rect2(Rail+index*step,DeckTop+28,step-5,Deck-33);
    }

    private Kind? CardAt(Vector2 point)
    {
        for (int i = 0; i < Roster.Construction.Count; i++)
            if (Card(i).HasPoint(point))
                return Roster.Construction[i];
        return null;
    }

    private void Text(string text, float x, float y, int size, Color color, bool center = false, float maxWidth = -1)
    {
        var font = interfaceFont;
        if (center)
            x -= font.GetStringSize(text, fontSize: size).X / 2;
        canvas.DrawString(font, new(Mathf.Round(x), Mathf.Round(y)), text, HorizontalAlignment.Left, maxWidth, size, color);
    }

    private void Fill(Rect2 rect, Color color) => canvas.DrawRect(rect, color);
    private void Frame(Rect2 rect, Color color, float width = 1) => canvas.DrawRect(rect, color, false, width*.73f,true);
    private void Line(Vector2 a, Vector2 b, Color color, float width = 1) => canvas.DrawLine(a, b, color, width, true);

    internal Rect2 ResultsButton => new(Size.X*.5f-112, Size.Y-71, 224, 44);

    // Opaque panels cover the outer edges. Keep a margin for
    // edge filtering and always shade the whole frame in views without HUD.
    private void UpdateGroundArea()
    {
        if (!hud.IsInsideTree()) return;
        var area = FieldArea.Grow(6);
        var size = Size;
        if (fieldRect.HasArea())
        {
            area = (GetViewport().GetFinalTransform()*hud.GetGlobalTransformWithCanvas())*area;
            area.Position -= fieldRect.Position;
            size = fieldRect.Size;
        }
        landscape.ShadeGround(!hud.Visible || Inspecting ? new(0,0,1,1) :
            new(area.Position.X/size.X,area.Position.Y/size.Y,area.End.X/size.X,area.End.Y/size.Y));
    }

    // Keep the draw list on a quiet field. Timers, progress bars and scenario
    // objectives still need updates even when pieces haven't changed.
    private bool HudChanged(BattleView previous) =>
        Exercise != null || Stage != null || FrontMode || view.Finished ||
        view.Training.Count + previous.Training.Count > 0 || view.Lines.Count + previous.Lines.Count > 0 ||
        view.Impacts.Length + previous.Impacts.Length > 0 ||
        view.Supply != previous.Supply || view.Income != previous.Income ||
        view.Ammunition != previous.Ammunition || !view.UnlimitedSupply && view.DeliverySeconds != previous.DeliverySeconds ||
        Location.TrenchVictory && (view.Score != previous.Score || view.RivalScore != previous.RivalScore ||
            lastCapture.Any(t => t > 0 && view.Tick - t == CaptureNoticeTicks)) ||
        !view.Control.SequenceEqual(previous.Control) || view.Breaches.Count != previous.Breaches.Count ||
        !view.Houses.SequenceEqual(previous.Houses) || !view.Wrecks.SequenceEqual(previous.Wrecks) ||
        !view.BunkerHits.SequenceEqual(previous.BunkerHits) ||
        !view.Captures.SequenceEqual(previous.Captures) || !view.Platoons.SequenceEqual(previous.Platoons) ||
        !view.Contacts.SequenceEqual(previous.Contacts) || !view.Own.SequenceEqual(previous.Own) ||
        view.Contacts.Any(p => p.Kind != Kind.HQ) ||
        view.Own.Any(p => p.ReadyAt >= view.Tick || p.MoveAt >= view.Tick || p.WarningUntil >= view.Tick ||
            p.GrenadeAt >= view.Tick || p.FireAt >= view.Tick || p.Firing(previous.Tick) ||
            p.Response != null || p.Assignment != null ||
            session.Selection.Contains(p.Id) && view.Stance(p) != previous.Stance(p));

    private void DrawTop()
    {
        float middle = Size.X / 2;
        Fill(new(0, 0, Size.X, Header), Ink);
        Fill(new(0, Header - 1, Size.X, 1), new("ad8d57"));
        Text(Location.Name, 22, 28, 20, Ivory);
        Text(Stage!=null ? $"Die Somme   /   Mission {(int)Stage.Id+1} von 5" :
            FrontMode ? $"Wechselnde Front   /   {Level}" : Exercise!=null ? $"Übungsheft   /   {ModeName}" : Location.TrenchVictory ? $"Grabenherrschaft   /   {ModeName}" :
            $"{Location.Date}    /    {ModeName}", 22, 49, 13, Muted);
        AutonomyStatus();
        void Health(Piece? hq, float x, Color tint, string title)
        {
            float percent = hq == null ? 0 : (float)hq.Health / hq.Stats.Health;
            float width = 202;
            if (x<AutonomyButton.End.X+12)
            {
                width -= AutonomyButton.End.X+12-x;
                x = AutonomyButton.End.X+12;
            }
            Text(title, x, 25, 14, tint);
            Text($"{Mathf.CeilToInt(percent * 100)} %", x + width-45, 25, 14, Ivory);
            Fill(new(x, 35, width, 7), new("364342"));
            Fill(new(x, 35, width * percent, 7), tint);
            for (int i = 1; i < 10; i++)
                Fill(new(x + width * i/10, 35, 1, 7), Ink);
        }
        DrawModeStrip();
        if (view.Front is { } front)
        {
            RoundScore(middle-278,Player,front);
            RoundScore(middle+129,Player.Other(),front);
        }
        else if (Stage?.Id is Chapter.Serre or Chapter.Beaumont)
        {
            Text("Deine Gräben   "+view.Control.Count(c=>c==Player),middle-273,37,16,Mine);
            Text("Gegner   "+view.Control.Count(c=>c==Player.Other()),middle+138,37,16,Enemy);
        }
        else if (Location.TrenchVictory)
            DrawScores(middle);
        else
            Health(view.Own.FirstOrDefault(p => p.Kind == Kind.HQ), middle - 273, Mine, "Eigenes HQ");
        if (session.Attempt is { } run)
            DrawLessonStrip(run);
        if (CanSwitch)
        {
            var button = SideButton;
            Fill(button,button.HasPoint(cursor) ? Hover : Slate);
            Frame(button,Brass);
            Text(Player==Redoubt.Side.Blue ? "Alliierte" : "Deutsches Reich",button.Position.X+11,button.Position.Y+18,15,Mine);
            Text("Seite wechseln",button.Position.X+11,button.Position.Y+35,13,Ivory);
            Text("F3",button.End.X-22,button.Position.Y+27,15,Brass,true);
        }
        else if (!Location.TrenchVictory)
            Health(view.Contacts.FirstOrDefault(p => p.Kind == Kind.HQ), middle + 71, Enemy, "Gegnerisches HQ");
        for (int i = 0; i < view.Control.Length; i++)
            HeaderObjective(i);
        float stock = Size.X - 394;
        float ammo = AmmunitionArea.Position.X;
        Text("NACHSCHUB", stock, 21, 12, Brass);
        Text("MUNITION", ammo, 21, 12, Brass);
        if (view.UnlimitedSupply)
        {
            Text("Unbegrenzt",stock,47,18,Ivory);
            Text("Unbegrenzt",ammo,47,18,Ivory);
        }
        else
        {
            Text(view.Supply.ToString(),stock,47,20,Ivory);
            Text($"+{view.Income} / s",stock+59,46,15,Brass);
            Text($"{view.Ammunition}/{Battle.MaxAmmunition}",ammo,47,20,
                view.Ammunition<Kind.Heavy.Info().AmmunitionCost ? Enemy : Ivory);
            Text($"+{view.AmmunitionDelivery} in {view.DeliverySeconds} s",ammo+65,46,13,Brass);
        }
        Fill(KeyButton,KeyButton.HasPoint(cursor) ? Hover : Slate);
        Frame(KeyButton,Hairline);
        Text("F1",KeyButton.GetCenter().X,37,16,Brass,true);
        Fill(PauseButton, PauseButton.HasPoint(cursor) ? new("46544f") : new("293636"));
        Frame(PauseButton, Hairline);
        for (int i = 0; i < 2; i++)
            Fill(new(Size.X - 49 + 10 * i, 23, 5, 16), Ivory);
    }

    private void Diamond(Vector2 p, float r, Color c)
    {
        Vector2[] path = [p + new Vector2(0, -r), p + new Vector2(r, 0), p + new Vector2(0, r),
            p + new Vector2(-r, 0), p + new Vector2(0, -r)];
        canvas.DrawColoredPolygon(path[..4], Ink);
        canvas.DrawPolyline(path, c, 1.65f, true);
    }

    private Color ZoneColor(int i) => view.Control[i] == null ? Brass : view.Control[i] == Player ? Mine : Enemy;

    // A soft low-resolution mask follows the same per-cell visibility as the simulation.
    private BattleView? fogView;
    private ImageTexture? fog;
    private bool[] visibility = [];
    private byte[] fogPixels = [];

    private void UpdateFog()
    {
        var board = Location.Board;
        const int border = 9;
        int w = board.Width + 2 * border, h = board.Height + 2 * border;
        if (fogView == null || !ReferenceEquals(fogView, view) && !view.SameObservers(fogView))
        {
            Color distant = new("181e1c"), hidden = new("11202773");
            if (fog == null)
            {
                // Only the outside apron fades into the environment.
                using var background = Image.CreateEmpty(w,h,false,Image.Format.Rgba8);
                background.Fill(distant);
                for (int ring=4; ring>=0; ring--)
                {
                    var area = new Rect2I(border-ring,border-ring,board.Width+2*ring,board.Height+2*ring);
                    background.FillRect(area,hidden.Lerp(distant,Mathf.SmoothStep(0,5,ring)));
                }
                fogPixels = background.GetData();
                visibility = new bool[board.Width*board.Height];
            }
            // Replace every playable alpha byte, including lost contacts,
            // before a single upload. The RGB channels never change.
            view.FillVisibility(visibility);
            byte shade = (byte)hidden.A8;
            for (int y=0; y<board.Height; y++)
            for (int x=0; x<board.Width; x++)
                fogPixels[4*((y+border)*w+x+border)+3] = visibility[y*board.Width+x] ? (byte)0 : shade;
            using var mask = Image.CreateFromData(w,h,false,Image.Format.Rgba8,fogPixels);
            if (fog == null)
            {
                fog = ImageTexture.CreateFromImage(mask);
                fogLayer.Texture = fog;
                fogLayer.Mesh = FogSurface(w,h,border);
            }
            else
                fog.Update(mask);
        }
        fogView = view;
    }

    private (Transform3D Camera, float Zoom, Vector2 Size) fogProjection;

    private void ProjectFog()
    {
        var projection = (camera.Transform,camera.Size,Size);
        if (projection == fogProjection) return;
        fogProjection = projection;
        // The camera is orthographic. Project the grade as well as the map
        // coordinates, including when a rotated hillside crosses the screen.
        Vector3 ScreenPoint(Vector3 p)
        {
            var point = camera.UnprojectPosition(p);
            return new(point.X,point.Y,0);
        }
        var origin = ScreenPoint(Vector3.Zero);
        fogMaterial.SetShaderParameter("world_to_screen", new Transform3D(
            ScreenPoint(Vector3.Right)-origin, ScreenPoint(Vector3.Up)-origin,
            ScreenPoint(Vector3.Back)-origin, origin));
        RenderingServer.CanvasItemSetCustomRect(fogLayer.GetCanvasItem(),true,new Rect2(Vector2.Zero,Size));
    }

    private ArrayMesh FogSurface(int w, int h, int border)
    {
        var vertices = new Vector2[(w+1)*(h+1)];
        var grades = new float[vertices.Length];
        var uv = new Vector2[vertices.Length];
        var indices = new int[w*h*6];
        int k = 0;
        for (int row=0; row<=h; row++)
        for (int column=0; column<=w; column++)
        {
            int i = row*(w+1)+column;
            float x = column-border-.5f, z = row-border-.5f;
            vertices[i] = new(x,z);
            grades[i] = Location.Grade(x,z);
            uv[i] = new((float)column/w,(float)row/h);
            if (row==0 || column==0) continue;
            int above = i-w-1;
            indices[k++] = above-1;
            indices[k++] = above;
            indices[k++] = i;
            indices[k++] = above-1;
            indices[k++] = i;
            indices[k++] = i-1;
        }
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Custom0] = grades;
        arrays[(int)Mesh.ArrayType.TexUV] = uv;
        arrays[(int)Mesh.ArrayType.Index] = indices;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays,flags:Landscape.ScalarAttribute);
        return mesh;
    }

    private void Tile(Cell cell, Color tint, bool hover)
    {
        Vector2 Corner(float dx, float dz)
        {
            float x = cell.X+dx, z = cell.Y+dz;
            return camera.UnprojectPosition(new(x,Location.Grade(x,z),z));
        }
        Vector2[] corners = [Corner(-.47f,-.47f), Corner(.47f,-.47f), Corner(.47f,.47f), Corner(-.47f,.47f)];
        if (!hover)
            canvas.DrawColoredPolygon(corners, new Color(tint, .17f));
        canvas.DrawPolyline([..corners, corners[0]], tint, hover ? 3 : 1, true);
    }

    private void DrawExits()
    {
        if (Pixels < 35)
            return;
        foreach (var cell in Location.Board.Ladders.Concat(view.Breaches).Distinct())
        {
            var p = Screen(cell) - new Vector2(0, .35f * Pixels + 7);
            if (!OnMap(p))
                continue;
            bool breached = view.Breaches.Contains(cell);
            var tint = breached ? Mine : Brass;
            canvas.DrawCircle(p, 9, Ink);
            if (breached)
            {
                Line(p + new Vector2(-5, 2), p + new Vector2(0, -3), tint, 2);
                Line(p + new Vector2(0, -3), p + new Vector2(5, 2), tint, 2);
                continue;
            }
            foreach (int side in new[] { -3, 3 })
                Line(p + new Vector2(side, -5), p + new Vector2(side, 5), tint, 1.6f);
            for (int i = -3; i <= 3; i += 3)
                Line(p + new Vector2(-3, i), p + new Vector2(3, i), tint, 1.5f);
        }
    }

    private void DrawBunkers()
    {
        foreach (var door in Location.Bunkers)
        {
            if (view.Breaches.Contains(door))
                continue;
            int count = view.Own.Count(p=>p.Response?.Visit?.Door==door);
            if (Pixels<26 && count==0 && hover!=door)
                continue;
            var at = Screen(door)-Vector2.Down*(Pixels*.47f+9);
            if (!OnMap(at))
                continue;
            int hits = view.BunkerHits.GetValueOrDefault(door);
            var tint = count>0 ? Mine : hits>=Battle.BunkerProtection ? Enemy : Brass;
            float w = count>0 ? 43 : 24;
            var tag = new Rect2(at-new Vector2(w*.5f,11),new(w,22));
            Fill(tag,Ink);
            Frame(tag,tint);
            var roof = tag.Position+new Vector2(12,9);
            Line(roof+new Vector2(-7,1),roof+new Vector2(-4,-4),tint,2);
            Line(roof+new Vector2(-4,-4),roof+new Vector2(4,-4),tint,2);
            Line(roof+new Vector2(4,-4),roof+new Vector2(7,1),tint,2);
            Fill(new(roof+new Vector2(-6,1),new(12,4)),tint);
            Fill(new(roof+new Vector2(-2,1),new(4,4)),Ink);
            for (int i=0;i<Battle.BunkerProtection;i++)
                Fill(new(tag.Position+new Vector2(3+i*3.8f,17),new(3,2)),i+hits<Battle.BunkerProtection ? tint : Trim);
            if (count>0)
                Text(count.ToString(),at.X+10,at.Y+5,14,Mine,true);
        }
    }

    private void DrawSites()
    {
        DrawExits();
        DrawBunkers();
        if (TrenchHover)
        {
            foreach (var loop in landscape.Outline(Location,Player,hover))
            {
                var line = loop.Select(p=>camera.UnprojectPosition(new Vector3(p.X,Location.Grade(p.X,p.Y)+.04f,p.Y))).ToArray();
                canvas.DrawPolyline(line,new Color("380b0acc"),5,true);
                canvas.DrawPolyline(line,new Color("ff4338"),2.6f,true);
            }
        }
        if (!Targeting && blueprint == null && CanAttackHouses && HouseAtCursor() is Cell house)
            Tile(house, view.Occupant(house)?.Side == Player.Other() ? Enemy :
                view.Houses[house] == 0 || ShowStances ? Mine : Brass, true);
        foreach (var line in view.Lines)
            foreach (var section in line.Pending)
                Tile(section,Brass,true);
        if (blueprint is Kind type)
        {
            for (int y = 0; y < Location.Board.Height; y++)
            for (int x = 0; x < Location.Board.Width; x++)
            {
                var cell = new Cell(x, y);
                if ((type.Barrier() ? Battle.SectionError(view,type,cell) : Battle.PlacementError(view,type,cell)) != null)
                    continue;
                Tile(cell, view.InTerritory(cell) ? new Color("92ffdc5d") : new Color("eabd747a"), false);
            }
            if (Location.Board.Contains(hover))
            {
                var color = Battle.PlacementError(view, type, hover) == null ? new Color("90ffc9") : Enemy;
                if (type.Barrier())
                {
                    foreach (var cell in Battle.ConstructionPath(plotStart ?? hover,hover))
                        Tile(cell,Battle.SectionError(view,type,cell)==null ? Mine : Enemy,true);
                }
                else
                {
                    var siteArea = Footprint.Site(type,hover);
                    foreach (var cell in siteArea.Cells().Where(view.Board.Contains))
                        Tile(cell,color,true);
                    if (type==Kind.Factory)
                        foreach (var door in Battle.Exits(siteArea).Where(view.Board.Contains))
                            Tile(door,Brass,true);
                    Range(hover,type,color);
                }
            }
            if (VisibleAirfieldSite is Cell site)
            {
                Tile(site, Ivory, true);
                var at = Screen(site);
                Fill(new Rect2(at - new Vector2(32,11),new Vector2(64,22)),Ink);
                Text("Eingabe",at.X,at.Y+5,14,Ivory,true);
            }
        }
    }

    private void DrawMarkers()
    {
        GroupMarkers();
        DrawTravelPreview();
        var size = Size;
        float zoom = camera.Size;
        // Allow for the entire compact badge, including the treatment cross.
        var badges = FieldArea.Grow(40);
        foreach (var p in view.Contacts)
            Token(p,false,size,zoom,badges);
        foreach (var p in view.Own)
            Token(p,true,size,zoom,badges);
        DrawPlatoons();
    }

    private void DrawEffects()
    {
        if (!Stopped)
        {
            float strength = 1f - (float)(elapsed / Session.StepSeconds);
            foreach (var impact in view.Impacts)
            {
                if (impact.Kind.Artillery() || impact.Kind == Kind.Flame && impact.Destroyed) continue;
                var at = impact.Victim is Kind target && target.Airborne()
                    ? camera.UnprojectPosition(troops.AirPosition(view, impact.At, target))
                    : Screen(impact.At) - Vector2.Down * Pixels * .19f;
                if (impact.Melee)
                {
                    Text("Nahkampf",at.X,at.Y-25,14,Brass,true);
                    continue;
                }
                var from = impact.Kind == Kind.Biplane
                    ? camera.UnprojectPosition(troops.AirPosition(view, impact.From, Kind.Biplane))
                    : impact.From != impact.At && impact.Kind.GroundTroop() && view.StandingHouse(impact.From)
                        ? camera.UnprojectPosition(Troops.WindowPoint(view,impact.From,impact.At))
                        : Screen(impact.From) - Vector2.Down * Pixels * .21f;
                var fire = impact.Kind == Kind.Flame ? new Color("ff9640") : new Color("ffdf92");
                if (!impact.Destroyed && impact.From != impact.At)
                    Line(from.Lerp(at, 1 - strength), at, new Color(fire, strength * .91f),
                        impact.Kind == Kind.Flame ? 5 : 1.7f);
                float r = Pixels * (impact.Destroyed ? .59f : .26f) * (1.1f - strength);
                canvas.DrawCircle(at, r, new Color(fire, strength * .42f));
                canvas.DrawCircle(at, r * .49f, new Color(Ivory, strength * .9f));
            }
        }
        foreach (var unit in view.Own)
            if (unit.WarningUntil > view.Tick && !unit.Underground(view.Tick))
            {
                var point = Marker(unit);
                if (!OnMap(point)) continue;
                var badge = point+new Vector2(17,-22);
                canvas.DrawCircle(badge,11,Ink);
                Text("!",badge.X,badge.Y+6,17,Enemy,true);
            }
        DrawWaypoints();
        DrawCommandCursor();
        if (drag is Vector2 start && start.DistanceTo(cursor) > 6)
        {
            var box = new Rect2(start, cursor - start).Abs();
            Fill(box, new Color(Mine, .11f));
            Frame(box, Mine, 1.5f);
        }
    }

    private void Ellipse(Vector2 at, float radius, Color color, float width)
    {
        var points = new Vector2[65];
        for (int i = 0; i <= 64; i++)
        {
            float angle = i * Mathf.Tau / 64;
            points[i] = at + new Vector2(Mathf.Cos(angle), Inclination * Mathf.Sin(angle)) * radius;
        }
        canvas.DrawPolyline(points, color, width, true);
    }

    private void Range(Cell cell, Kind kind, Color color)
    {
        var stats = Location.Info(kind);
        int radius = kind switch
        {
            Kind.Balloon => stats.Sight,
            Kind.Officer => Platoon.Radius,
            Kind.Medic => Battle.AidRadius,
            Kind.Sandbags => 2,
            _ => stats.Range
        };
        if (radius > 0)
            Ellipse(Screen(cell), Pixels * radius, new Color(color, .48f), 1.5f);
        if (stats.MinimumRange > 0)
            Ellipse(Screen(cell), Pixels * stats.MinimumRange, new Color(Enemy, .86f), 2);
    }

    private int routesTick = -1;
    private readonly System.Collections.Generic.Dictionary<(Cell, Cell, int), Cell[]> routes = [];

    private void Token(Piece p, bool own, Vector2 size, float zoom, Rect2 badges)
    {
        if (p.Underground(view.Tick))
            return;
        var at = Marker(p);
        bool balloon = p.Kind == Kind.Balloon;
        if (balloon)
        {
            if (own && session.Selection.Contains(p.Id))
                Range(p.Cell, p.Kind, Mine);
            if (!OnMap(at))
                at = Screen(p.Cell);
        }
        float pixels = size.Y/zoom;
        if (p.Garrisoned && at.Y < Header-pixels*.2f)
            return;
        if (at.X < -pixels || at.X > size.X + pixels || at.Y < Header - pixels || at.Y > size.Y - Deck + pixels)
            return;
        bool selected = own && session.Selection.Contains(p.Id);
        var tint = own ? Mine : Enemy;
        if (selected)
        {
            if (p.Concealed && !Targeting && blueprint==null)
                foreach (var cell in Battle.AmbushFields(view.Board,p.Cell))
                    Tile(cell,new Color(ShelterTint,.6f),false);
            if (p.Garrisoned)
                Tile(p.Cell,Ivory,true);
            if (session.Selection.Count == 1)
            {
                if (!balloon && p.Flight?.OnGround != true && p is not { Assignment:AmbushOrder, Target:null })
                {
                    var defence = p.Kind==Kind.Officer ? view.Platoons.FirstOrDefault(g=>g.Leader==p.Id)?.Order : null;
                    Range(defence?.Task==Mission.Defend ? defence.Goal : p.Cell,p.Kind,tint);
                }
                if (p.Ready(view.Tick) && p.Kind.Outpost() && !p.InTransit(view.Tick) || p.PioneerActive(view.Tick))
                    Ellipse(at, Pixels * (p.Kind.Outpost() ? Battle.OutpostRadius : Battle.PioneerRadius), Brass, 1.8f);
            }
            if ((p.Response?.Destination ?? p.Target ?? p.Station) is Cell target && target != p.Cell)
            {
                var shade = p.Assignment?.Kind switch
                {
                    OrderKind.Advance => AdvanceTint, OrderKind.Patrol => PatrolTint,
                    OrderKind.Retreat => Mine, OrderKind.Attack or OrderKind.Assault or OrderKind.Barrage => Enemy,
                    OrderKind.Cover or OrderKind.Ambush => ShelterTint, OrderKind.Capture => Brass,
                    _ => p.Automatic!=null || p.Duty!=null ? ShelterTint : Ivory
                };
                if (p.Assignment is GunMove || p.Kind.GroundTroop() && !p.WindowOrder && p.Assignment?.Kind != OrderKind.Attack)
                {
                    if (routesTick != view.Tick)
                    {
                        routes.Clear();
                        routesTick = view.Tick;
                    }
                    int reach = view.StandingHouse(target) && !p.Entering && p.Response==null ? p.Stats.Range :
                        p.RepairOrder != null ? Battle.PioneerRadius : 0;
                    var key = (p.Cell, target, reach);
                    if (!routes.TryGetValue(key, out var path))
                    {
                        var occupied = view.Own.Concat(view.Contacts).Where(x => x.Kind != Kind.Biplane)
                            .OccupiedCells();
                        var lane = p.Response==null ? Battle.TravelObstacles(view,p) : occupied;
                        path = (p.Assignment is GunMove ? Battle.GunRoute(view,p.Cell,target) :
                            p.Station!=null && p.Target==null && p.Response==null ? Battle.FormationRoute(view,p,target) :
                            p.Assignment is TrenchOrder && p.Response==null
                            ? Battle.AssaultPath(view,p,target,lane)
                            : view.Board.Route(p.Cell,target,lane,view.Breaches,reach,p.Garrisoned,
                                p.Entering || p.Response!=null && view.StandingHouse(target),
                                p.Response==null ? p.Automatic?.RouteLimit(view.Board,p.Cell) : null,occupied)) ?? [];
                        routes[key] = path;
                    }
                    var from = at;
                    foreach (var next in path)
                    {
                        var to = Screen(next);
                        canvas.DrawDashedLine(from, to, new Color(shade, .8f), 1.5f, 7);
                        from = to;
                    }
                }
                else
                    canvas.DrawDashedLine(at, Screen(target), shade, 1.5f, 7);
                Ellipse(Screen(target), 10, shade, 2);
            }
        }

        if (p.Garrisoned)
        {
            DrawOccupant(p,selected,tint);
            return;
        }
        if (own && clustered.Contains(p.Id))
        {
            if (selected) DrawSelection(at,10);
            else canvas.DrawCircle(at,3,Mine);
            return;
        }
        if (own && zoom>=20 && p.PlatoonNumber is int number)
        {
            var badge=new Rect2(at.X-10,at.Y-11,20,20);
            Fill(badge,selected ? Ivory : Ink);
            Frame(badge,selected ? Ink : Mine,selected ? 3 : 1);
            Text(number.ToString(),at.X,at.Y+4,14,selected ? Ink : Mine,true);
            return;
        }
        if (selected) DrawSelection(at,9);
        bool ready = p.Ready(view.Tick);
        bool hq = p.Kind == Kind.HQ;
        bool airBuild = !ready && p.Kind == Kind.Biplane;
        if (ready && !selected && !hq && p.Kind is not (Kind.Barracks or Kind.Factory or Kind.Airfield) && !balloon && p.Health == p.Stats.Health && !p.Kind.Mobile())
        {
            canvas.DrawCircle(at + Vector2.Right * Pixels * .35f, 4, Ink);
            canvas.DrawCircle(at + Vector2.Right * Pixels * .35f, 2.5f, tint);
            return;
        }
        bool compact = ready && !hq && !selected && zoom >= 10;
        float offset = hq || p.Kind==Kind.Factory ? -1.39f : airBuild ? -1.02f : -.61f;
        var origin = at + new Vector2(0, balloon ? -pixels * .49f - 9 :
            compact ? pixels * .28f : pixels * offset - 9);
        if (compact && p.Kind.GroundTroop() && !badges.HasPoint(origin)) return;
        if (hq && Location.TrenchVictory)
        {
            // A lock replaces the health bar for invulnerable headquarters.
            var plate = new Rect2(origin.X-24,origin.Y-21,48,21);
            Fill(plate,Ink);
            Frame(plate,tint);
            var key = origin + new Vector2(-12,-10);
            canvas.DrawArc(key,3.8f,Mathf.Pi,Mathf.Tau,12,tint,1.7f,true);
            Fill(new(key.X-5,key.Y,10,6),tint);
            Text("HQ",origin.X+8,origin.Y-6,13,tint,true);
            return;
        }
        float width = hq ? 52 : compact ? 21 : 34;
        if (compact && (p.Kind.Mobile() || balloon))
        {
            origin.X += 7;
            var badge = origin + new Vector2(-width * .5f - 8, 1);
            canvas.DrawCircle(badge, 8, Ink);
            MapIcon(p.Kind,badge,.32f,tint);
        }
        float progress = ready ? (float)p.Health / p.Stats.Health :
            1f - (p.ReadyAt - view.Tick) / (float)p.Stats.BuildTicks;
        Fill(new(origin.X - width / 2 - 2, origin.Y - 2, width + 4, 8), Ink);
        Fill(new(origin.X - width / 2, origin.Y, progress * width, 4), ready ? tint : Brass);
        if (own && ready && p.Kind is Kind.Barracks or Kind.Factory or Kind.Airfield &&
            !(selected && session.Selection.Count==1) && (p.Kind!=Kind.Airfield || view.Aircraft(p.Cell)==null))
        {
            var badge = origin - new Vector2(0,14);
            Fill(new(badge.X-17,badge.Y-10,34,20),Ink);
            if (view.Training.TryGetValue(p.Id,out var recruits))
                Text(recruits.Count.ToString(),badge.X,badge.Y+5,14,recruits.ReadyAt==null ? Enemy : Brass,true);
            else
                MapIcon(p.Kind,badge,.48f,Mine);
        }
        if (own && view.Own.Any(unit => unit.Repairing == p.Id || unit.Treating==p.Id && unit.Cell.Within(p.Cell,1)))
        {
            var cross = origin + new Vector2(width * .5f + 10,2);
            canvas.DrawCircle(cross,8,Ink);
            Line(cross - Vector2.Right * 5, cross + Vector2.Right * 5, new Color("84e79a"),3);
            Line(cross - Vector2.Up * 5, cross + Vector2.Up * 5, new Color("84e79a"),3);
        }
        if (!own)
            canvas.DrawColoredPolygon([origin + new Vector2(-5, -8), origin + new Vector2(5, -8),
                origin + new Vector2(0, -3)], Enemy);
        if (hq || !ready || selected && session.Selection.Count == 1)
        {
            string label = !ready ? $"{(p.ReadyAt - view.Tick + 3) / 4} s" : hq ? "HQ" : p.Name;
            float w = ThemeDB.FallbackFont.GetStringSize(label, fontSize: 13).X + 14;
            Fill(new(origin.X - w / 2, origin.Y - 22, w, 20), Ink);
            Text(label, origin.X, origin.Y - 7, 13, ready ? tint : Brass, true);
        }
    }

    private string HouseHint(Cell cell, int health)
    {
        string info = $"Haus   {health}/{Buildings.HouseHealth}   ·   {Buildings.Protection(health)} % Schutz";
        if (view.Occupant(cell) is Piece p)
        {
            if (p.Side != Player)
                return $"{info}   ·   Gegner im Haus   ·   Rechtsklick zum Angreifen";
            if (p.Assignment is AmbushOrder)
                return $"{info}   ·   {Activity(p,view.Tick)}";
            return $"{info}   ·   {p.Stats.Name} {p.Health}/{p.Stats.Health}   ·   " +
                (session.Selection.Contains(p.Id) ? "Ziel im Freien zum Verlassen" : "Klick zum Auswählen");
        }
        if (view.Own.Any(p => p.Entering && p.Target == cell))
            return $"{info}   ·   Trupp unterwegs";
        if (view.Own.Any(p => session.Selection.Contains(p.Id) && p.Kind.Outpost() &&
            !p.Stats.Reaches(p.Cell,cell)))
            return $"{info}   ·   Außer Reichweite";
        if (ShowStances)
            return Size.X < 1200
                ? $"{health}/{Buildings.HouseHealth} · {Buildings.Protection(health)} % · Rechtsklick besetzt · Alt + Rechtsklick greift an"
                : $"{info}   ·   Rechtsklick besetzt   ·   Alt + Rechtsklick greift an";
        return info + (CanAttackHouses ? "   ·   Rechtsklick zum Angreifen" : "   ·   Ein Trupp kann einziehen");
    }

    private Rect2 OccupantBadge(Piece p, bool selected)
    {
        float offset = view.Houses[p.Cell]*3 <= Buildings.HouseHealth ? .61f : .91f;
        var pos = Screen(p.Cell) - new Vector2(0,Pixels*offset+11);
        pos.Y = Mathf.Max(Header+(selected ? 38 : 14),pos.Y);
        float w = selected || camera.Size < 9 ? 82 : 48;
        return new(pos.X-w/2,pos.Y-11,w,23);
    }

    private void DrawOccupant(Piece p, bool selected, Color tint)
    {
        int hp = view.Houses[p.Cell];
        var rect = OccupantBadge(p,selected);
        var pos = rect.GetCenter();
        float w = rect.Size.X;
        Fill(rect,Ink);
        Frame(rect,selected ? Ivory : tint);
        var icon = pos+new Vector2(12-w/2,0);
        Line(icon+new Vector2(-7,0),icon+new Vector2(0,-6),tint,2);
        Line(icon+new Vector2(0,-6),icon+new Vector2(7,0),tint,2);
        Frame(new(icon.X-4,icon.Y,8,6),tint,1.6f);
        float length = w-27;
        float x = icon.X+10;
        Fill(new(x,pos.Y-5,length,4),Hairline);
        Fill(new(x,pos.Y+2,length,4),Hairline);
        Fill(new(x,pos.Y-5,length*p.Health/p.Stats.Health,4),tint);
        Fill(new(x,pos.Y+2,length*hp/Buildings.HouseHealth,4),hp<=50 ? Enemy : Brass);
        if (selected)
        {
            Fill(new(pos.X-89,pos.Y-33,178,22),Ink);
            Text($"{p.Stats.Name} im Haus",pos.X,pos.Y-17,13,tint,true);
        }
    }

    private static readonly (Posture Mode, string Caption)[] Stances =
        [(Posture.Auto, "A  Auto"), (Posture.Kneel, "K  Knien"), (Posture.Prone, "L  Liegen")];

    internal Rect2 StanceButton(int i) => DeckButton(Size.X-267+86*i,81);

    private bool ShowStances => blueprint == null && view.Own.Any(p =>
        session.Selection.Contains(p.Id) && p.Kind.GroundTroop() && p.Ready(view.Tick));

    internal Rect2 ExitHouseButton => DeckButton(Size.X-186,172);
    private Piece? SelectedOccupant => session.Selection.Count == 1 && blueprint == null ?
        view.Own.FirstOrDefault(p=>p.Garrisoned && session.Selection.Contains(p.Id)) : null;

    internal Rect2 BayonetButton => DeckButton((TrainingOfficer()==null ? StanceButton(0) : SwitchDeck).Position.X-149,143);
    private bool ShowBayonet => blueprint==null && !Commands.Featured.Contains(blade) && view.Own.Any(p=>p.Kind==Kind.Infantry &&
        session.Selection.Contains(p.Id) && p.Ready(view.Tick));

    private void ToggleBayonet()
    {
        bool enabled = SelectedTroops().Any(p=>p.Kind==Kind.Infantry && !p.ManualBayonet);
        var error = session.Match.SetBayonet(Player,session.Selection,enabled);
        RecordInput(view.Tick,$"Bayonet {enabled}",session.Selection,error ?? "OK");
        view = session.View;
        expanded = null;
        Notify(error ?? (enabled ? "Bajonett manuell aktiviert" : "Bajonett automatisch im Graben, beim Sturm und im Hinterhalt"));
    }

    private void DrawStances()
    {
        if (ShowBayonet)
        {
            var infantry = SelectedTroops().Where(p=>p.Kind==Kind.Infantry).ToArray();
            int active = infantry.Count(view.BayonetActive);
            string state = active==0 ? "Aus" : infantry.All(p=>p.ManualBayonet) ? "An" :
                active==infantry.Length && infantry.All(p=>!p.ManualBayonet) ? "Auto" : $"{active}/{infantry.Length}";
            var button = BayonetButton;
            Fill(button,button.HasPoint(cursor) ? Hover : active>0 ? Active : Slate);
            Frame(button,active>0 ? Mine : Hairline);
            Text($"X   Bajonett · {state}",button.GetCenter().X,button.GetCenter().Y+4,12,active>0 ? Mine : Ivory,true);
        }
        if (SelectedOccupant != null)
        {
            var button = ExitHouseButton;
            Fill(button,button.HasPoint(cursor) ? new("46544f") : new("293636"));
            Frame(button,Brass);
            Text("E    Gebäude verlassen",button.GetCenter().X,button.GetCenter().Y+4,12,Ivory,true);
            return;
        }
        for (int i = 0; i < Stances.Length; i++)
        {
            var (stance, title) = Stances[i];
            var rect = StanceButton(i);
            bool active = view.Own.Where(p => session.Selection.Contains(p.Id) && p.Kind.GroundTroop())
                .All(p => p.Preference == stance);
            Fill(rect, active ? Brass : rect.HasPoint(cursor) ? new("46544f") : new("293636"));
            Frame(rect, active ? Brass : Hairline);
            Text(title,rect.GetCenter().X,rect.GetCenter().Y+4,12,active ? Ink : Ivory,true);
        }
    }

    internal string DeckText { get; private set; } = "";

    private void DrawDeck()
    {
        float y = DeckTop;
        ExerciseMarkers(true);
        var officer = TrainingOfficer();
        if (officer?.Id!=constructionOfficer) constructionOfficer = null;
        bool direct = officer!=null && constructionOfficer==null;
        var hovering = direct ? null : CardAt(cursor);
        string info;
        var color = Ivory;
        if (Targeting)
        {
            info = messageTime > 0 ? message : PlotHint();
            color = messageTime > 0 ? Enemy : plotting == OrderKind.Patrol ? PatrolTint :
                plotting == OrderKind.Ambush ? ShelterTint : AdvanceTint;
        }
        else if (messageTime>0 && (OrderBar.HasPoint(cursor) || InSidebar(cursor) || ZoneAt(cursor)!=null))
            info = message;
        else if (PanelHint() is string hintText)
            info = hintText;
        else if (hovering is Kind k)
        {
            var data = Location.Info(k);
            string hint = k.Barrier() ? "Je Abschnitt   ·   Linie ziehen oder zwei Felder wählen" :
                k.Outpost() ? $"Erweitert den Baubereich um {Battle.OutpostRadius} Felder" : data.Hint;
            string cost = view.UnlimitedSupply ? "Kostenlos" : $"{data.Cost} Nachschub";
            info = $"{data.Name}   ·   {cost}   ·   {data.Seconds} s     {hint}";
            color = (view.UnlimitedSupply || view.Supply >= data.Cost) ? Ivory : Enemy;
        }
        else if (blueprint is Kind barrier && barrier.Barrier())
        {
            bool over = view.Board.Contains(hover);
            string action = plotStart==null ? "Linie ziehen oder Anfang anklicken" : "Endpunkt anklicken";
            string? error = null;
            string price = "";
            if (over)
            {
                var path = Battle.ConstructionPath(plotStart ?? hover,hover);
                error = path.Select(c=>Battle.SectionError(view,barrier,c)).FirstOrDefault(e=>e!=null);
                if (path.Length>1)
                    price = view.UnlimitedSupply ? $"{path.Length} Abschnitte   ·   " :
                        $"{path.Length} × {barrier.Info().Cost} = {path.Length*barrier.Info().Cost} Nachschub   ·   ";
            }
            color = error==null ? Mine : Enemy;
            info = $"{barrier.Info().Name}   ·   {price}{error ?? action}   ·   Esc bricht ab";
        }
        else if (blueprint is Kind type)
        {
            var error = Battle.PlacementError(view, type, hover);
            string hint = view.Ruin(hover) && !type.Mobile() ? "Linksklick räumt die Ruine und startet den Bau" :
                type == Kind.Balloon ? $"Sichtweite {type.Info().Sight} Felder   ·   Linksklick zum Platzieren" :
                "Linksklick zum Platzieren";
            if (type==Kind.Barracks && error==null)
                hint += $"   ·   Ausrücken ab Stufe 3   ·   {RallyLabel(Location.DefaultRally(Player,hover))}";
            info = $"{type.Info().Name}     {error ?? hint}    ·    Esc zum Abbrechen";
            color = error == null ? Mine : Enemy;
            if (type == Kind.Airfield && airfieldSite != null)
            {
                string shortcut = VisibleAirfieldSite != null ? "Eingabe baut am markierten Platz" : "H zeigt den Platz am HQ";
                string action = Location.Board.Contains(hover) && error != null ? error : "Freies Feld anklicken";
                info = $"Flugplatz    ·    {shortcut}    ·    {action}    ·    Esc bricht ab";
                color = Ivory;
            }
        }
        else if (CanEnlist && AtCursor(view.Own) is { Kind:Kind.Officer } leader)
            info = messageTime>0 ? message : $"{leader.Name}   ·   Umschalt + Rechtsklick zum Unterstellen";
        else if (SingleMedic is Piece medic && AtCursor(view.Own.Where(p=>view.CanTreat(medic,p))) is Piece patient)
            info = $"Rechtsklick zum Versorgen   ·   {patient.Name}   ·   {patient.Health} / {patient.Stats.Health}";
        else if (view.Own.Any(p => p.Kind == Kind.Pioneer && session.Selection.Contains(p.Id)) &&
            AtCursor(view.Own.Where(p => p.Damaged(view.Tick))) is Piece repair)
        {
            string action = view.Own.Any(p => p.Repairing == repair.Id) ? "Reparatur läuft" :
                view.Own.Any(p => p.RepairOrder == repair.Id) ? "Pionier unterwegs" : "Rechtsklick zum Reparieren";
            info = $"{action}   ·   {repair.Stats.Name}   ·   {repair.Health} / {repair.Stats.Health}";
            color = new Color("84e79a");
        }
        else if (session.Selection.Count == 1 && view.Own.FirstOrDefault(p =>
            session.Selection.Contains(p.Id) && p.Flight != null && p.Ready(view.Tick)) is Piece plane)
        {
            var flight = plane.Flight!;
            string hint = flight.OnGround ? "Rechtsklick auf neues Ziel" : "S   Rückkehr   ·   Rechtsklick   Neues Ziel";
            info = $"Doppeldecker   ·   {flight.Label}   ·   {hint}";
        }
        else if (SelectedGuns().Length>0 && !ShowStances)
            info = messageTime>0 ? message : "Rechtsklick   Verlegen     Umschalt + F   Dauerfeuer     I   Sperrfeuer     S   Halt";
        else if (CanOrderAssault && AtCursor(view.Own)==null)
        {
            var participants = view.Own.Where(SelectedAttacker).Where(InTrenchRange).ToArray();
            int posts = participants.Count(p=>p.Kind.Artillery());
            info = messageTime>0 ? message : participants.Length==0 ? "Graben außerhalb der Reichweite" :
                $"Linksklick auf die Grabenlinie   ·   {participants.Length-posts} Trupps   ·   {posts} im Trommelfeuer";
            color = Enemy;
        }
        else if (HouseAtCursor() is Cell house)
        {
            int hp = view.Houses[house];
            info = hp == 0 ? "Hausruine   ·   20 % Deckung   ·   Neubau räumt die Trümmer" :
                HouseHint(house,hp);
        }
        else if (view.WreckAt(hover) is Wreck wreck)
            info = $"Trümmer   ·   {wreck.Kind.Info().Name}   ·   20 % Deckung   ·   Neubau räumt die Trümmer";
        else if (Location.Landmark is { } crater && crater.Contains(hover))
            info = crater.Basin(hover) ? "Lochnagar   ·   Kratermulde gesperrt" :
                "Lochnagar   ·   Begehbarer Kreiderand   ·   Kein Bauplatz";
        else if (Location.Crater(hover))
            info = "Granattrichter   ·   20 % Deckung   ·   Ausstieg dauert 0,5 s länger";
        else if (Location.Bunkers.Contains(hover) && !view.Breaches.Contains(hover))
        {
            int hits = view.BunkerHits.GetValueOrDefault(hover);
            string damage = hits==Battle.BunkerProtection ? "Nächster direkter Treffer zerstört den Bunker" :
                $"{hits} von {Battle.BunkerProtection} Treffern abgefangen";
            info = $"Bunker   ·   {damage}";
            if (!Battle.EnemyTrench(Location,Player,hover))
                info += $"   ·   {view.Own.Count(p=>p.Response?.Visit?.Door==hover)}/{Battle.BunkerCapacity} belegt";
        }
        else if (Location.ObjectiveTrench(hover))
        {
            int zone = Enumerable.Range(0,Location.Zones.Count).First(i=>Location.Zones[i].Contains(hover));
            info = $"Graben {Letter(zone)}   ·   {ZoneStatus(zone)}   ·   Rechtsklick auf die Raute zum Einnehmen";
        }
        else if (Location.Board.Trenches.Contains(hover))
        {
            info = view.Breaches.Contains(hover) ? "Verschütteter Abschnitt   ·   Hier können Trupps herausklettern" :
                Location.Board.Ladders.Contains(hover) ? "Leiter   ·   Ausstieg aus dem Graben" :
                "Schützengraben   ·   Einstieg überall, Ausstieg an Leitern und Einbruchstellen";
            if (session.Selection.Any(id => view.Own.Any(p => p.Id == id && p.Kind.Artillery())) && !view.Breaches.Contains(hover))
                info = "Geschütze können Gräben nicht überqueren   ·   Umschalt + F für Dauerfeuer";
        }
        else if (messageTime > 0)
            info = message;
        else if (session.Selection.Count == 1 &&
            view.Own.FirstOrDefault(p => session.Selection.Contains(p.Id)) is Piece selected &&
            selected.Kind != Kind.HQ && (!selected.Kind.Mobile() || !selected.Ready(view.Tick)))
            info = $"{selected.Stats.Name}    {selected.Health} / {selected.Stats.Health}    ·    {selected.Stats.Hint}    ·    Löschtaste   Rückbau";
        else if (session.Selection.Count == 1 && ShowStances)
        {
            var unit = view.Own.Single(p => session.Selection.Contains(p.Id));
            var state = unit.Response?.Visit!=null ? Activity(unit,view.Tick) :
                unit.Response is {Shell:true} ? "Artillerie! Deckung suchen" :
                unit.Halted || unit.Assignment != null || unit.Duty != null || unit.Station!=null || unit.Treating!=null ? Activity(unit,view.Tick) :
                unit.Entering ? "Besetzt Gebäude" : unit.Garrisoned ?
                $"Im Haus   ·   {Buildings.Protection(view.Houses[unit.Cell])} % Schutz" :
                unit.Automatic != null ? $"Automatisch   ·   {Activity(unit,view.Tick)}" :
                unit.MoveAt > view.Tick ? "Unterwegs" : view.Stance(unit).Label();
            string extra = unit.PioneerActive(view.Tick) ? "   ·   Bau und Reparatur aktiv" : "";
            if (view.Own.FirstOrDefault(b => b.Id == (unit.Repairing ?? unit.RepairOrder)) is Piece site)
            {
                state = unit.Repairing != null ? "Repariert" : "Auf dem Weg zu";
                extra = $" {site.Stats.Name}   ·   {site.Health} / {site.Stats.Health}";
            }
            if (unit.Kind==Kind.Infantry && unit.Assignment is not AmbushOrder)
            {
                int seconds = Mathf.CeilToInt((unit.GrenadeAt-view.Tick)/(float)Battle.TicksPerSecond);
                extra = seconds>0 ? $"   ·   Handgranate in {seconds} s" : "   ·   Handgranate bereit";
            }
            if (unit.Garrisoned)
                extra = "   ·   Rechtsklick ins Freie zum Verlassen";
            else if (view.Cover(unit.Cell))
                extra += "   ·   In Deckung";
            if (unit.PlatoonNumber is int n) extra += $"   ·   {n}. Zug";
            info = $"{unit.Name}   ·   {unit.Health} / {unit.Stats.Health}   ·   {state}{extra}" +
                (unit.CanRelease ? "   ·   J   Freigeben" : "");
        }
        else if (view.Lines.FirstOrDefault() is ConstructionLine plan && session.Selection.Count==0)
            info = $"{plan.Kind.Info().Name}   ·   {plan.Cells.Length-plan.Next} Abschnitte offen" +
                (!view.UnlimitedSupply && view.Supply<plan.Kind.Info().Cost ? "   ·   Wartet auf Nachschub" : "");
        else if (AtCursor(view.Own.Concat(view.Contacts)) is Piece p)
            info = p.Kind==Kind.HQ && Location.TrenchVictory ? $"{p.Stats.Name}   ·   {p.Stats.Hint}" :
                $"{p.Stats.Name}    {p.Health} / {p.Stats.Health}    ·    {p.Stats.Hint}";
        else if (session.Selection.Count > 0)
            info = $"{session.Selection.Count} ausgewählt     Rechtsklick   Auftrag      S   Halt      Q   Alle Trupps";
        else
            info = "Klick oder Rahmen   Auswahl      Rechtsklick   Ziel      Q   Alle Trupps      H   Hauptquartier";
        if (officer!=null)
        {
            var toggle = SwitchDeck;
            Fill(toggle,toggle.HasPoint(cursor) ? Hover : Slate);
            Frame(toggle,Brass);
            Text(direct ? "Bau & Truppen" : "Zug ausbilden",toggle.GetCenter().X,toggle.GetCenter().Y+4,12,Brass,true);
            if (direct)
            {
                info = DrawRecruits(officer,info);
                if (messageTime>0) info = message;
            }
        }
        float right = ShowBayonet ? BayonetButton.Position.X : officer!=null ? SwitchDeck.Position.X :
            SelectedOccupant!=null ? ExitHouseButton.Position.X : ShowStances ? StanceButton(0).Position.X : Size.X-155;
        // Ground commands fill the usual artillery status space in a mixed selection.
        if (Commands.Ground.Length>0 && SelectedGuns() is {Length:>0} guns)
        {
            string reserve = GunReserve(guns);
            right -= interfaceFont.GetStringSize(reserve,fontSize:13).X+10;
            Text(reserve,right,y+19,13,Brass);
        }
        DeckText=info;
        Text(info,Rail+2,y+19,13,color,maxWidth:right-Rail-10);
        if (ShowStances)
            DrawStances();
        else
            Text("BAUMENÜ",Size.X-99,y+19,12,Brass);
    }

    private void DrawCards()
    {
        var hovering = CardAt(cursor);
        // Keep overlapping text in its original order. Backgrounds, frames,
        // portraits and separators occupy disjoint areas on adjacent cards.
        int count = Roster.Construction.Count;
        Span<Rect2> rects = stackalloc Rect2[count];
        for (int i=0; i<count; i++)
        {
            var kind = Roster.Construction[i];
            rects[i] = Card(i);
            Fill(rects[i],blueprint==kind ? Brass : kind==hovering ? new("415553") : new("263434"));
        }
        for (int i=0; i<count; i++)
        {
            var kind = Roster.Construction[i];
            Frame(rects[i],blueprint==kind || kind==hovering ? Brass : new("48534c"));
        }
        for (int i=0; i<count; i++)
        {
            var kind = Roster.Construction[i];
            var rect = rects[i];
            bool muted = !view.UnlimitedSupply && view.Supply<kind.Info().Cost && !kind.Barrier();
            Picture(kind,new(rect.Position.X+31,rect.GetCenter().Y),52,muted);
        }
        foreach (var rect in rects)
            Line(new(rect.Position.X+62,rect.GetCenter().Y),new(rect.End.X-9,rect.GetCenter().Y),Hairline);
        for (int i=0; i<count; i++)
        {
            var kind = Roster.Construction[i];
            var rect = rects[i];
            var data = kind.Info();
            bool affordable = (view.UnlimitedSupply || view.Supply >= data.Cost);
            bool available = affordable || kind.Barrier();
            bool active = blueprint == kind;
            var tone = active ? Ink : available ? Brass : new Color("859187");
            var txt = active ? Ink : available ? Ivory : Muted;
            var center = rect.GetCenter();
            string hotkey = kind switch
            {
                Kind.Wire => "W", Kind.Factory => "⇧N", Kind.Balloon => "B", Kind.Barracks => "N",
                _ => Array.IndexOf(NumberKeys,kind).ToString()
            };
            float label=rect.Position.X+62;
            string caption = kind == Kind.Balloon ? "Ballon" : data.Name;
            Text(caption,label,center.Y-8,12,txt);
            Text(hotkey,rect.End.X-16,center.Y-8,11,active ? Ink : Muted,true);
            Text(view.UnlimitedSupply ? $"{data.Seconds} s" : $"{data.Cost}  ·  {data.Seconds} s",label,center.Y+17,12,
                !affordable && !active ? Enemy : tone);
        }
    }

    private void DrawMiniBase()
    {
        if (Tactical) DrawTacticalBase();
        var board = Location.Board;
        var rect = Tactical ? TacticalRect : MiniMap;
        var tile = rect.Size / new Vector2(board.Width, board.Height);
        Vector2 At(Cell c) => rect.Position + new Vector2(c.X + .5f, c.Y + .5f) * tile;
        Fill(rect, new("4b5143"));
        for (int y = 0; y < board.Height; y++)
        for (int x = 0; x < board.Width; x++)
        {
            var c = new Cell(x, y);
            var terrain = Location.Terrain(c);
            if (Location.Landmark is { } crater && crater.Contains(c))
                Fill(new(At(c)-tile/2,tile),crater.Basin(c) ? new("281f1b") : new("dbc49b"));
            else if (view.Ruin(c))
                Fill(new(At(c) - tile / 2, tile), new("876a55"));
            else if (terrain is '~' or 'L' or 'v' or '=' or 'p' or 'O' || !view.Board.Open(c))
                Fill(new(At(c) - tile / 2, tile), board.Exit(c, view.Breaches) ? Brass : terrain is '=' or 'p' ? new("938163") : new("313830"));
        }
        if (Tactical)
        {
            for (float x=rect.Position.X;x<rect.End.X;x+=tile.X*5)
                Line(new(x,rect.Position.Y),new(x,rect.End.Y),new("fff8e019"));
            for (float y=rect.Position.Y;y<rect.End.Y;y+=tile.Y*5)
                Line(new(rect.Position.X,y),new(rect.End.X,y),new("fff8e019"));
        }
    }

    private void DrawMiniMap()
    {
        bool large = Tactical;
        var board = Location.Board;
        var rect = large ? TacticalRect : MiniMap;
        var tile = rect.Size / new Vector2(board.Width, board.Height);
        Vector2 At(Cell c) => rect.Position + new Vector2(c.X + .5f, c.Y + .5f) * tile;
        Cell? observation = blueprint == Kind.Balloon && board.Contains(hover) ? hover :
            view.Own.FirstOrDefault(p => p.Kind == Kind.Balloon && session.Selection.Contains(p.Id))?.Cell;
        if (observation is Cell center)
        {
            var circle = new Vector2[72];
            for (int i = 0; i < circle.Length; i++)
                circle[i] = At(center) + Vector2.FromAngle(i * Mathf.Tau / circle.Length) * tile * Kind.Balloon.Info().Sight;
            var bounds = new[] { rect.Position, rect.Position + Vector2.Right * rect.Size.X, rect.End,
                rect.Position + Vector2.Down * rect.Size.Y };
            foreach (var polygon in Geometry2D.IntersectPolygons(circle, bounds))
            {
                canvas.DrawColoredPolygon(polygon, new Color(Mine, .16f));
                canvas.DrawPolyline([..polygon, polygon[0]], new Color(Mine, .82f), 1.4f, true);
            }
        }
        if (Location.TrenchVictory)
            for (int i=0; i<Location.Zones.Count; i++)
                canvas.DrawPolyline(Location.Zones[i].Section.Select(At).ToArray(),ZoneColor(i),3,true);
        foreach (var p in view.Own.Concat(view.Contacts))
        {
            if (p.Underground(view.Tick)) continue;
            var c = p.Side == Player ? Mine : Enemy;
            if (large)
                DrawSymbol(p,p.Kind==Kind.HQ ? (At(p.Cell)+At(p.Area.Opposite))*.5f : At(p.Cell),c);
            else if (p.Kind == Kind.HQ)
                Diamond((At(p.Cell)+At(p.Area.Opposite))*.5f, 7, c);
            else if (p.Kind == Kind.Balloon)
            {
                canvas.DrawCircle(At(p.Cell), 4, Ink);
                canvas.DrawCircle(At(p.Cell), 3.5f, c, false, 1.6f, true);
            }
            else
                Fill(new(At(p.Cell) - Vector2.One * 2, Vector2.One * 4), c);
        }
        Vector2 Project(float x, float y)
        {
            var point = GroundPoint(new(x, y));
            return rect.Position + new Vector2(point.X + .5f, point.Z + .5f) * tile;
        }
        if (plotting==OrderKind.FireLine && plotStart is Cell start && board.Contains(PlotHover))
        {
            Line(At(start),At(PlotHover),Ink,4);
            Line(At(start),At(PlotHover),Brass,2);
        }
        Frame(rect, Hairline, 2);
        var corners = new[] { Project(LeftEdge, Header), Project(Size.X, Header),
            Project(Size.X, BottomEdge), Project(LeftEdge, BottomEdge) };
        if (large && tripTarget is Cell jump)
        {
            var shift=new Vector2(jump.X-focus.X,jump.Y-focus.Z)*tile;
            for (int i=0;i<corners.Length;i++) corners[i]+=shift;
            canvas.DrawArc(At(jump),18,0,Mathf.Tau,40,Brass,3,true);
        }
        var clipped = Geometry2D.IntersectPolygons(corners, new Vector2[] { rect.Position,
            rect.Position + Vector2.Right * rect.Size.X, rect.End, rect.Position + Vector2.Down * rect.Size.Y });
        foreach (var polygon in clipped)
            canvas.DrawPolyline([..polygon, polygon[0]], Ivory, 1.3f, true);
        foreach (var unit in view.Own)
            if (session.Selection.Contains(unit.Id) && !unit.Underground(view.Tick))
                if (large) Frame(new(At(unit.Cell)-Vector2.One*10,Vector2.One*20),Ivory,2);
                else DrawSelection(At(unit.Cell),6);
        for (int i=0; i<Location.Zones.Count; i++)
        {
            var spot = At(Location.Zones[i].Cell);
            if (large)
            {
                var place=spot-Vector2.Down*34;
                Line(spot,place,ZoneColor(i),2);
                ZoneMarker(i,place,17);
                continue;
            }
            var badge = MiniBadge(i);
            Line(badge,spot,ZoneColor(i),1.4f);
            canvas.DrawCircle(badge,8,Ink);
            canvas.DrawCircle(badge,7,ZoneColor(i));
            Text(Letter(i),badge.X,badge.Y+4,11,Ink,true);
        }
    }

    private void DrawDialog()
    {
        if (session.Attempt is { } run)
        {
            DrawLessonDialog(run);
            return;
        }
        var c = Size / 2;
        Fill(new(Vector2.Zero, Size), new("07100f70"));
        var rect = new Rect2(c - new Vector2(363, 165), new(726, 330));
        Fill(rect, new("182322fb"));
        Frame(rect, Brass, 1.5f);
        Frame(rect.Grow(-7), Hairline);
        Text($"{Location.Name}     /     {Location.Date}     /     {ModeName}", c.X, c.Y - 122, 15, Brass, true);
        if (FrontMode || Stage!=null)
        {
            DrawModeDialog(c);
            return;
        }
        string title = briefing ? Practice ? "Du steuerst beide Seiten" :
            Location.TrenchVictory ? $"Grabenherrschaft   ·   {Battle.VictoryScore} Punkte" :
            "Zerstöre das gegnerische Hauptquartier" : view.Finished ? view.Outcome : "Pause";
        Text(title, c.X, c.Y - 75, 26, Ivory, true);
        Line(c + new Vector2(-305, -54), c + new Vector2(305, -54), Hairline);
        if (view.Finished)
        {
            string reason = Location.TrenchVictory ?
                $"Grabenherrschaft   ·   {view.Score} zu {view.RivalScore} Punkten   ·   Ziel {Battle.VictoryScore}" :
                view.Outcome switch
            {
                "Sieg" => "Das gegnerische Hauptquartier wurde zerstört.",
                "Niederlage" => "Dein Hauptquartier wurde zerstört.",
                _ => "Beide Hauptquartiere wurden gleichzeitig zerstört."
            };
            Text(reason,c.X,c.Y-(Location.TrenchVictory ? 24 : 7),18,Ivory,true);
            if (Location.TrenchVictory)
                DrawResultByTrench(c);
            Text($"{Location.Unit(Player)}   ·   Dauer {TimeSpan.FromSeconds(view.Tick * Session.StepSeconds):hh\\:mm\\:ss}",
                c.X, c.Y + (Location.TrenchVictory ? 68 : 34), 16, Muted, true);
        }
        else if (Location.TrenchVictory)
        {
            Text("Halte einen Graben 10 Sekunden allein. Beide HQs bleiben geschützt.",c.X,c.Y-27,17,Ivory,true);
            Text("Bis zur Rückeroberung bringt er 1 Punkt pro Sekunde, Nachschub und Munition.",c.X,c.Y-3,16,Ivory,true);
            Text("Trupps wählen, dann Rechtsklick auf A, B oder C oben.",c.X,c.Y+21,16,Ivory,true);
            Text(view.DefaultAutonomy==Autonomy.Independent
                ? "Neue Trupps wählen selbst Ziele. Bau und Ausbildung bleiben bei dir."
                : "Gib auch neuen Trupps ein Ziel. Erst Stufe 4 wählt Gräben selbst.",
                c.X,c.Y+44,16,Brass,true);
            Text($"F2   Vorgabe   ·   {view.DefaultAutonomy.Title()}       J   Freigeben       F1   Tasten",c.X,c.Y+69,14,Muted,true);
        }
        else
        {
            Text(Practice ? "Wähle links einen der drei Züge. Ein Doppelklick zeigt ihn auf der Karte." :
                "Wähle Trupps per Klick oder Rahmen. Links speichert + eine Gruppe.", c.X, c.Y - 19, 17, Ivory, true);
            Text(Practice ? "F3 wechselt die Seite. Aufträge bleiben. Nachschub und Munition ohne Limit." :
                "Halte A oder B mit Bodentruppen für Nachschub, Munition und Baufläche.", c.X, c.Y + 10, 17, Ivory, true);
            Text(Practice ? "Rechtsklick gibt ein Ziel vor. X schaltet das Bajonett der Infanterie um." :
                "Rechtsklick gibt ein Ziel vor. Unten findest du Befehle und Baukarten.", c.X, c.Y + 39, 17, Ivory, true);
            Text($"F1   Tasten      F2   Autonomie   ·   {view.DefaultAutonomy.Title()}      Leertaste   Pause      H   HQ",
                c.X, c.Y + 69, 14, Muted, true);
        }
    }
}
