using System.Collections.Immutable;

namespace Redoubt;

// The two groups exchange roles, not orders. Individual destinations stay
// in Station and are fixed for the duration of a bound.
public sealed record MarchBound(int Number,int Started,Cell Rear,Cell Front,
    ImmutableArray<int> Moving,ImmutableArray<int> Covering)
{
    internal int? ClearSince { get; init; }
    public bool CheckingRoute => ClearSince!=null;
    public string MovingName => Number%2==1 ? "A" : "B";
    public string CoverName => Number%2==1 ? "B" : "A";
    public bool Includes(int id) => Moving.Contains(id) || Covering.Contains(id);
    internal bool AtPosts(Piece officer,IEnumerable<Piece> members) =>
        officer.Cell==Rear && members.All(p=>!Moving.Contains(p.Id) || p.Cell==p.Station);
}

public sealed partial class Battle
{
    private const int BoundDuration=8*TicksPerSecond;

    // Keep commitments while squads are moving. A threatened command post
    // or a warned impact on the formation cannot wait for the handoff.
    private Platoon ReviewBound(Platoon group,MarchBound bound,Piece officer,Piece[] members,
        BattleView view,PlatoonOrder order,Piece[] threats)
    {
        if (threats.Any(t=>t.Stats.Reaches(t.Cell,officer.Cell) || t.Stats.Reaches(t.Cell,bound.Rear)) ||
            view.Incoming.Any(s=>members.Any(p=>(p.Id==officer.Id || bound.Includes(p.Id)) &&
                (s.Impact.Contains(p.Cell) || p.Station is Cell post && s.Impact.Contains(post)))))
            return group with { Bound=null, Decision=null, ResumeAt=Tick+3*TicksPerSecond };
        if (!bound.AtPosts(officer,members)) return group;

        var next=AssessContact(group with { Bound=null,Decision=null },officer,members,view,order,threats);
        if (next.Decision==null || next.Decision.Choice.Action==MarchAction.Advance)
        {
            int since=bound.ClearSince ?? Tick;
            if (Tick-since<ContactGrace)
                return group with { Bound=bound with { ClearSince=since } };
            return next;
        }
        if (next.Contact!=null) return next;
        return next with { Bound=bound with { ClearSince=null } };
    }

