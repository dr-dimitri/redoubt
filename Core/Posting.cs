namespace Redoubt;

// A posting survives arrival and temporary cover. An explicit order replaces it.
public sealed record Posting(int? BarracksId, bool Trench, bool AfterRetreat = false);

// Classify the original layout once. Across the axis between headquarters,
// the first friendly trench cell facing the other side is the front line.
// A breach removes a place, without turning a support trench into the front.
internal sealed class TrenchLine
{
    private readonly bool horizontal;
    public readonly HashSet<Cell> Front;
    public readonly HashSet<Cell> Rear;
    public int Lane(Cell cell) => horizontal ? cell.Y : cell.X;
    public readonly int First, Last;

    public TrenchLine(Scenario map, Side side)
    {
        var home = map.Base(side);
        var other = map.Base(side.Other());
        horizontal = Math.Abs(home.X-other.X)>=Math.Abs(home.Y-other.Y);
        int Axis(Cell cell) => horizontal ? cell.X : cell.Y;
        int Depth(Cell c) => (Axis(c)-Axis(home))*Math.Sign(Axis(other)-Axis(home));
        var own = map.Board.Trenches.Where(c=>!map.ObjectiveTrench(c) && 2*Depth(c)<Depth(other)).ToArray();
        Front = own.GroupBy(Lane).Select(row=>row.MaxBy(Depth)).ToHashSet();
        Rear = own.Except(Front).ToHashSet();
        if (Front.Count>0)
        {
            First = Front.Min(Lane);
            Last = Front.Max(Lane);
        }
    }
}

public sealed partial class Battle
{
    private bool CanPass(Piece mover, Piece guard) =>
        mover.Id!=guard.Id && mover.Side==guard.Side && guard.Automatic is {Trench:true} &&
        guard.Target==null && guard.Response==null && board.Trenches.Contains(mover.Cell) &&
        board.Trenches.Contains(guard.Cell);

    private void AllowPassage(Piece unit,BattleView view,HashSet<Cell> blocked,HashSet<Cell> reserved)
    {
        if (!board.Trenches.Contains(unit.Cell))
            return;
        // A path may cross the occupied cell, but should not end on it.
        foreach (var guard in view.Own.Where(p=>CanPass(unit,p)))
        {
            blocked.Remove(guard.Cell);
            reserved.Add(guard.Cell);
        }
    }

    // In a full trench a stationary automatic guard can give its place to
    // a commanded squad. Each takes exactly one step on the same trench link.
    private bool PassGuard(Piece unit,Cell next,HashSet<Cell> occupied)
    {
        if (unit.Automatic!=null || !board.Trenches.Contains(next))
            return false;
        var guard = pieces.Values.FirstOrDefault(p=>p.Cell==next && p.MoveAt<=Tick && CanPass(unit,p));
        if (guard==null)
            return false;
        StepTroop(unit,next,occupied,false);
        StepTroop(guard,unit.Cell,occupied,false);
        occupied.Add(next);
        return true;
    }

    private bool FinishRetreat(Piece unit)
    {
        if (ApplyCommand(unit.Side,[unit.Id],null)!=null)
            return false;
        BeginPosting(pieces[unit.Id],null);
        return true;
    }

    private void BeginPosting(Piece unit,int? barracks)
    {
        var posted = unit with { Automatic = new(barracks,false,AfterRetreat:barracks==null) };
        pieces[unit.Id] = posted;
        AssignPost(posted,Observe(unit.Side));
    }

    private void UpdatePostings()
    {
        // Stagger the once-per-second recheck, independent of render speed.
        BattleView? blue = null, gold = null;
        foreach (var unit in pieces.Values)
        {
            if (unit.Automatic==null || unit.Response!=null ||
                unit.Id%TicksPerSecond!=Tick%TicksPerSecond || unit.ReadyAt==Tick)
                continue;
            var view = unit.Side==Side.Blue ? blue ??= Observe(Side.Blue) : gold ??= Observe(Side.Gold);
            AssignPost(unit,view);
        }
    }

