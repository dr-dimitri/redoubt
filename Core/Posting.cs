namespace Redoubt;

// A posting survives arrival and temporary cover. An explicit order replaces it.
public sealed record Posting(int? BarracksId, bool Trench, bool AfterRetreat = false, Cell? DefendAt = null)
{
    internal const int Radius = 6;
    internal Cell? MedicPost { get; init; }
    public ShelterVisit? Bunker { get; init; }
    public bool Prone { get; init; }

    // A nearby destination is insufficient if the shortest detour uses
    // a distant ladder. A squad already in a trench can still leave it.
    public Func<Cell,bool>? RouteLimit(BattleView view,Piece unit)
    {
        if (unit.SupportingRetreat) return Battle.SafeSupportRoute(view);
        if (DefendAt is not Cell centre)
            return null;
        var board=view.Board;
        var start=unit.Cell;
        // A temporary move to cover can end just outside the perimeter.
        int radius = Math.Max(Radius,centre.Distance(start));
        bool inTrench = board.Trenches.Contains(start);
        return c=>centre.Distance(c)<=radius && (inTrench || !board.Trenches.Contains(c));
    }
}

// Classify the original layout once. Across the axis between headquarters,
// the first friendly trench cell facing the other side is the front line.
// A breach removes a place, without turning a support trench into the front.
internal sealed class TrenchLine
{
    private readonly bool horizontal;
    private readonly int direction;
    private readonly int[] frontAt = [];
    public readonly HashSet<Cell> Front;
    public readonly HashSet<Cell> Rear;
    internal readonly Cell[][] ReserveCover;
    public int Lane(Cell cell) => horizontal ? cell.Y : cell.X;
    public Cell Behind(Cell cell, int depth) => horizontal
        ? cell with { X=cell.X-depth*direction } : cell with { Y=cell.Y-depth*direction };
    private int Axis(Cell cell) => horizontal ? cell.X : cell.Y;
    public readonly int First, Last;

    // Follow bends in the original line, even after a collapse or a change
    // of control. On maps with gaps use the nearest row of the same line.
    public bool BeyondFront(Cell site) => frontAt.Length>0 &&
        (Axis(site)-frontAt[Math.Clamp(Lane(site),0,frontAt.Length-1)])*direction>0;

    public TrenchLine(Scenario map, Side side)
    {
        var home = map.Base(side);
        var other = map.Base(side.Other());
        horizontal = Math.Abs(home.X-other.X)>=Math.Abs(home.Y-other.Y);
        direction = Math.Sign(Axis(other)-Axis(home));
        int Depth(Cell c) => (Axis(c)-Axis(home))*direction;
        var own = map.Board.Trenches.Where(c=>!map.ObjectiveTrench(c) && 2*Depth(c)<Depth(other)).ToArray();
        Front = own.GroupBy(Lane).Select(row=>row.MaxBy(Depth)).ToHashSet();
        Rear = own.Except(Front).ToHashSet();
        // Cover is ranked by distance to the line, not to the returning
        // squad. Only the terrain is fixed. Damage and occupancy change.
        ReserveCover = own.Length==0 ? [] : map.Board.Cells()
            .Where(c=>2*Depth(c)<Depth(other) && map.Terrain(c) is 'O' or '#')
            .GroupBy(c=>own.Min(t=>t.Distance(c))).OrderBy(g=>g.Key).Select(g=>g.ToArray()).ToArray();
        if (Front.Count>0)
        {
            First = Front.Min(Lane);
            Last = Front.Max(Lane);
            frontAt = new int[horizontal ? map.Board.Height : map.Board.Width];
            for (int i=0;i<frontAt.Length;i++)
                frontAt[i] = Axis(Front.MinBy(c=>(Math.Abs(Lane(c)-i),Lane(c))));
        }
    }
}

public sealed partial class Battle
{
    private static void AllowPassage(Piece unit,BattleView view,HashSet<Cell> blocked,HashSet<Cell> reserved,
        IReadOnlySet<int>? departing=null)
    {
        // Validate the new order, even when it replaces an automatic posting.
        if (unit.Automatic!=null) unit=unit with { Automatic=null };
        // A guard keeps his place. During a coordinated withdrawal a squad
        // already heading for a different post releases its starting cell.
        foreach (var guard in view.Own.Where(p=>CanPass(view.Board,unit,p,view.Tick) ||
            p.Id!=unit.Id && departing?.Contains(p.Id)==true))
        {
            blocked.Remove(guard.Cell);
            if (departing!=null && guard.Assignment is RetreatToPost && guard.Target is Cell end && end!=guard.Cell)
                continue;
            if (guard.Passage==null || guard.Cell!=unit.Cell) reserved.Add(guard.Cell);
        }
    }