    private Platoon ArrangeBound(Platoon group,Piece officer,Piece[] members,BattleView view,
        bool conducting,HashSet<Cell> occupied,HashSet<Cell> reserved)
    {
        var bound=group.Bound;
        bool automatic=group.Tactic is MarchTactic.Flexible or MarchTactic.Objective;
        var baseline=automatic ? group.Decision : null;
        Platoon EndBound() => bound==null ? group : group with { Bound=null,
            Decision=group.Decision?.Choice.Action==MarchAction.Bounding ? null : group.Decision };
        if (!conducting || group.Screen!=null || group.Contact!=null || Tick<group.ResumeAt || officer.Garrisoned ||
            officer.Health*2<=officer.Stats.Health ||
            group.Order is not { Task:Mission.Position or Mission.Capture or Mission.Patrol } order ||
            officer.Cell.Within(order.Goal,order.Task==Mission.Capture ? Platoon.Radius : 3))
            return EndBound();

        // Never exchange roles on a timer. If a post cannot be reached,
        // let the normal formation negotiate the bottleneck before retrying.
        // A rejected proposal must leave the existing decision and timers intact.
        Platoon Together() => automatic && bound==null ? group : EndBound() with { ResumeAt=Tick+3*TicksPerSecond };
        bool Eligible(Piece p) => Fit(p) && p.Ready(Tick) && p.Cell.Within(officer.Cell,Platoon.Radius);
        if (bound==null && members.Count(Eligible)<4) return group;
        if (bound!=null)
        {
            if (members.Count(p=>bound.Includes(p.Id) && Eligible(p))!=bound.Moving.Length+bound.Covering.Length)
                return Together();
            bool arrived=bound.AtPosts(officer,members);
            if (bound.CheckingRoute || !arrived)
            {
                if (!arrived && Tick-bound.Started>=BoundDuration) return Together();
                foreach (var p in members)
                    if ((bound.Includes(p.Id) || p.Id==officer.Id) && p.Station is Cell post) reserved.Add(post);
                FollowBound(bound,officer,members,view,reserved);
                return group;
            }
        }

        var rear=bound?.Front ?? officer.Cell;
        var threats=Threats(view);
        bool Exposed(Cell c) => threats.Any(t=>t.Stats.Reaches(t.Cell,c));
        if (rear.Within(order.Goal,3) || Exposed(rear) || rear!=officer.Cell && occupied.Contains(rear))
            return Together();
        var route=board.Route(rear,order.Goal,FixedSites(view),view.Breaches);
        if (route is not { Length:>3 } || board.Trenches.Contains(rear) ||
            board.Trenches.Contains(route[0]) || board.Trenches.Contains(route[1])) return Together();
        int blockers=0;
        bool guarded=false;
        int engaged=0;
        if (automatic)
        {
            // Only visible contacts threatening the local stretch of the order
            // justify a bound. A flank contact alone is handled by PlanContact.
            foreach (var t in threats)
            {
                if (t.Id==group.ReleasedEnemy || !ThreatensRoute(t,route)) continue;
                blockers++;
                if (t.Cell.Within(order.Goal,t.Stats.Range+1)) guarded=true;
                if (members.Any(p=>Available(p) && !p.Kind.SupportRole() && !p.Joining && p.Ready(Tick) &&
                    p.Cell.Within(officer.Cell,Platoon.Radius) && CanEngage(p,t))) engaged++;
            }
            if (blockers==0 || bound==null && route.Length<=4) return EndBound();
        }
        var front=route[1];
        int Forward(Cell c) => (c.X-rear.X)*(front.X-rear.X)+(c.Y-rear.Y)*(front.Y-rear.Y);
        int Across(Cell c) => (c.Y-rear.Y)*(front.X-rear.X)-(c.X-rear.X)*(front.Y-rear.Y);
        ImmutableArray<int> moving, covering;
        if (bound==null)
        {
            // Separate lanes keep the line of stationary squads passable.
            // The flank already engaging a threat takes the first watch.
            var ready=members.Where(Eligible).OrderBy(p=>Across(p.Cell)).ThenBy(p=>Forward(p.Cell)).ToArray();
            int split=ready.Length/2;
            bool Engaged(Piece p) => threats.Any(t=>CanEngage(p,t));
            if (ready.Take(split).Count(Engaged)>ready.Skip(split).Count(Engaged)) Array.Reverse(ready);
            moving=[..ready.Take(split).Select(p=>p.Id)];
            covering=[..ready.Skip(split).Select(p=>p.Id)];
        }
        else
        {
            moving=bound.Covering;
            covering=bound.Moving;
        }

        // Leave the centre lane for the officer. Commit no stations until
        // everyone in the moving group has a reachable, distinct place.
        var next=new MarchBound((bound?.Number ?? 0)+1,Tick,rear,front,moving,covering);
        var places=Nearby(front,4).Where(c=>board.Open(c) && BoundStep(view,next,c) &&
            !reserved.Contains(c) && !occupied.Contains(c) && c!=front && c!=route[0] &&
            Forward(c)>0 && Forward(front)-Forward(c) is >=0 and <=2 &&
            c.Within(officer.Cell,Platoon.Radius)).ToHashSet();
        if (places.Count<moving.Length) return Together();
        var posts=new Dictionary<int,Cell>();
        int arrival=0;
        var blocked=new HashSet<Cell>(occupied);
        var advance=members.Where(p=>moving.Contains(p.Id)).OrderByDescending(p=>Forward(p.Cell)).ToArray();
        bool left=advance.Average(p=>Across(p.Cell))<=members.Where(p=>covering.Contains(p.Id)).Average(p=>Across(p.Cell));
        foreach (var p in advance) blocked.Remove(p.Cell);
        foreach (var p in advance)
        {
            var line=places.OrderBy(Exposed)
                .ThenBy(c=>left ? Across(c)>=0 : Across(c)<=0)
                .ThenByDescending(c=>view.Level(p)>=Autonomy.Protection && view.Cover(c))
                .ThenBy(c=>Math.Abs(Forward(c)-Forward(front)))
                .ThenBy(c=>p.Cell.Distance(c)).ThenBy(c=>c.Y).ThenBy(c=>c.X);
            foreach (var c in line)
            {
                var path=board.Route(p.Cell,c,blocked,view.Breaches,allowed:at=>BoundStep(view,next,at));
                if (path==null) continue;
                if (baseline!=null) arrival=Math.Max(arrival,ArrivalTicks(view,p,path));
                posts.Add(p.Id,c);
                places.Remove(c);
                break;
            }
            if (!posts.ContainsKey(p.Id)) return Together();
        }
        if (baseline!=null)
        {
            if (arrival>BoundDuration) return Together();
            // On a handoff the officer follows to the former front. Compare
            // with his actual approach, not the next two steps beyond it.
            var approach=bound==null ? route[..2] : board.Route(officer.Cell,rear,FixedSites(view),
                view.Breaches,allowed:c=>BoundStep(view,next,c) && !Exposed(c));
            if (approach==null) return Together();
            int delay=Math.Max(0,arrival-ArrivalTicks(view,officer,approach));
            var decision=baseline.CompareBound(new(blockers,guarded,posts.Values.Count(view.Cover),delay,
                blockers==engaged));
            group=group with { Decision=decision };
            if (decision.Choice.Action!=MarchAction.Bounding) return Together();
        }
        SetStation(officer,rear,false);
        reserved.Add(rear);
        foreach (var p in members.Where(p=>next.Includes(p.Id)))
        {
            var post=posts.GetValueOrDefault(p.Id,p.Cell);
            SetStation(p,post,false);
            reserved.Add(post);
        }
        FollowBound(next,officer,members,view,reserved);
        return group with { Bound=next };
    }

    private static bool BoundStep(BattleView view,MarchBound bound,Cell at) =>
        at.Within(bound.Rear,Platoon.Radius) && !view.Board.Trenches.Contains(at) &&
        !view.Incoming.Any(s=>s.Impact.Contains(at));

    private void FollowBound(MarchBound bound,Piece officer,Piece[] members,BattleView view,HashSet<Cell> reserved)
    {
        foreach (var p in members)
        {
            if (p.Id==officer.Id || bound.Includes(p.Id)) continue;
            if (!Available(p)) SetStation(p,null,false);
            else if (!p.Cell.Within(officer.Cell,3)) Assemble(p,officer.Cell,view,reserved);
            else
            {
                SetStation(p,p.Cell,false);
                reserved.Add(p.Cell);
            }
        }
    }
}
