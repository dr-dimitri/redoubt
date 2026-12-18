using Godot;
using Redoubt;
using System.Collections.Generic;
using System.Linq;

public partial class Main
{
    private OrderKind? plotting;
    private Kind? assisting;
    private bool Targeting => plotting!=null || assisting!=null;
    private UnitScope? plotList;
    private Cell? plotStart;
    private Vector2? lineDrag;

    private Cell MiniCell()
    {
        var p = (cursor - MiniMap.Position) / MiniMap.Size;
        return new((int)(p.X * Location.Board.Width),(int)(p.Y * Location.Board.Height));
    }

    private Cell PlotHover => MiniMap.HasPoint(cursor) ? MiniCell() :
        assisting is Kind role ? SupportPoint(role) :
        plotting==OrderKind.Ambush && !Location.Crater(hover) ? HouseAtCursor() ?? hover : hover;
    private Piece[] SelectedGuns() => view.Own.Where(p=>session.Selection.Contains(p.Id) &&
        p.Kind.Artillery() && p.Ready(view.Tick)).ToArray();

    private bool CanPlot(OrderKind order,UnitScope? list) => view.Own.Any(p =>
        session.Selection.Contains(p.Id) && p.Commandable(view.Tick) && (list==null || Category(p)==list) &&
        (order switch
        {
            OrderKind.Barrage or OrderKind.FireLine => p.Kind.Artillery(),
            OrderKind.Assault => list==UnitScope.Ground ? Commands.Assault.Count>0 : Battle.CanAssault(p.Kind),
            OrderKind.Ambush => p.Kind==Kind.Infantry,
            _ => p.Kind.GroundTroop()
        }));

    private bool miniStart;
    private void DiscardPlot()
    {
        if (plotting==OrderKind.FireLine && plotStart!=null ||
            plotting!=null && session.Attempt?.Lesson.Start.Id==LessonBook.Release && session.Selection.Contains(4))
            session.Attempt?.PreviewCancelled();
        Choose(null);
    }

    private void CancelPlot()
    {
        plotting = null;
        assisting = null;
        plotList = null;
        plotStart = null;
        lineDrag = null;
        ambushView = null;
    }

    private string PlotHint()
    {
        if (assisting!=null)
            return (assisting==Kind.Medic ? "Versorgen   ·   Verwundeten Trupp wählen" :
                "Reparieren   ·   Beschädigte Stellung oder Ballon wählen") + "   ·   Esc oder Rechtsklick bricht ab";
        if (plotting==OrderKind.FireLine)
            return plotStart==null ? "Sperrfeuer   ·   Linie ziehen oder zwei Felder anklicken   ·   Esc bricht ab" :
                "Sperrfeuer   ·   Endpunkt wählen   ·   Rot wird ausgelassen   ·   Esc bricht ab";
        string action = plotting==OrderKind.Barrage ? "Dauerfeuer   ·   Kartenfeld wählen" :
            plotting==OrderKind.Ambush ? "Hinterhalt   ·   Haus oder Trichter wählen" :
            plotting==OrderKind.Assault ? "Gegnerischen Graben wählen" :
            plotting==OrderKind.Advance && Commands.Platoon is { Direct:true } ? "Position   ·   Zugziel anklicken" :
            plotting==OrderKind.Advance ? "Vorrücken   ·   Ziel anklicken" :
            plotStart == null ? "Patrouille   ·   Ersten Punkt anklicken" : "Patrouille   ·   Zweiten Punkt anklicken";
        return action + "     ·     Esc oder Rechtsklick zum Abbrechen";
    }

    private BattleView? drawnView;
    private Cell drawnStart, drawnEnd;
    private Cell[]? drawnPath;

    private BattleView? ambushView;
    private readonly HashSet<int> ambushSelection = [];
    private IReadOnlyDictionary<Cell,int> ambushSites = new Dictionary<Cell,int>();