    private void AssignPost(Piece unit, BattleView view)
    {
        var order = unit.Automatic!;
        var line = Map.Lines[(int)unit.Side];
        var home = Map.Base(unit.Side);
        var current = unit.Target ?? unit.Cell;
        // Read live friendly reservations so two barracks can finish on the
        // same tick. Hidden opponents must not affect destination choice.
        var friends = pieces.Values.Where(p=>p.Id!=unit.Id && p.Side==unit.Side &&
            p.Kind!=Kind.Biplane).ToArray();
        var blocked = Blocked(unit,view);
        var claimed = new HashSet<Cell>();
        var stationed = new List<(Cell Cell,Kind Kind)>();
        foreach (var other in friends)
        {
            if (other.Kind.GroundTroop() && other.Target is Cell dest)
                claimed.Add(dest);
            if (other.Response?.Destination is Cell shelter)
                claimed.Add(shelter);
            var spot = other.Automatic!=null ? other.Target ?? other.Cell : other.Cell;
            stationed.Add((spot,other.Kind));
        }

        bool Free(Cell c) => !blocked.Contains(c) && !claimed.Contains(c) && !breaches.Contains(c);
        bool Clear(Cell c) => !stationed.Any(p=>(p.Kind==Kind.Flame || unit.Kind==Kind.Flame) &&
            Math.Abs(c.X-p.Cell.X)<=1 && Math.Abs(c.Y-p.Cell.Y)<=1);
        bool Reachable(Cell c) => c==unit.Cell ||
            board.Route(unit.Cell,c,blocked,breaches,leaveHouse:unit.Garrisoned)!=null;

        if (unit.Kind!=Kind.Pioneer)
        {
            // Keep a valid place unless a better line or safe spacing becomes
            // available. Do not send settled squads back and forth to even gaps.
            bool keep = order.Trench && Free(current) && Reachable(current);
            if (keep && line.Front.Contains(current) && Clear(current))
                return;
            foreach (var row in new[]{line.Front,line.Rear})
            foreach (bool separated in new[]{true,false})
            {
                if (keep && row.Contains(current) && (!separated || Clear(current)))
                    return;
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
                var seats = row.Where(c=>Free(c) && (!separated || Clear(c)))
                    .OrderByDescending(Gap).ThenBy(c=>c.Distance(home)).ThenBy(c=>c.Distance(unit.Cell));
                foreach (var seat in seats)
                {
                    if (!Reachable(seat))
                        continue;
                    Set(seat,order.BarracksId,true);
                    return;
                }
            }
        }

        // Wait off the exits. Reuse an existing spot while the line is full.
        var schools = friends.Where(p=>p.Kind==Kind.Barracks && p.Ready(Tick))
            .OrderBy(p=>p.Id!=order.BarracksId).ThenBy(p=>p.Cell.Distance(unit.Cell)).ThenBy(p=>p.Id).ToArray();
        foreach (var school in schools)
        {
            int Distance(Cell c) => c.Distance(school.Cell);
            bool Allowed(Cell c) => !board.Trenches.Contains(c) && Free(c) &&
                !schools.Any(b=>b.Cell.Distance(c)<=1);
            if (!order.Trench && order.BarracksId==school.Id && Distance(current) is >=2 and <=6 &&
                Allowed(current) && Reachable(current))
                return;
            var waiting = board.Cells().Where(c=>Distance(c) is >=2 and <=6 && board.Open(c) && Allowed(c)).ToArray();
            foreach (var group in waiting.GroupBy(c=>(Crowded:!Clear(c),Far:Distance(c) is <3 or >4))
                .OrderBy(g=>g.Key))
            {
                var place = board.Closest(unit.Cell,group.ToHashSet(),blocked,breaches,unit.Garrisoned);
                if (place is Cell stop)
                {
                    Set(stop,school.Id,false);
                    return;
                }
            }
        }
        // No barracks left, or no way out. Remain available for a vacancy.
        Set(unit.Cell,null,false);

        void Set(Cell at,int? barracks,bool trench)
        {
            if (at==current && order.BarracksId==barracks && order.Trench==trench)
                return;
            pieces[unit.Id] = unit with
            {
                Target = at==unit.Cell ? null : at,
                Automatic = order with { BarracksId=barracks, Trench=trench }
            };
        }
    }
}
