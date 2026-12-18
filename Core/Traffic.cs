using System.Collections.Immutable;

namespace Redoubt;

// Commit only as far as the first free cell beyond a friendly obstruction.
// The rest of the march is still replanned after each ordinary step.
internal sealed record TroopPassage(ImmutableArray<Cell> Steps, ImmutableArray<Cell> Corners)
{
    internal bool Reserves(Cell c) => Steps.Contains(c) || Corners.Contains(c);
    internal void Reserve(HashSet<Cell> cells)
    {
        cells.UnionWith(Steps);
        cells.UnionWith(Corners);
    }
}

public sealed partial record Piece
{
    internal TroopPassage? Passage { get; init; }
    internal Cell StopCell => Passage?.Steps[^1] ?? Cell;
    internal bool BlocksSite(Cell cell) => Occupies(cell) || Passage?.Reserves(cell)==true;
}

public sealed partial class Battle
{
    // Planning ignores a temporary obstruction. Execution always checks
    // physical occupancy, including hidden enemies and both diagonal corners.
    private static bool Leaving(Piece unit) => unit.Passage!=null ||
        (unit.Kind.GroundTroop() || unit.Assignment is GunMove) && !unit.WindowOrder && !unit.Halted &&
        (unit.Response!=null ? unit.Response.Destination : unit.Target ?? unit.Station) is Cell goal && goal!=unit.Cell &&
        (unit.RepairOrder==null || !unit.Cell.Within(goal,PioneerRadius));

    private static bool CanYield(Board board,Piece mover,Piece guard,int tick)
    {
        if (guard.Passage!=null || guard.Side!=mover.Side || !guard.Kind.GroundTroop() || !guard.Ready(tick) ||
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

    private static bool CanPass(Board board,Piece mover,Piece other,int tick,bool share=true)
    {
        if (other.Id==mover.Id || other.Side!=mover.Side) return false;
        if (share && mover.Kind.GroundTroop() && other.Kind.GroundTroop() && other.Ready(tick) && !other.Garrisoned)
            return true;
        if (Leaving(other))
            return mover.Assignment is TrenchOrder || !other.FightingOnMarch;
        return CanYield(board,mover,other,tick);
    }

    public static HashSet<Cell> TravelObstacles(BattleView view,Piece unit) =>
        TravelObstacles(view.Board,unit,view.Tick,view.Own.Concat(view.Contacts));

    private static HashSet<Cell> TravelObstacles(Board board,Piece unit,int tick,IEnumerable<Piece> units,bool share=true)
    {
        var blocked=units.Where(p=>p.Id!=unit.Id && p.Kind!=Kind.Biplane &&
            (p.Side==unit.Side ? !CanPass(board,unit,p,tick,share) : !p.Concealed)).OccupiedCells();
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

        // Keep a passage clear even when the previous occupant moves out.
        var reserved=new HashSet<Cell>();
        foreach (var p in pieces.Values)
            if (p.Passage is { } passage)
            {
                reserved.Add(p.Cell);
                passage.Reserve(reserved);
            }
        occupied.UnionWith(reserved);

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
                    if (reserved.Contains(next) || reserved.Contains(unit.Cell)) continue;
                    var guard=pieces.Values.FirstOrDefault(p=>p.Side==unit.Side && p.Kind.GroundTroop() && p.Cell==next);
                    if (guard==null || guard.MoveAt>Tick) continue;
                    if (unit.Kind.GroundTroop() && plan.Path.Length>1 && !Leaving(guard)) continue;
                    if (CanYield(board,unit,guard,Tick))
                    {
                        if (!MakeRoom(guard,plan,plans,occupied,reserved)) continue;
                        swap=pieces[guard.Id].Cell==unit.Cell;
                    }
                    else
                    {
                        if (!Leaving(guard) || !PassColumn(plan,first,occupied,reserved)) continue;
                        swap=true;
                    }
                }
                if (unit.Kind.Artillery()) StepGun(unit,plan.Next,occupied);
                else StepTroop(unit,plan.Next,occupied,plan.Enter);
                if (swap || reserved.Contains(unit.Cell)) occupied.Add(unit.Cell);
                progress=true;
            }
        } while (progress);