    private IReadOnlyDictionary<Cell,int> PreviewAmbush()
    {
        if (!ReferenceEquals(ambushView,view) || !ambushSelection.SetEquals(session.Selection))
        {
            ambushView = view;
            ambushSelection.Clear();
            ambushSelection.UnionWith(session.Selection);
            ambushSites = Battle.AmbushSites(view,ambushSelection);
        }
        return ambushSites;
    }

    private Cell[]? PatrolPath(Cell start, Cell end)
    {
        // Recompute only when the simulation or a waypoint changes.
        if (!ReferenceEquals(drawnView,view) || drawnStart!=start || drawnEnd!=end)
        {
            drawnView = view;
            drawnStart = start;
            drawnEnd = end;
            drawnPath = Battle.PatrolPath(view,start,end);
        }
        return drawnPath;
    }

    private string? PlotError(Cell point)
    {
        if (plotting==OrderKind.Ambush)
            return PreviewAmbush().ContainsKey(point) ? null :
                Location.Crater(point) || view.StandingHouse(point) ? "Hinterhalt hier belegt oder unerreichbar" :
                "Trichter oder stehendes Dorfgebäude wählen";
        if (plotting==OrderKind.FireLine)
        {
            if (!view.Board.Contains(point)) return "Ein Kartenfeld wählen";
            if (plotStart is not Cell origin) return null;
            if (origin==point) return "Zwei verschiedene Kartenfelder wählen";
            var posts=SelectedGuns();
            return Battle.FireLine(origin,point).Any(c=>!view.FriendlyHouse(c) && posts.Any(p=>Battle.CanBombard(p,Location,c)))
                ? null : "Kein Feld der Linie in Reichweite";
        }
        if (plotting==OrderKind.Assault)
            return Battle.EnemyTrench(Location,Player,point) ? null : "Gegnerischen Graben wählen";
        if (plotting==OrderKind.Barrage)
        {
            if (Location.TrenchVictory && Location.Headquarters(Player.Other()).Contains(point))
                return Battle.ProtectedHeadquarters;
            if (view.FriendlyHouse(point)) return "Eigener Trupp im Gebäude";
            var guns = SelectedGuns();
            if (Location.Headquarters(Player.Other()).Contains(point) && guns.All(p=>p.Kind==Kind.Heavy))
                return "Schwere Artillerie kann das gegnerische HQ nicht direkt anvisieren";
            return view.Board.Contains(point) && guns.Any(p=>Battle.CanBombard(p,Location,point)) ?
                null : "Keine ausgewählte Artillerie in Reichweite";
        }
        if (Battle.PointError(view,point) is string error)
            return error;
        if (point == plotStart)
            return "Zwei verschiedene Patrouillenpunkte wählen";
        if (plotStart is Cell first && PatrolPath(first,point) == null)
            return "Kein begehbarer Hin- und Rückweg";
        return null;
    }

    private void PlotPoint(Cell point)
    {
        if (assisting is Kind role)
        {
            var supportError=session.Assist(role,point);
            if (supportError==null)
            {
                CancelPlot();
                var after=session.View;
                ConfirmOrder(after);
                view=after;
                routes.Clear();
            }
            string response=supportError ?? (role==Kind.Medic ? "Versorgung beauftragt" : "Reparatur beauftragt");
            playtest?.Record(view.Tick,role==Kind.Medic ? "Treat" : "Repair",
                Commands.Units.Where(p=>p.Kind==role).Select(p=>p.Id),response,point);
            Notify(response);
            return;
        }
        if (plotting is not OrderKind kind)
            return;
        if (kind==OrderKind.Patrol && plotStart is Cell start && Battle.PointError(view,start)!=null)
        {
            plotStart = null;
            Notify("Erster Punkt blockiert   ·   Bitte neu wählen");
            return;
        }
        if (PlotError(point) is string error)
        {
            if (session.Attempt?.Lesson.Start.Id==LessonBook.Release && session.Selection.Contains(4))
                session.Attempt.PreviewCancelled();
            Notify(error);
            return;
        }
        // Keep the current order intact while the player picks the second point.
        if (kind is OrderKind.Patrol or OrderKind.FireLine && plotStart == null)
        {
            plotStart = point;
            miniStart=MiniMap.HasPoint(cursor);
            if (kind==OrderKind.FireLine)
                lineDrag=cursor;
            messageTime = 0;
            return;
        }
        string result = IssueOrder(Participants(plotList),kind,
            point:plotStart ?? point,end:plotStart == null ? null : point,mini:miniStart && MiniMap.HasPoint(cursor));
        CancelPlot();
        view = session.View;
        routes.Clear();
        Notify(result);
    }

