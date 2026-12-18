namespace Redoubt;

// At lower levels a completed D/Z keeps the position but allows shelter.
// Only an explicit V or S should prevent later independent assignments.
internal sealed record SecuredPosition() : Assignment(OrderKind.Hold);

public sealed partial class Battle
{
    private bool Hold(Piece unit, bool completed = false)
    {
        if (unit.Flight != null || ApplyCommand(unit.Side,[unit.Id],null) != null)
            return false;
        bool secure=unit.PlatoonNumber==null && Level(unit)!=Autonomy.Independent;
        pieces[unit.Id] = pieces[unit.Id] with
        {
            Assignment = !completed ? new Assignment(OrderKind.Hold) : secure ? new SecuredPosition() : null,
            HoldingCover = completed && Shelter(unit.Cell)
        };
        return true;
    }

    private static HashSet<Cell> Blocked(Piece unit, BattleView view) =>
        view.Own.Concat(view.Contacts).Where(p => p.Id != unit.Id && p.Kind != Kind.Biplane)
            .OccupiedCells();

    // Include orders already issued to earlier members of this selection.
    // Reservations affect destination choice only. Troops can pass through.
    private HashSet<Cell> Reserved(Piece unit) => Reservations(pieces.Values,unit);

    private static HashSet<Cell> Reservations(IEnumerable<Piece> units, Piece unit)
    {
        var reserved=new HashSet<Cell>();
        foreach (var other in units)
            if (other.Side==unit.Side && other.Id!=unit.Id)
                ReservePlaces(other,reserved);
        return reserved;
    }

    internal static void ReservePlaces(Piece unit,HashSet<Cell> reserved,bool station=true)
    {
        if (!unit.Kind.GroundTroop() && unit.Assignment is not GunMove) return;
        if (unit.Target is Cell end && !unit.WindowOrder && unit.RepairOrder==null &&
            unit.Assignment?.Kind!=OrderKind.Attack)
            reserved.Add(end);
        if (unit.Assignment is MarchOrder { Second:Cell turn } patrol)
        {
            reserved.Add(patrol.First);
            reserved.Add(turn);
        }
        if (station && unit.Station is Cell post) reserved.Add(post);
        if (unit.Passage!=null && unit.CanRelease && unit.Target==null) reserved.Add(unit.StopCell);
        if (unit.Automatic?.MedicPost is Cell seat) reserved.Add(seat);
        if (unit.Response?.Destination is Cell shelter) reserved.Add(shelter);
    }

    private bool Shelter(Cell cell) => houses.GetValueOrDefault(cell)>0 || Map.Crater(cell) ||
        board.Trenches.Contains(cell) && !breaches.Contains(cell);

    private bool SeekCover(Piece unit, BattleView view)
    {
        if (!unit.Kind.GroundTroop())
            return false;
        if (Shelter(unit.Cell))
            return Hold(unit,completed:true);
        var blocked = Blocked(unit,view);
        var reserved = Reserved(unit);
        AllowPassage(unit,view,blocked,reserved);
        var goals = board.Cells().Where(Shelter).ToHashSet();
        goals.ExceptWith(blocked);
        goals.ExceptWith(reserved);
        var path = board.NearestRoute(unit.Cell,goals,blocked,breaches,unit.Garrisoned,includeHouses:true);
        if (path is not { Length: >0 })
            return false;
        var goal = path[^1];
        if (Command(unit.Side,[unit.Id],goal,occupy:view.StandingHouse(goal)) != null)
            return false;
        pieces[unit.Id] = pieces[unit.Id] with { Assignment = new(OrderKind.Cover) };
        return true;
    }

    // Aim at an actual scoring cell. The next ring is a waiting area
    // when other squads occupy all approaches, never a scoring area.
    private Cell[]? ZoneRoute(Piece unit, BattleView view, int zone) =>
        ZoneRoute(unit,view,zone,Reserved(unit));