    private bool FinishRetreat(Piece unit)
    {
        if (ApplyCommand(unit.Side,[unit.Id],null)!=null)
            return false;
        BeginPosting(pieces[unit.Id],null);
        return true;
    }

    private void BeginPosting(Piece unit,int? barracks,Cell? defendAt = null)
    {
        var posted = unit with { Automatic = new(barracks,false,AfterRetreat:barracks==null,DefendAt:defendAt) };
        pieces[unit.Id] = posted;
        AssignPost(posted,Observe(unit.Side));
    }

    private void UpdatePostings()
    {
        // Stagger the once-per-second recheck, independent of render speed.
        BattleView? blue = null, gold = null;
        foreach (var unit in pieces.Values)
        {
            if (unit.Automatic==null || unit.Response!=null || unit.Passage!=null ||
                unit.Id%TicksPerSecond!=Tick%TicksPerSecond || unit.ReadyAt==Tick)
                continue;
            var view = unit.Side==Side.Blue ? blue ??= Observe(Side.Blue) : gold ??= Observe(Side.Gold);
            AssignPost(unit,view);
        }
    }

    private void AssignPost(Piece unit, BattleView view)
    {
        var order = unit.Automatic!;
        if (unit.SupportingRetreat && unit.Treating!=null) return;
        var (at,post)=ChoosePost(unit,view,order) ??
            (unit.SupportingRetreat ? SupportPlace(unit,view) ?? unit.Cell : unit.Cell,
                order with { BarracksId=null,Trench=false });
        if (post.MedicPost!=null) post=post with { MedicPost=null };
        if (at==(unit.Target ?? unit.Cell) && post==order) return;
        if (post.AfterRetreat && !post.Trench && Map.Lines[(int)unit.Side].Front.Count>0)
            SetRetreatPost(unit,at,post);
        else
            pieces[unit.Id]=unit with { Target=at==unit.Cell ? null : at, Automatic=post };
    }

