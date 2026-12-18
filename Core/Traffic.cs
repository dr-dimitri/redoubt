namespace Redoubt;

public sealed partial class Battle
{
    // Planning ignores a temporary obstruction. Execution always checks
    // physical occupancy, including hidden enemies and both diagonal corners.
    private static bool Leaving(Piece unit) =>
        (unit.Kind.GroundTroop() || unit.Assignment is GunMove) && !unit.WindowOrder && !unit.Halted &&
        (unit.Response!=null ? unit.Response.Destination : unit.Target ?? unit.Station) is Cell goal && goal!=unit.Cell &&
        (unit.RepairOrder==null || !unit.Cell.Within(goal,PioneerRadius));

    private static bool CanYield(Board board,Piece mover,Piece guard,int tick)
    {
        // A newly occupied ladder may be the only way back through a full
        // line. Only automatic defenders can pass a returning comrade here.
        if (mover.Assignment is RetreatToPost && guard.Side==mover.Side && board.Ladders.Contains(guard.Cell) &&
            guard.Automatic is {Trench:true} && guard.Target==null && guard.Response==null &&
            !guard.Directed && !guard.Firing(tick) && guard.AlertUntil<=tick)
            return true;
        if (guard.Side!=mover.Side || !guard.Kind.GroundTroop() || !guard.Ready(tick) ||
            guard.Directed || guard.CanRelease || guard.HoldingCover || guard.Garrisoned ||
            guard.Assignment!=null || guard.Target!=null ||
            guard.Response!=null || guard.Treating!=null || guard.Repairing!=null ||
            guard.PlatoonNumber!=null || guard.Station!=null || guard.Duty!=null ||
            guard.Firing(tick) || guard.AlertUntil>tick)
            return false;
        // Automatically posted guards can still pass a commanded squad
        // inside a full trench. Never move a local guard out of its area.
        return mover.Automatic==null && (guard.Automatic==null ||
            guard.Automatic.Trench && board.Trenches.Contains(mover.Cell) && board.Trenches.Contains(guard.Cell));
    }

    private static bool CanPass(Board board,Piece mover,Piece other,int tick)
    {
        if (other.Id==mover.Id || other.Side!=mover.Side) return false;
        // Route around a squad that has stopped to fire. Assault columns
        // queue for their assigned trench entrance.
        if (Leaving(other))
            return mover.Assignment is TrenchOrder || !other.FightingOnMarch;
        return CanYield(board,mover,other,tick);
    }

    public static HashSet<Cell> TravelObstacles(BattleView view,Piece unit) =>
        TravelObstacles(view.Board,unit,view.Tick,view.Own.Concat(view.Contacts));

    private static HashSet<Cell> TravelObstacles(Board board,Piece unit,int tick,IEnumerable<Piece> units)
    {
        var blocked=units.Where(p=>p.Id!=unit.Id && p.Kind!=Kind.Biplane &&
            (p.Side==unit.Side ? !CanPass(board,unit,p,tick) : !p.Concealed)).OccupiedCells();
        if (unit.WaitFor is Cell goal) blocked.Add(goal);
        return blocked;
    }

    private bool OnTheWay(Piece unit,Cell goal,BattleView view) =>
        (unit.MoveAt>Tick || queue.ContainsKey(unit.Id) || unit.FightingOnMarch) &&
        !view.Own.Concat(view.Contacts).Any(p=>p.Kind!=Kind.Biplane && p.Occupies(goal) &&
            (p.Side!=unit.Side || !Leaving(p)));

    private readonly record struct MovePlan(Piece Unit,Cell[] Path,bool Enter=false)
    {
        public Cell Next => Path[0];
        public int Priority => Unit.Directed && Unit.Assignment is not GunMove {Automatic:true} ? 0 :
            Unit.Station!=null ? 1 : Unit.Response!=null ? 2 : 3;
    }

    // Only the age of an unfulfilled request for the same next cell carries
    // over. A new order, departure or loss cannot leave a permanent lock.
    private Dictionary<int,(Cell Next,int Since)> queue = [];

    private void MoveColumn(List<MovePlan> plans,HashSet<Cell> occupied)
    {
        if (plans.Count==0)
        {
            queue.Clear();
            return;
        }
        var prior=queue;
        int Since(MovePlan plan) => prior.TryGetValue(plan.Unit.Id,out var last) && last.Next==plan.Next
            ? last.Since : Tick;
        plans.Sort((a,b)=>(a.Priority,Since(a),a.Unit.Id).CompareTo((b.Priority,Since(b),b.Unit.Id)));
        var first=new Dictionary<(Side,Cell),MovePlan>();
        foreach (var plan in plans)
            first.TryAdd((plan.Unit.Side,plan.Next),plan);

        // Repeat only while someone has actually vacated a field. This lets
        // the whole file advance on its normal beat even with reversed IDs.
        bool progress;
        do
        {
            progress=false;
            foreach (var plan in plans)
            {
                var unit=plan.Unit;
                var next=plan.Next;
                // Reserve a free step for the head of the queue. At an
                // occupied entrance a squad already inside may still need
                // to pass the guard before anyone outside can move in.
                if (!ReferenceEquals(pieces[unit.Id],unit) ||
                    !occupied.Contains(next) && first[(unit.Side,next)].Unit.Id!=unit.Id ||
                    !board.CornerClear(unit.Cell,next,occupied)) continue;
                bool swap=false;
                if (occupied.Contains(next))
                {
                    var guard=pieces.Values.FirstOrDefault(p=>p.Side==unit.Side && p.Kind.GroundTroop() && p.Cell==next);
                    if (guard==null || guard.MoveAt>Tick) continue;
                    if (CanYield(board,unit,guard,Tick))
                    {
                        if (!MakeRoom(guard,plan,plans,occupied)) continue;
                        swap=pieces[guard.Id].Cell==unit.Cell;
                    }
                    else
                    {
                        if (!Leaving(guard) || !PassColumn(plan,first,occupied)) continue;
                        swap=true;
                    }
                }
                if (unit.Kind.Artillery()) StepGun(unit,plan.Next,occupied);
                else StepTroop(unit,plan.Next,occupied,plan.Enter);
                if (swap) occupied.Add(unit.Cell);
                progress=true;
            }
        } while (progress);

        queue=[];
        foreach (var plan in plans)
        {
            var unit=plan.Unit;
            if (!ReferenceEquals(pieces[unit.Id],unit)) continue;
            queue[unit.Id]=(plan.Next,Since(plan));
            if (unit.Station!=null && !unit.Waiting) pieces[unit.Id]=unit with { Waiting=true };
        }
    }

