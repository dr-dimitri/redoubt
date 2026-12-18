namespace Redoubt;

public sealed partial class Battle
{
    // A passing column is different from a squad ordered to stay. Protect
    // the destination from the moment the order is accepted, also during
    // a temporary trip to shelter and on the way back.
    internal static bool HoldsPlace(Piece other,Cell goal) =>
        other.Kind.GroundTroop() && (
            other.StopCell==goal && (other.Garrisoned || other.CanRelease || other.HoldingCover ||
                other.Assignment is AmbushOrder || other.WaitFor!=null && other.Target==null) ||
            other.Target==goal && (other.Entering || other.WaitFor!=null ||
                other.Assignment?.Kind is OrderKind.Hold or OrderKind.Cover or OrderKind.Ambush) ||
            other.Station==goal || other.Response?.Destination==goal);

    private static bool ProtectedGoal(IEnumerable<Piece> units,Piece mover,Cell goal) =>
        units.Any(p=>p.Id!=mover.Id && p.Side==mover.Side && HoldsPlace(p,goal));

    private static Cell[]? WaitingRoute(BattleView view,Piece unit,Cell goal,HashSet<Cell>? taken=null)
    {
        var blocked=Blocked(unit,view);
        var reserved=Reservations(view.Own,unit);
        AllowPassage(unit,view,blocked,reserved);
        blocked.Add(goal);
        bool house=view.StandingHouse(goal);
        var neighbours=Nearby(goal,2).Where(c=>c!=goal && Math.Abs(c.X-goal.X)<=1 &&
            Math.Abs(c.Y-goal.Y)<=1 && view.Board.Open(c) && !blocked.Contains(c) &&
            !reserved.Contains(c) && taken?.Contains(c)!=true &&
            (house || view.Board.Adjacent(c,goal)) &&
            (!view.Board.Trenches.Contains(c) || view.Board.Trenches.Contains(goal) ||
                view.Board.Exit(c,view.Breaches))).ToHashSet();
        // The last step of an existing approach and the last usable door
        // must stay clear. A squad may wait beside a door and enter later.
        var entrances=neighbours.Where(c=>!house || c.Distance(goal)==1).ToHashSet();
        foreach (var owner in view.Own.Where(p=>p.Id!=unit.Id && p.Cell!=goal && HoldsPlace(p,goal)))
        {
            var route=view.Board.Route(owner.Cell,goal,FixedSites(view),view.Breaches,
                leaveHouse:owner.Garrisoned,enterHouse:house);
            if (route is { Length:>1 }) entrances.Remove(route[^2]);
        }
        Cell[]? Find(HashSet<Cell> cells) =>
            view.Board.NearestRoute(unit.Cell,cells,blocked,view.Breaches,unit.Garrisoned);
        if (!house) return Find(entrances) ?? Find(neighbours);
        if (neighbours.Count(c=>c.Distance(goal)==1)>1 && Find(entrances) is Cell[] direct) return direct;
        neighbours.RemoveWhere(c=>c.Distance(goal)==1);
        return Find(neighbours);
    }

    private static Piece WaitAt(Piece unit,Cell goal,Cell place) => unit with
    {
        WaitFor=goal, Target=unit.Cell==place ? null : place, Entering=false,
        Waiting=unit.Cell==place
    };

    private static bool Walk(Piece unit) => unit.Kind.GroundTroop() && unit.Target!=null &&
        unit.Directed && unit.Assignment==null && unit.WaitFor==null && !unit.Entering &&
        !unit.WindowOrder && unit.RepairOrder==null;

    // Resolve shared right-click destinations on the first movement tick.
    // Keep an attack focused on the same enemy, including building attacks.
    private void SpreadMarches()
    {
        foreach (var group in pieces.Values.Where(Walk).GroupBy(p=>(p.Side,Goal:p.Target!.Value)))
        {
            var (side,goal)=group.Key;
            if (group.Count()<2 || !board.Open(goal)) continue;
            var view=Observe(side);
            if (view.Contacts.Any(p=>p.Occupies(goal)) || view.Own.Any(p=>HoldsPlace(p,goal))) continue;
            var members=group.Select(p=>p.Id).ToHashSet();
            var others=view.Own.Where(p=>!members.Contains(p.Id)).ToArray();
            var taken=others.Concat(view.Contacts).Where(p=>p.Kind!=Kind.Biplane).OccupiedCells();
            foreach (var p in others) ReservePlaces(p,taken);
            var sites=FixedSites(view);
            var assigned=new List<(Cell Cell,Kind Kind)>();
            foreach (var unit in group.OrderBy(p=>p.Cell.Distance(goal)).ThenBy(p=>p.Id))
            {
                int Crowd(Cell c)=>assigned.Sum(a=>Crowding(unit.Kind,c,a.Kind,a.Cell));
                var options=Places(goal,unit.Cell,members.Count).Where(c=>!taken.Contains(c) && board.Open(c))
                    .OrderBy(c=>c!=goal).ThenBy(Crowd).ThenBy(c=>c.Distance(goal)).ThenBy(c=>c.Distance(unit.Cell));
                foreach (var place in options)
                {
                    if (board.Route(unit.Cell,place,sites,breaches,leaveHouse:unit.Garrisoned)==null) continue;
                    pieces[unit.Id]=unit with { Target=place };
                    taken.Add(place);
                    assigned.Add((place,unit.Kind));
                    break;
                }
            }
        }
    }

    // Do not chase successive gaps. Reconsider a waiting place only if it
    // became unavailable or the original destination has actually cleared.
    private void UpdateWaitingPlaces()
    {
        foreach (var unit in pieces.Values)
        {
            if (unit.WaitFor is not Cell goal)
            {
                // A fixed order may have been issued after the march began.
                if (unit.Target is Cell end && end!=unit.Cell && (Walk(unit) || unit.Assignment is MarchOrder) &&
                    ProtectedGoal(pieces.Values,unit,end) && !Observe(unit.Side).Contacts.Any(p=>p.Occupies(end)) &&
                    WaitingRoute(Observe(unit.Side),unit,end) is Cell[] route)
                    pieces[unit.Id]=WaitAt(unit,end,route.Length==0 ? unit.Cell : route[^1]);
                continue;
            }
            if (!pieces.Values.Any(p=>p.Side==unit.Side && p.Id!=unit.Id &&
                (HoldsPlace(p,goal) || p.Kind!=Kind.Biplane && p.Occupies(goal) ||
                    p.Target==goal && Leaving(p))))
            {
                pieces[unit.Id]=unit with { Target=goal, WaitFor=null, Waiting=false,
                    Entering=houses.GetValueOrDefault(goal)>0 };
                continue;
            }
            if (unit.Target is not Cell spot || !pieces.Values.Any(p=>p.Side==unit.Side &&
                p.Id!=unit.Id && (HoldsPlace(p,spot) || !p.Kind.Mobile() && p.Occupies(spot))))
                continue;
            if (WaitingRoute(Observe(unit.Side),unit,goal) is Cell[] path)
                pieces[unit.Id]=WaitAt(unit,goal,path.Length==0 ? unit.Cell : path[^1]);
        }
    }
}