    private static Cell[]? ZoneRoute(Piece unit, BattleView view, int zone, HashSet<Cell> reserved)
    {
        var board=view.Board;
        var breaches=view.Breaches;
        var objective = view.Map.Zones[zone];
        if (objective.Contains(unit.Cell))
            return [];
        var blocked = Blocked(unit,view);
        AllowPassage(unit,view,blocked,reserved);
        var entries = objective.Sites().Where(board.Open).ToHashSet();
        Cell[]? Route(IEnumerable<Cell> cells)
        {
            var goals = cells.Where(c => board.Open(c) && !blocked.Contains(c) && !reserved.Contains(c)).ToHashSet();
            return board.NearestRoute(unit.Cell,goals,blocked,breaches,unit.Garrisoned);
        }
        var path = Route(entries);
        if (path != null)
            return path;
        var fixedSites = view.Own.Concat(view.Contacts).Where(p=>!p.Kind.Mobile())
            .OccupiedCells();
        if (board.Closest(unit.Cell,entries,fixedSites,breaches,unit.Garrisoned)==null)
            return null;
        return Route(entries.SelectMany(Board.Cardinal));
    }

    private int? NearestZone(Piece[] group, BattleView view)
    {
        // Keep a group together. Prefer the zone reachable by the most
        // members, then the shortest combined walk. Break ties in map order.
        int? best = null;
        int most = 0, shortest = int.MaxValue;
        for (int i=0; i<Map.Zones.Count; i++)
        {
            if (view.Control[i] == view.Side)
                continue;
            int count = 0, length = 0;
            foreach (var unit in group)
                if (unit.Kind.Captures() && ZoneRoute(unit,view,i) is Cell[] path)
                {
                    count++;
                    length += path.Length;
                }
            if (count > 0 && (count > most || count == most && length < shortest))
            {
                best = i;
                most = count;
                shortest = length;
            }
        }
        return best;
    }

    private bool TakeZone(Piece unit, BattleView view, int zone)
    {
        if (!unit.Kind.Captures() || ZoneRoute(unit,view,zone) is not Cell[] path)
            return false;
        Cell? goal = path.Length == 0 ? null : path[^1];
        if (ApplyCommand(unit.Side,[unit.Id],goal) != null)
            return false;
        pieces[unit.Id] = pieces[unit.Id] with { Assignment = new(OrderKind.Capture,zone) };
        return true;
    }

    private void Contest(Piece unit, BattleView view, int index)
    {
        // Distant ends of a long trench can contest each other without
        // either occupant ever closing the gap. Stay within the objective.
        var area = Map.Zones[index];
        var rival = view.Contacts.Where(p=>p.Kind.Captures() && area.Contains(p.Cell))
            .MinBy(p=>p.Cell.Distance(unit.Cell));
        Cell? next = null;
        if (rival==null || !unit.Stats.Reaches(unit.Cell,rival.Cell))
        {
            var focus = rival?.Cell ?? area.Cell;
            var reserved = Reserved(unit);
            next = board.TrenchLinks(unit.Cell).Where(c=>area.Contains(c) && !reserved.Contains(c) &&
                Math.Abs(c.Y-focus.Y)<Math.Abs(unit.Cell.Y-focus.Y) &&
                !view.Own.Concat(view.Contacts).Any(p=>p.Occupies(c) && p.Kind!=Kind.Biplane))
                .Cast<Cell?>().FirstOrDefault();
        }
        if (next!=unit.Target)
            pieces[unit.Id] = unit with { Target = next };
    }

    private void UpdatePositionOrder(Piece unit, BattleView view, Assignment order)
    {
        if (order.Kind == OrderKind.Cover && Shelter(unit.Cell))
        {
            Hold(unit,completed:true);
            return;
        }
        if (order.Kind == OrderKind.Capture && Map.Zones[order.ReferenceId].Contains(unit.Cell))
        {
            if (view.Captures[order.ReferenceId].Contested)
                Contest(unit,view,order.ReferenceId);
            else if (view.Control[order.ReferenceId] == unit.Side)
                Hold(unit,completed:true);
            else if (unit.Target != null)
                pieces[unit.Id] = unit with { Target = null };
            return;
        }
        if (unit.Target is Cell goal && unit.Cell != goal && OnTheWay(unit,goal,view) &&
            (order.Kind != OrderKind.Cover || Shelter(goal)))
            return;
        if (order.Kind == OrderKind.Capture && (unit.Target == null || unit.Target == unit.Cell) &&
            view.Control[order.ReferenceId] == unit.Side)
        {
            Hold(unit,completed:true);
            return;
        }
        // A collapsed house, a lost race or a newly blocked path requires
        // another search. Never convert a cover order to a building attack.
        bool found = order.Kind == OrderKind.Cover ? SeekCover(unit,view) : TakeZone(unit,view,order.ReferenceId);
        if (!found && order.Kind == OrderKind.Capture)
            pieces[unit.Id] = unit with { Target = null };
        else if (!found)
            Hold(unit,completed:true);
    }
}
