namespace Redoubt;

public sealed record GunMove(bool Automatic) : Assignment(OrderKind.Advance);

public sealed partial class Battle
{
    public const int RollTicks = 2 * TicksPerSecond;

    public static IEnumerable<Cell> Exits(Footprint site)
    {
        yield return new(site.Left,site.Bottom+1);
        yield return new(site.Right,site.Bottom+1);
    }

    private static bool GunGround(Board board, Scenario map, Cell cell) =>
        board.Open(cell) && !map.RoughGround.Contains(cell);

    public static string? GunDestinationError(BattleView view, IReadOnlySet<int> selected, Cell goal)
    {
        if (!GunGround(view.Board,view.Map,goal)) return "Geschütze brauchen ebenen Boden";
        if (view.Own.Any(p=>selected.Contains(p.Id) && p.Kind.Artillery() && p.Cell==goal)) return null;
        return view.Own.Concat(view.Contacts).Any(p=>p.Kind!=Kind.Biplane && p.Occupies(goal)) ? OccupiedSite : null;
    }

    private bool DeployGun(Piece post, Kind kind, HashSet<Cell> occupied)
    {
        foreach (var door in Exits(post.Area))
        {
            if (!GunGround(board,Map,door) || occupied.Contains(door))
                continue;
            int id = nextId;
            Add(post.Side,kind,door,Tick);
            pieces[id] = pieces[id] with { RollFrom=post.Cell, MoveAt=Tick+RollTicks,
                Assignment=new GunMove(true), Target=GunPosition(pieces[id]) };
            return true;
        }
        return false;
    }

    private static HashSet<Cell> GunObstacles(BattleView view,Piece? gun=null)
    {
        var blocked = gun==null ? view.Own.Concat(view.Contacts).Where(p=>p.Kind!=Kind.Biplane).OccupiedCells() :
            TravelObstacles(view,gun);
        // Blocking these cells also bars cutting across their corners.
        blocked.UnionWith(view.Map.RoughGround);
        return blocked;
    }

    public static Cell[]? GunRoute(BattleView view, Cell start, Cell goal)
    {
        var gun=view.Own.FirstOrDefault(p=>p.Kind.Artillery() && p.Cell==start);
        var blocked=GunObstacles(view,gun);
        return blocked.Contains(goal) ? null : view.Board.Route(start,goal,blocked,firstStep:GunObstacles(view));
    }

    private Cell? GunPosition(Piece gun)
    {
        var view = Observe(gun.Side);
        var line = Map.Lines[(int)gun.Side];
        var blocked = GunObstacles(view);
        var peers = view.Own.Where(p=>p.Id!=gun.Id && p.Kind.Artillery())
            .Select(p=>p.Assignment is GunMove ? p.Target ?? p.Cell : p.Cell).ToArray();
        var reserved = view.Own.Where(p=>p.Kind==Kind.Factory).SelectMany(p=>Exits(p.Area))
            .Concat(peers).ToHashSet();
        reserved.UnionWith(Reserved(gun));
        // A continuous front can wall off the first row. Search the friendly
        // support line too, with exactly the same obstacles as the actual move.
        var sites = new Dictionary<Cell,int>();
        foreach (var row in new[] {line.Front,line.Rear})
        for (int depth=1;depth<=3;depth++)
        foreach (var trench in row)
        {
            var c = line.Behind(trench,depth);
            if (board.Open(c) && !blocked.Contains(c) && !reserved.Contains(c))
                sites.TryAdd(c,depth);
        }
        if (sites.Count==0) return null;
        var reachable = board.CostsTo(gun.Cell,sites.Keys.ToHashSet(),blocked,breaches,false,int.MaxValue);
        if (reachable.Count==0) return null;
        int Spacing(Cell c) => peers.Length==0 ? -Math.Abs(2*line.Lane(c)-line.First-line.Last) :
            peers.Min(other=>Math.Abs(line.Lane(other)-line.Lane(c)));
        return reachable.Keys.MinBy(c=>(-Spacing(c),sites[c],reachable[c],c.X,c.Y));
    }

    public string Relocate(Side side, IEnumerable<int> ids, Cell goal)
    {
        if (Paused || Finished) return "Partie angehalten";
        var view = Observe(side);
        var selected = ids.ToHashSet();
        var guns = view.Own.Where(p=>selected.Contains(p.Id) && p.Kind.Artillery() && p.Ready(Tick))
            .OrderBy(p=>p.Cell.Distance(goal)).ThenBy(p=>p.Id).ToArray();
        if (guns.Length==0 || guns.Length!=selected.Count) return "Einsatzbereite Geschütze wählen";
        if (GunDestinationError(view,selected,goal) is string error) return error;
        var blocked = GunObstacles(view);
        var reserved = new HashSet<Cell>();
        var candidates = Nearby(goal,Math.Max(1,(int)Math.Ceiling(Math.Sqrt(guns.Length))))
            .OrderBy(c=>c.Distance(goal)).ToArray();
        foreach (var gun in guns)
        {
            var lane=GunObstacles(view,gun);
            var taken=Reserved(gun);
            foreach (var c in candidates)
            {
                if (reserved.Count==0 && c!=goal || reserved.Contains(c) ||
                    (blocked.Contains(c) || taken.Contains(c)) && c!=gun.Cell || board.Route(gun.Cell,c,lane)==null)
                    continue;
                reserved.Add(c);
                pieces[gun.Id] = gun with { Target=c==gun.Cell ? null : c,
                    Assignment=c==gun.Cell ? null : new GunMove(false), LastAim=null };
                break;
            }
        }
        return reserved.Count==0 ? "Kein freier Fahrweg" :
            $"Geschütze verlegen   ·   {reserved.Count} von {guns.Length} bestätigt";
    }

    private void PlanGun(Piece gun,HashSet<Cell> occupied,List<MovePlan> plans)
    {
        if (gun.RollFrom!=null)
            pieces[gun.Id] = gun = gun with { RollFrom=null };
        if (gun.Assignment is not GunMove order) return;
        if (gun.Target is not Cell goal)
        {
            if (order.Automatic && (Tick+gun.Id) % (2*TicksPerSecond)==0)
                pieces[gun.Id] = gun with { Target=GunPosition(gun) };
            return;
        }
        var blocked=TravelObstacles(board,gun,Tick,pieces.Values);
        blocked.UnionWith(Map.RoughGround);
        if (!blocked.Contains(goal) && board.Route(gun.Cell,goal,blocked,firstStep:occupied) is {Length:>0} path)
            plans.Add(new(gun,path));
        else
            pieces[gun.Id] = gun with { Target=null, Assignment=order.Automatic ? order : null };
    }

    private void StepGun(Piece gun,Cell next,HashSet<Cell> occupied)
    {
        occupied.Remove(gun.Cell);
        occupied.Add(next);
        pieces[gun.Id]=gun with { Cell=next, MoveAt=Tick+2*Map.TravelTicks(gun.Cell,next),
            Target=next==gun.Target ? null : gun.Target, Assignment=next==gun.Target ? null : gun.Assignment };
    }
}