        queue=[];
        foreach (var plan in plans)
        {
            var unit=plan.Unit;
            if (!ReferenceEquals(pieces[unit.Id],unit)) continue;
            if (StartPassage(plan,occupied,reserved)) continue;
            queue[unit.Id]=(plan.Next,Since(plan));
            if (unit.Station!=null && !unit.Waiting) pieces[unit.Id]=unit with { Waiting=true };
        }
    }

    // First give the column a chance to move normally. Only a squad
    // passing through may share a cell, never two squads ending there.
    private bool StartPassage(MovePlan plan,HashSet<Cell> occupied,HashSet<Cell> reserved)
    {
        var mover=plan.Unit;
        if (!mover.Kind.GroundTroop() || plan.Path.Length<2 || !occupied.Contains(plan.Next)) return false;
        var corners=ImmutableArray.CreateBuilder<Cell>();
        var from=mover.Cell;
        for (int i=0;i<plan.Path.Length;i++)
        {
            var next=plan.Path[i];
            // A manned ladder can also lead straight into a house. Only
            // the final step may use its doorway, never an intermediate one.
            bool doorway=mover.Entering && mover.Target==next && i==plan.Path.Length-1 &&
                houses.GetValueOrDefault(next)>0;
            if (!board.Open(next) && !doorway || !board.CornerClear(from,next,occupied)) return false;
            if (i>0 && from.X!=next.X && from.Y!=next.Y && !board.Trenches.Contains(from))
            {
                corners.Add(new(from.X,next.Y));
                corners.Add(new(next.X,from.Y));
            }
            if (!occupied.Contains(next))
            {
                var passage=new TroopPassage(ImmutableArray.Create(plan.Path,1,i),corners.ToImmutable());
                StepTroop(mover,plan.Next,occupied,false);
                pieces[mover.Id]=pieces[mover.Id] with { Passage=passage };
                if (reserved.Contains(mover.Cell)) occupied.Add(mover.Cell);
                reserved.Add(plan.Next);
                passage.Reserve(reserved);
                passage.Reserve(occupied);
                return true;
            }
            var other=pieces.Values.FirstOrDefault(p=>p.Cell==next && p.Kind.GroundTroop());
            if (other==null || other.Side!=mover.Side || !other.Ready(Tick) || other.Garrisoned) return false;
            // Do not overtake the file and reserve its next step from under it.
            if (Leaving(other) && !other.FightingOnMarch && (other.Target ?? other.Station) is Cell goal &&
                i+1<plan.Path.Length && goal.Distance(plan.Path[i+1])<goal.Distance(next)) return false;
            from=next;
        }
        return false;
    }

    // A halt or a new order must not leave the squad on top of a comrade.
    // Finish the reserved steps at normal speed before resuming the order.
    private void ContinuePassages()
    {
        foreach (var unit in pieces.Values)
        {
            if (unit.Passage is not { } passage || unit.MoveAt>Tick) continue;
            var next=passage.Steps[0];
            StepTroop(unit,next,null,houses.GetValueOrDefault(next)>0);
            pieces[unit.Id]=pieces[unit.Id] with
            {
                Passage=passage.Steps.Length==1 ? null : passage with { Steps=passage.Steps.RemoveAt(0) }
            };
        }
    }

    // Trace the squads waiting to enter the field behind the leader.
    // A head-on pair or a closed loop can move together. Validate the
    // entire loop before changing any cell. The leader steps last.
    private bool PassColumn(MovePlan leader,Dictionary<(Side,Cell),MovePlan> first,HashSet<Cell> occupied,
        HashSet<Cell> reserved)
    {
        if (leader.Unit.Garrisoned) return false;
        var behind=leader.Unit.Cell;
        var followers=new List<MovePlan>();
        while (behind!=leader.Next)
        {
            if (reserved.Contains(behind) || !first.TryGetValue((leader.Unit.Side,behind),out var plan) ||
                !ReferenceEquals(pieces[plan.Unit.Id],plan.Unit) || !plan.Unit.Kind.GroundTroop() ||
                plan.Unit.Garrisoned || !board.CornerClear(plan.Unit.Cell,behind,occupied)) return false;
            followers.Add(plan);
            behind=plan.Unit.Cell;
        }
        foreach (var plan in followers) StepTroop(plan.Unit,plan.Next,occupied,false);
        return true;
    }

    private bool MakeRoom(Piece guard,MovePlan request,List<MovePlan> plans,HashSet<Cell> occupied,
        HashSet<Cell> passages)
    {
        var from=guard.Cell;
        var mover=request.Unit;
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
            return ShiftLine(guard,mover,assault,occupied,reserved,passages);
        if (place is not Cell free) return false;
        StepTroop(guard,free,occupied,false);
        return true;
    }

    // At a packed trench entrance a single sidestep may be impossible.
    // Find the closest gap along the line, then move from the gap back to
    // the entrance. No squad takes more than one normal, legal step.
    private bool ShiftLine(Piece guard,Piece mover,TrenchOrder order,HashSet<Cell> occupied,HashSet<Cell> reserved,
        HashSet<Cell> passages)
    {
        var line=new Queue<Piece>();
        var previous=new Dictionary<Cell,Piece>();
        line.Enqueue(guard);
        while (line.TryDequeue(out var current))
        {
            foreach (var next in board.TrenchLinks(current.Cell))
            {
                if (next==guard.Cell || previous.ContainsKey(next) || !order.Section.Contains(next) ||
                    passages.Contains(next) || breaches.Contains(next) || incoming.Any(s=>s.Impact.Contains(next)) ||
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
