namespace Redoubt;

// The current leg lives in Piece.Target. The fixed endpoints are part of
// the order, so cancelling it also removes the return trip.
public sealed record MarchOrder(Cell First, Cell? Second)
    : Assignment(Second == null ? OrderKind.Advance : OrderKind.Patrol);

public sealed partial class Battle
{
    public static string? PointError(BattleView view, Cell point)
    {
        if (!view.Board.Contains(point))
            return "Punkt außerhalb der Karte";
        if (!view.Board.Open(point))
            return "Begehbares Feld wählen";
        if (view.Map.TrenchVictory && view.Map.Headquarters(view.Side.Other()).Contains(point))
            return ProtectedHeadquarters;
        if (view.Own.Any(p => p.Occupies(point) && !p.Kind.Mobile()))
            return "Punkt durch eigenen Bau belegt";
        return null;
    }

    // A trench can be entered from open ground even when it has no exit.
    // Preview and order validation must agree about both directions.
    public static Cell[]? PatrolPath(BattleView view, Cell start, Cell end)
    {
        if (start == end || PointError(view,start)!=null || PointError(view,end)!=null)
            return null;
        var sites = FixedSites(view);
        return view.Board.Route(end,start,sites,view.Breaches) == null ? null :
            view.Board.Route(start,end,sites,view.Breaches);
    }

    private static HashSet<Cell> FixedSites(BattleView view) => FixedSites(view.Map,view.Side,view.Own);

    private static HashSet<Cell> FixedSites(Scenario map,Side side,IEnumerable<Piece> own)
    {
        var sites = own.Where(p => !p.Kind.Mobile()).OccupiedCells();
        if (map.TrenchVictory)
            sites.UnionWith(map.Headquarters(side.Other()).Cells());
        return sites;
    }

    private string March(Piece[] group, BattleView view, Cell first, Cell? second)
    {
        if (PointError(view,first) is string startError)
            return startError;
        if (second is Cell end && PointError(view,end) is string endError)
            return endError;
        if (second == first)
            return "Zwei verschiedene Patrouillenpunkte wählen";

        var units = group.Where(p => p.Kind.GroundTroop()).ToArray();
        // Validate the itinerary independently of momentary congestion.
        var fixedSites = FixedSites(view);
        bool Reachable(Cell from, Cell to, bool leave = false) =>
            board.Route(from,to,fixedSites,breaches,leaveHouse:leave) != null;
        if (second is Cell other && PatrolPath(view,first,other)==null)
            return "Kein begehbarer Hin- und Rückweg";

        var taken = view.Own.Where(p => p.Kind != Kind.Biplane && !units.Contains(p) && !Leaving(p)).OccupiedCells();
        taken.UnionWith(fixedSites);
        foreach (var ally in view.Own.Where(p=>!units.Contains(p)))
            ReservePlaces(ally,taken);
        bool Protected(Cell point) => view.Own.Any(p=>!units.Contains(p) && HoldsPlace(p,point));
        bool wait=Protected(first);
        int given = 0;
        foreach (var unit in units)
        {
            if (second==null ? wait : units.Length==1 && (wait || Protected(second.Value)))
            {
                var next=unit.Cell==first && second is Cell back ? back : first;
                bool blocked=Protected(next);
                var path=blocked ? WaitingRoute(view,unit,next,taken) : null;
                if (blocked ? path==null : !Reachable(unit.Cell,next,unit.Garrisoned)) continue;
                if (ApplyCommand(unit.Side,[unit.Id],null)!=null) continue;
                var march=pieces[unit.Id] with { Assignment=new MarchOrder(first,second), Target=next };
                var place=path is { Length:>0 } ? path[^1] : unit.Cell;
                pieces[unit.Id]=blocked ? WaitAt(march,next,place) : march;
                taken.Add(blocked ? place : next);
                given++;
                continue;
            }
            foreach (var start in Places(first,second ?? unit.Cell,units.Length))
            {
                if (!board.Open(start) || taken.Contains(start) || !Reachable(unit.Cell,start,unit.Garrisoned))
                    continue;
                Cell? turn = null;
                if (second is Cell goal)
                {
                    var offset = new Cell(goal.X+start.X-first.X,goal.Y+start.Y-first.Y);
                    if (!board.Open(offset) || taken.Contains(offset) ||
                        start != first && (!Reachable(start,offset) || !Reachable(offset,start)))
                        continue;
                    turn = offset;
                }
                // Validate the entire itinerary before replacing a previous job.
                if (ApplyCommand(unit.Side,[unit.Id],null) != null)
                    continue;
                if (unit.Cell != start || turn != null)
                    pieces[unit.Id] = pieces[unit.Id] with
                    {
                        Assignment = new MarchOrder(start,turn),
                        Target = unit.Cell == start ? turn : start
                    };
                taken.Add(start);
                if (turn is Cell destination)
                    taken.Add(destination);
                given++;
                break;
            }
        }
        if (given == 0)
            return "Kein freier Weg zum gewählten Punkt";
        string name = second == null ? "Vorrücken" : "Patrouille";
        return $"{name}   ·   {given} von {group.Length} bestätigt";
    }

    // Give each squad a separate lane. Prefer offsets across the direction
    // of travel and shift both ends equally so short patrols stay distinct.
    private static IEnumerable<Cell> Places(Cell origin, Cell toward, int count)
    {
        yield return origin;
        if (count < 2)
            yield break;
        int dx = toward.X-origin.X, dy = toward.Y-origin.Y;
        int radius = (int)Math.Ceiling(Math.Sqrt(count));
        // Leave an empty lane when possible. Fill smaller gaps as a fallback.
        foreach (int r in Enumerable.Range(1,radius).OrderBy(r=>r%2))
        {
            var ring = new List<Cell>();
            for (int x=-r; x<=r; x++)
            for (int y=-r; y<=r; y++)
                if (Math.Max(Math.Abs(x),Math.Abs(y)) == r)
                    ring.Add(new Cell(x,y));
            foreach (var d in ring.OrderBy(c=>Math.Abs(c.X)+Math.Abs(c.Y)).ThenBy(c=>Math.Abs(c.X*dx+c.Y*dy)))
                yield return new Cell(origin.X+d.X,origin.Y+d.Y);
        }
    }
}
