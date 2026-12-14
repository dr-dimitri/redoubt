using Godot;
using Redoubt;
using System.Linq;

public partial class Main
{
    private OrderKind? plotting;
    private UnitList? plotList;
    private Cell? patrolStart;
    private bool CanPlot(OrderKind order,UnitList? list) => view.Own.Any(p =>
        session.Selection.Contains(p.Id) && p.Commandable(view.Tick) && (list==null || Category(p)==list) &&
        (order switch
        {
            OrderKind.Barrage => p.Kind.Artillery(),
            OrderKind.Assault => Battle.CanAssault(p.Kind),
            _ => p.Kind.GroundTroop()
        }));

    private void CancelPlot()
    {
        plotting = null;
        plotList = null;
        patrolStart = null;
    }

    private string PlotHint()
    {
        string action = plotting==OrderKind.Barrage ? "Dauerfeuer   ·   Kartenfeld wählen" :
            plotting==OrderKind.Assault ? "Gegnerischen Graben wählen" :
            plotting == OrderKind.Advance ? "Vorrücken   ·   Ziel anklicken" :
            patrolStart == null ? "Patrouille   ·   Ersten Punkt anklicken" : "Patrouille   ·   Zweiten Punkt anklicken";
        return action + "     ·     Esc oder Rechtsklick zum Abbrechen";
    }

    private BattleView? drawnView;
    private Cell drawnStart, drawnEnd;
    private Cell[]? drawnPath;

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
        if (plotting==OrderKind.Assault)
            return Battle.EnemyTrench(Location,Player,point) ? null : "Gegnerischen Graben wählen";
        if (plotting==OrderKind.Barrage)
        {
            if (Location.TrenchVictory && Location.Headquarters(Player.Other()).Contains(point))
                return Battle.ProtectedHeadquarters;
            var guns = view.Own.Where(p=>session.Selection.Contains(p.Id) && p.Kind.Artillery() && p.Ready(view.Tick));
            if (Location.Headquarters(Player.Other()).Contains(point) && guns.All(p=>p.Kind==Kind.Heavy))
                return "Schwere Artillerie kann das gegnerische HQ nicht direkt anvisieren";
            return view.Board.Contains(point) && guns.Any(p=>Battle.CanBombard(p,Location,point)) ?
                null : "Keine ausgewählte Artillerie in Reichweite";
        }
        if (Battle.PointError(view,point) is string error)
            return error;
        if (point == patrolStart)
            return "Zwei verschiedene Patrouillenpunkte wählen";
        if (patrolStart is Cell first && PatrolPath(first,point) == null)
            return "Kein begehbarer Hin- und Rückweg";
        return null;
    }

    private void PlotPoint(Cell point)
    {
        if (plotting is not OrderKind kind)
            return;
        if (patrolStart is Cell start && Battle.PointError(view,start)!=null)
        {
            patrolStart = null;
            Notify("Erster Punkt blockiert   ·   Bitte neu wählen");
            return;
        }
        if (PlotError(point) is string error)
        {
            Notify(error);
            return;
        }
        // Keep the current order intact while the player picks the second point.
        if (kind == OrderKind.Patrol && patrolStart == null)
        {
            patrolStart = point;
            messageTime = 0;
            return;
        }
        string result = IssueOrder(Participants(plotList),kind,
            point:patrolStart ?? point,end:patrolStart == null ? null : point);
        CancelPlot();
        view = session.View;
        routes.Clear();
        Notify(result);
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
            hud.DrawCircle(center,11,Ink);
            hud.DrawCircle(center,10,tone,false,2,true);
            Text(number,center.X,center.Y+5,14,tone,true);
        }

        if (plotting != null)
        {
            if (patrolStart is Cell start)
                Pin(start,"1",true);
            if (!view.Board.Contains(hover))
                return;
            bool valid = PlotError(hover) == null;
            var tint = !valid ? Enemy : plotting == OrderKind.Patrol ? PatrolTint : AdvanceTint;
            if (plotting!=OrderKind.Assault || !valid)
                Tile(hover,tint,true);
            if (plotting == OrderKind.Patrol && valid)
            {
                if (patrolStart is Cell first)
                    Trail(first,hover,.8f);
                Pin(hover,patrolStart == null ? "1" : "2",true);
            }
            return;
        }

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