    // Trace the squads waiting to enter the field behind the leader.
    // A head-on pair or a closed loop can move together. Validate the
    // entire loop before changing any cell. The leader steps last.
    private bool PassColumn(MovePlan leader,Dictionary<(Side,Cell),MovePlan> first,HashSet<Cell> occupied)
    {
        if (leader.Unit.Garrisoned) return false;
        var behind=leader.Unit.Cell;
        var followers=new List<MovePlan>();
        while (behind!=leader.Next)
        {
            if (!first.TryGetValue((leader.Unit.Side,behind),out var plan) ||
                !ReferenceEquals(pieces[plan.Unit.Id],plan.Unit) || !plan.Unit.Kind.GroundTroop() ||
                plan.Unit.Garrisoned || !board.CornerClear(plan.Unit.Cell,behind,occupied)) return false;
            followers.Add(plan);
            behind=plan.Unit.Cell;
        }
        foreach (var plan in followers) StepTroop(plan.Unit,plan.Next,occupied,false);
        return true;
    }

    private bool MakeRoom(Piece guard,MovePlan request,List<MovePlan> plans,HashSet<Cell> occupied)
    {
        var from=guard.Cell;
        var mover=request.Unit;
        if (mover.Assignment is RetreatToPost && board.Ladders.Contains(from) && guard.Automatic is {Trench:true} post)
        {
            // A legal swap at the ladder, with the original seat reserved
            // until the other squad has stepped off it.
            if (mover.Garrisoned || incoming.Any(s=>s.Impact.Contains(mover.Cell))) return false;
            StepTroop(guard,mover.Cell,occupied,false);
            pieces[guard.Id]=pieces[guard.Id] with { Automatic=null,Target=from,Assignment=new RetreatToPost(post) };
            return true;
        }
        var reserved=Reserved(guard);
        foreach (var plan in plans)
            if (plan.Unit.Side==guard.Side && plan.Unit.Id!=mover.Id)
            {
                reserved.Add(plan.Next);
                if (plan.Path.Length>1) reserved.Add(plan.Path[1]);
            }
        bool Safe(Cell c) => !incoming.Any(s=>s.Impact.Contains(c)) &&
            !Map.Zones.Any(z=>z.Contains(from) && !z.Contains(c)) &&
            (!board.Trenches.Contains(from) || board.Trenches.Contains(c) && !breaches.Contains(c));
        int Crowd(Cell c) => pieces.Values.Where(p=>p.Side==guard.Side && p.Id!=guard.Id &&
            p.Id!=mover.Id && p.Kind.GroundTroop()).Sum(p=>Crowding(guard.Kind,c,p.Kind,p.Cell));
        var place=board.PassingPlaces(from,occupied,breaches)
            .Where(c=>!reserved.Contains(c) && Safe(c) && !request.Path.Contains(c))
            .OrderBy(c=>from.Distance(c)).ThenBy(Crowd).ThenBy(c=>Map.TravelTicks(from,c))
            .Cast<Cell?>().FirstOrDefault();
        if (place==null && !mover.Garrisoned && board.Trenches.Contains(from)==board.Trenches.Contains(mover.Cell) &&
            Safe(mover.Cell))
            place=mover.Cell;
        if (place==null && mover.Assignment is TrenchOrder assault && assault.Section.Contains(from))
            return ShiftLine(guard,mover,assault,occupied,reserved);
        if (place is not Cell free) return false;
        StepTroop(guard,free,occupied,false);
        return true;
    }

    // At a packed trench entrance a single sidestep may be impossible.
    // Find the closest gap along the line, then move from the gap back to
    // the entrance. No squad takes more than one normal, legal step.
    private bool ShiftLine(Piece guard,Piece mover,TrenchOrder order,HashSet<Cell> occupied,HashSet<Cell> reserved)
    {
        var line=new Queue<Piece>();
        var previous=new Dictionary<Cell,Piece>();
        line.Enqueue(guard);
        while (line.TryDequeue(out var current))
        {
            foreach (var next in board.TrenchLinks(current.Cell))
            {
                if (next==guard.Cell || previous.ContainsKey(next) || !order.Section.Contains(next) ||
                    breaches.Contains(next) || incoming.Any(s=>s.Impact.Contains(next)) ||
                    reserved.Contains(next) && next!=mover.Target) continue;
                previous.Add(next,current);
                if (occupied.Contains(next))
                {
                    var ally=pieces.Values.FirstOrDefault(p=>p.Cell==next && p.MoveAt<=Tick &&
                        CanYield(board,mover,p,Tick));
                    if (ally!=null) line.Enqueue(ally);
                    continue;
                }
                var gap=next;
                while (previous.TryGetValue(gap,out var unit))
                {
                    StepTroop(unit,gap,occupied,false);
                    gap=unit.Cell;
                }
                return true;
            }
        }
        return false;
    }
}