    private void DrawFireLine()
    {
        var end=PlotHover;
        if (plotStart is not Cell start || !view.Board.Contains(end) || start==end)
        {
            if (plotStart is Cell origin) Tile(origin,Brass,true);
            else if (view.Board.Contains(end)) Tile(end,Brass,true);
            return;
        }
        var guns=SelectedGuns();
        Line(Screen(start),Screen(end),Ink,4);
        Line(Screen(start),Screen(end),Brass,1.5f);
        foreach (var cell in Battle.FireLine(start,end))
        {
            bool valid=!view.FriendlyHouse(cell) && guns.Any(p=>Battle.CanBombard(p,Location,cell));
            Tile(cell,valid ? Brass : Enemy,cell==start || cell==end);
        }
    }

    private void DrawWaypoints()
    {
        void Trail(Cell a, Cell b, float opacity)
        {
            if (PatrolPath(a,b) is not Cell[] path)
                return;
            var from = Screen(a);
            var tint = new Color(PatrolTint,opacity);
            foreach (var cell in path)
            {
                var to = Screen(cell);
                Line(from,to,tint,2);
                from = to;
            }
        }

        void Pin(Cell cell, string number, bool active)
        {
            var foot = Screen(cell);
            var center = foot - Vector2.Down*24;
            var tone = active ? PatrolTint : Patina;
            Line(foot,center,tone,2);
            canvas.DrawCircle(center,11,Ink);
            canvas.DrawCircle(center,10,tone,false,2,true);
            Text(number,center.X,center.Y+5,14,tone,true);
        }

        if (assisting is Kind role)
        {
            foreach (var target in SupportTargets(role)) Tile(target.Cell,ShelterTint,true);
            return;
        }
        if (plotting==OrderKind.FireLine)
        {
            DrawFireLine();
            return;
        }
        if (plotting==OrderKind.Ambush)
        {
            var sites = PreviewAmbush();
            foreach (var cell in sites.Keys)
                Tile(cell,new Color(ShelterTint,.75f),false);
            var point = PlotHover;
            if (view.Board.Contains(point) && (OnMap(cursor) || MiniMap.HasPoint(cursor)))
                Tile(point,sites.ContainsKey(point) ? Mine : Enemy,true);
            return;
        }
        if (plotting != null)
        {
            if (plotStart is Cell start)
                Pin(start,"1",true);
            if (!view.Board.Contains(hover))
                return;
            bool valid = PlotError(hover) == null;
            var tint = !valid ? Enemy : plotting == OrderKind.Patrol ? PatrolTint : AdvanceTint;
            if (plotting!=OrderKind.Assault || !valid)
                Tile(hover,tint,true);
            if (plotting == OrderKind.Patrol && valid)
            {
                if (plotStart is Cell first)
                    Trail(first,hover,.8f);
                Pin(hover,plotStart == null ? "1" : "2",true);
            }
            return;
        }

        foreach (var cell in view.Own.Where(p=>session.Selection.Contains(p.Id))
            .Select(p=>p.Assignment).OfType<FireOrder>().Where(o=>o.Mode==OrderKind.FireLine)
            .SelectMany(o=>o.Section).Distinct())
            Tile(cell,Brass,false);

        // Show a single pair of numbers over a group's individual paths.
        var leader = view.Own.FirstOrDefault(p => session.Selection.Contains(p.Id) &&
            p.Assignment is MarchOrder { Second: not null });
        if (leader?.Assignment is MarchOrder route && route.Second is Cell turn)
        {
            Trail(route.First,turn,.32f);
            Pin(route.First,"1",leader.Target == route.First);
            Pin(turn,"2",leader.Target == turn);
        }
    }
}