    // Both the first retreat order and later automatic postings use the same
    // ranking. Planning a destination must not end the march or its rear guard.
    private (Cell At,Posting Post)? ChoosePost(Piece unit,BattleView view,Posting order,IReadOnlySet<int>? departing=null)
    {
        var line = Map.Lines[(int)unit.Side];
        var home = Map.Base(unit.Side);
        var current = unit.Target ?? order.MedicPost ?? unit.Cell;
        // Read live friendly reservations so two barracks can finish on the
        // same tick. Hidden opponents must not affect destination choice.
        var friends = pieces.Values.Where(p=>p.Id!=unit.Id && p.Side==unit.Side &&
            p.Kind!=Kind.Biplane).ToArray();
        var blocked = Blocked(unit,view);
        // A passing squad does not displace the owner of the post.
        if (unit.Passage==null) blocked.Remove(unit.Cell);
        var limit = order.RouteLimit(view,unit);
        var claimed = new HashSet<Cell>();
        var stationed = new List<(Cell Cell,Kind Kind)>();
        foreach (var other in friends)
        {
            ReservePlaces(other,claimed);
            // A visiting medic must not drive the flamethrower he is
            // treating to the opposite end of the line on every recheck.
            var spot = other.Automatic!=null || other.Assignment is RetreatToPost
                ? other.Target ?? other.Automatic?.MedicPost ?? other.Cell : other.Cell;
            stationed.Add((spot,other.Kind));
        }
        if (order.AfterRetreat) AllowPassage(unit,view,blocked,claimed,departing);

        bool Free(Cell c) => !blocked.Contains(c) && !claimed.Contains(c) && !breaches.Contains(c);
        bool Clear(Cell c) => !stationed.Any(p=>(p.Kind==Kind.Flame || unit.Kind==Kind.Flame) &&
            Math.Abs(c.X-p.Cell.X)<=1 && Math.Abs(c.Y-p.Cell.Y)<=1);
        bool Reachable(Cell c) => c==unit.Cell ||
            board.Route(unit.Cell,c,blocked,breaches,leaveHouse:unit.Garrisoned,allowed:limit)!=null;

        bool specialist=unit.Kind==Kind.Pioneer || unit.Kind.SupportRole();
        if (order.DefendAt==null && (order.AfterRetreat || !specialist))
        {
            // Keep a valid place unless a better line or safe spacing becomes
            // available. Do not send settled squads back and forth to even gaps.
            bool keep = order.Trench && Free(current) && Reachable(current);
            if (keep && (line.Front.Contains(current) && Clear(current) || specialist && line.Rear.Contains(current)))
                return (current,order);
            var positions=specialist ? PlatoonPositions(unit,view,returning:true) : [];
            var safe=specialist ? SafeSupportRoute(view) : null;
            foreach (var row in new[]{line.Front,line.Rear})
            foreach (bool separated in new[]{true,false})
            {
                if (keep && row.Contains(current) && (!separated || Clear(current)))
                    return (current,order);
                // Start opposite the HQ. For later arrivals, an edge gap should
                // be roughly half the size of an interior gap.
                var lanes = stationed.Where(p=>row.Contains(p.Cell)).Select(p=>line.Lane(p.Cell)).ToArray();
                int Gap(Cell c)
                {
                    int y = line.Lane(c);
                    if (lanes.Length==0)
                        return -Math.Abs(y-line.Lane(home));
                    int margin = Math.Min(y-line.First,line.Last-y);
                    return Math.Min(margin*2+1,lanes.Min(other=>Math.Abs(y-other)));
                }
                var free = row.Where(c=>Free(c) && (!separated || Clear(c)));
                var seats = safe!=null
                    ? free.OrderByDescending(safe)
                        .ThenByDescending(c=>positions.Count(at=>c.Within(at,Platoon.Radius)))
                        .ThenBy(c=>positions.Sum(at=>c.Distance(at))).ThenBy(c=>c.Distance(unit.Cell))
                    : free.OrderByDescending(Gap).ThenBy(c=>c.Distance(home)).ThenBy(c=>c.Distance(unit.Cell));
                foreach (var seat in seats)
                {
                    if (!Reachable(seat))
                        continue;
                    return (seat,order with { Trench=true, Bunker=null, Prone=false });
                }
            }
        }

        if (order.AfterRetreat && line.Front.Count>0)
            return ReservePosition(unit,view,line,blocked,claimed,limit);
        if (unit.SupportingRetreat) return null;

        // Guards spread around their original site. Only reserves and
        // pioneers may choose another building when their own disappears.
        var schools = friends.Where(p=>p.Kind==Kind.Barracks && p.Ready(Tick))
            .OrderBy(p=>p.Id!=order.BarracksId).ThenBy(p=>p.Cell.Distance(unit.Cell)).ThenBy(p=>p.Id).ToArray();
        if (order.DefendAt is Cell centre)
            return (StationNear(centre,order.BarracksId,true) ?? unit.Cell,order);
        foreach (var school in schools)
            if (StationNear(school.Cell,school.Id,false) is Cell place)
                return (place,order with { BarracksId=school.Id,Trench=false });
        // No barracks left, or no way out. Remain available for a vacancy.
        return null;

        Cell? StationNear(Cell origin,int? id,bool defending)
        {
            int Distance(Cell c) => c.Distance(origin);
            bool forward = defending && line.BeyondFront(origin);
            bool Allowed(Cell c) => !board.Trenches.Contains(c) && Free(c) &&
                !schools.Any(b=>b.Cell.Distance(c)<=1) && (!forward || line.BeyondFront(c));
            if (!order.Trench && order.BarracksId==id && Distance(current) is >=2 and <=Posting.Radius &&
                Allowed(current) && Reachable(current))
                return current;
            var waiting = board.Cells().Where(c=>Distance(c) is >=2 and <=Posting.Radius && board.Open(c) && Allowed(c));
            // In a narrow pocket, filling the nearest spots first can
            // seal off the only route out for the rest of the queue.
            bool narrow = defending && Board.Cardinal(origin).Count(c=>board.Open(c) &&
                !board.Trenches.Contains(c) && Free(c))<=2;
            (bool Crowded,int Passage,bool Adjacent,int Priority) Rank(Cell c)
            {
                int distance = Distance(c);
                bool close = (defending || unit.Kind.SupportRole()) && stationed.Any(p=>p.Kind.GroundTroop() && c.Within(p.Cell,2));
                int outsideIn = Posting.Radius-distance;
                int priority = defending ? outsideIn+1 : 1;
                if (!close && distance is 3 or 4)
                    priority = 0;
                return (!Clear(c),narrow ? outsideIn : 0,close,priority);
            }
            foreach (var group in waiting.GroupBy(Rank).OrderBy(g=>g.Key))
            {
                var place = board.Closest(unit.Cell,group.ToHashSet(),blocked,breaches,unit.Garrisoned,limit);
                if (place!=null) return place;
            }
            return null;
        }
    }
}
