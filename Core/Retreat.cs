using System.Collections.Immutable;

namespace Redoubt;

// A reserved trench or support position, distinct from a fallback at a building.
public sealed record RetreatToPost(Posting Post) : Assignment(OrderKind.Retreat);

// Keep each squad's real retreat destination reserved during a short stop.
// The moving group must actually reach the next line before roles can change.
public sealed record Rearguard(int Started, int Number, ImmutableArray<int> Covering,
    ImmutableDictionary<int,Cell> Departures, ImmutableArray<int> Threats)
{
    public string Label => Number==0 ? $"Rückzug · Nachhut ({Covering.Length})" :
        $"Rückzug · {(Number%2==1 ? "B" : "A")} sichert";
    public bool Includes(int id) => Covering.Contains(id) || Departures.ContainsKey(id);
    internal bool Ready(Piece p) => Departures.TryGetValue(p.Id,out var start) &&
        p.Cell.Distance(start)>=2;
    internal bool Holds(Piece p) => Covering.Contains(p.Id) || Number>0 && Ready(p);
}

public sealed partial class Battle
{
    // Shift+T is a direct order to every ready foot unit. Keep each officer
    // in charge of his own manoeuvre even when several platoons take part.
    public string RetreatAll(Side side)
    {
        if (Paused || Finished) return "Partie angehalten";
        var view=Observe(side);
        var troops=view.Own.Where(p=>p.Kind.GroundTroop() && p.Ready(Tick)).OrderBy(p=>p.Id).ToArray();
        if (troops.Length==0) return "Keine einsatzbereiten Fußtrupps";
        bool trenches=Map.Lines[(int)side].Front.Count>0;
        if (trenches) ReturnToLine(view,troops);
        foreach (var group in troops.GroupBy(p=>p.PlatoonNumber))
        {
            if (group.Key is int n && platoons[(int)side][n] is { Leader:int id } platoon &&
                group.FirstOrDefault(p=>p.Id==id) is Piece leader)
                WithdrawPlatoon(view,platoon,leader,group,true);
            else
            {
                // A later replacement must not resume a search cancelled
                // by the general withdrawal while the platoon had no leader.
                if (group.Key is int number && platoons[(int)side][number] is { Order.Sweep:not null } orphan)
                    platoons[(int)side][number]=orphan with { Order=null };
                if (!trenches)
                    foreach (var p in group) WithdrawFoot(p,view,null);
            }
        }
        int waiting=troops.Count(p=>pieces[p.Id].Waiting);
        return $"Rückzug · {troops.Length} Fußtrupps"+(waiting==0 ? "" : $" · {waiting} warten");
    }

    private bool WithdrawPlatoon(BattleView view,Platoon group,Piece officer,IEnumerable<Piece> members,bool all)
    {
        Cell goal;
        if (Map.Lines[(int)view.Side].Front.Count>0)
        {
            if (!all) ReturnToLine(view,[..members.Where(p=>p.Id==officer.Id || p.CanFollowPlatoon)]);
            goal=pieces[officer.Id].Target ?? officer.Cell;
        }
        else
        {
            if (!WithdrawToLandmark(officer,view,null,out var anchor))
            {
                if (!all) return false;
                AwaitRetreat(officer);
            }
            foreach (var p in members.Where(p=>p.Id!=officer.Id && (all || p.CanFollowPlatoon)))
                WithdrawFoot(p,view,anchor);
            goal=anchor?.Cell ?? Map.Base(view.Side);
        }
        platoons[(int)view.Side][group.Number]=group with
        {
            Order=new(Mission.Retreat,goal), Contact=null, Returning=null,
            Decision=null, Bound=null, Guard=null, ReleasedEnemy=null, ResumeAt=0, Regrouping=[]
        };
        return true;
    }

    private bool AtLine(Piece unit)
    {
        var line=Map.Lines[(int)unit.Side];
        return !breaches.Contains(unit.Cell) && (line.Front.Contains(unit.Cell) || line.Rear.Contains(unit.Cell));
    }

    private void WithdrawFoot(Piece unit,BattleView view,Piece? anchor)
    {
        if (!Withdraw(unit,view,anchor))
            AwaitRetreat(unit);
    }

    private void ReturnToLine(BattleView view,Piece[] troops)
    {
        // A column can initially surround one of its members. Keep starting
        // cells for their owners until their new posts have been assigned.
        ApplyCommand(view.Side,troops.Select(p=>p.Id),null);
        var departing=troops.Where(p=>!AtLine(p) || board.Ladders.Contains(p.Cell)).Select(p=>p.Id).ToHashSet();
        void Send(Piece p)
        {
            if (!WithdrawToPost(pieces[p.Id],view,departing) && !WithdrawToLandmark(p,view,null,out _))
                AwaitRetreat(p);
        }
        foreach (var p in troops.Where(p=>!p.Kind.SupportRole() && p.Kind!=Kind.Pioneer)) Send(p);

        var line=Map.Lines[(int)view.Side];
        var marching=troops.Select(p=>pieces[p.Id]).Where(p=>p.Assignment is RetreatToPost { Post.Trench:true });
        // The last reservations can put a flamethrower next to a squad
        // assigned earlier. Resolve spacing before anyone starts walking.
        foreach (var p in marching)
        {
            var post=((RetreatToPost)p.Assignment!).Post;
            if (ChoosePost(p,view,post,departing) is { Post.Trench:true } plan && plan.At!=p.Target)
                pieces[p.Id]=p with { Target=plan.At };
        }
        var obstacles=view.Own.Concat(view.Contacts).Where(p=>p.Kind!=Kind.Biplane && !departing.Contains(p.Id)).OccupiedCells();
        foreach (var row in marching.GroupBy(p=>line.Front.Contains(p.Target!.Value)))
            MatchTrenchPositions(row,line,obstacles);

        // The other foot units can now choose seats near their own squads.
        view=Observe(view.Side);
        foreach (var p in troops.Where(p=>p.Kind.SupportRole() || p.Kind==Kind.Pioneer)) Send(p);
    }

    private bool WithdrawToPost(Piece unit,BattleView view,IReadOnlySet<int>? departing=null)
    {
        var line=Map.Lines[(int)unit.Side];
        if (line.Front.Count==0) return false;
        var order=new Posting(null,AtLine(unit),AfterRetreat:true);
        // Use the same passage rules for planning and execution, including
        // a ladder already manned by an automatic defender.
        var mover=unit with { Target=null, Automatic=null, Assignment=new RetreatToPost(order) };
        if (ChoosePost(mover,view,order,departing) is not { } plan) return false;
        if (departing==null) ApplyCommand(unit.Side,[unit.Id],null);
        SetRetreatPost(pieces[unit.Id],plan.At,plan.Post);
        return true;
    }

    private void SetRetreatPost(Piece unit,Cell goal,Posting post)
    {
        if (goal!=unit.Cell)
        {
            pieces[unit.Id]=unit with { Target=goal, Automatic=null, Assignment=new RetreatToPost(post),
                Entering=houses.GetValueOrDefault(goal)>0 };
            return;
        }
        if (post.Bunker is { } visit)
            post=post with { Bunker=visit with { InsideAt=Tick+visit.Trail.Length } };
        pieces[unit.Id]=unit with { Target=null, Assignment=null, Automatic=post, Entering=false,
            DefenceHouse=unit.Garrisoned, Repairing=null };
    }

    // A full rally point delays the retreat, it must not reinstate an attack.
    private void AwaitRetreat(Piece unit)
    {
        ApplyCommand(unit.Side,[unit.Id],null);
        pieces[unit.Id]=pieces[unit.Id] with { Assignment=new(OrderKind.Retreat), Waiting=true };
    }

    // Approach the assigned post from open ground where possible. Entering
    // at a different squad's seat can trap the column between two defenders.
    public static Cell[]? RetreatPath(BattleView view,Piece unit,Cell goal,IReadOnlySet<Cell> occupied)
    {
        int Cost(Cell c) => c!=goal && view.Board.Trenches.Contains(c) && !view.Board.Exit(c,view.Breaches) ? 8 : 0;
        return view.Board.WeightedRoute(unit.Cell,goal,occupied,view.Breaches,Cost,
            enterHouse:unit.Entering,firstStep:Blocked(unit,view));
    }

    internal static Func<Cell,bool> SafeSupportRoute(BattleView view,bool avoidShells=true)
    {
        var threats=Threats(view);
        return c=>!threats.Any(t=>t.Stats.Reaches(t.Cell,c)) &&
            (!avoidShells || !view.Incoming.Any(s=>s.Impact.Contains(c)));
    }

    private Cell? LeaveImpact(Piece unit,Cell goal,HashSet<Cell> occupied)
    {
        if (!incoming.Any(s=>s.Impact.Contains(unit.Cell))) return null;
        return board.PassingPlaces(unit.Cell,occupied,breaches)
            .Where(c=>!incoming.Any(s=>s.Impact.Contains(c)))
            .OrderBy(c=>c.Distance(goal)).ThenBy(c=>Map.TravelTicks(unit.Cell,c))
            .Cast<Cell?>().FirstOrDefault();
    }

    private Cell[] PlatoonPositions(Piece unit,BattleView view,bool returning)
    {
        var members=unit.PlatoonNumber is int n ?
            view.Members(n).Where(p=>p.Id!=unit.Id && p.Ready(Tick) && !p.Underground(Tick)).ToArray() : [];
        var troops=members.Where(p=>p.Automatic is {AfterRetreat:true,Trench:true} ||
            p.Assignment is RetreatToPost { Post.Trench:true }).ToArray();
        if (troops.Length==0 && !returning)
        {
            troops=members.Where(p=>!p.Kind.SupportRole() && p.Withdrawing).ToArray();
            if (troops.Length==0) troops=members.Where(p=>p.Kind!=Kind.Medic).ToArray();
        }
        return troops.Select(p=>p.Withdrawing ? p.Target ?? p.Cell : p.Cell).ToArray();
    }

    // On maps without a trench line follow the platoon to its rally point.
    private Cell? SupportPlace(Piece unit,BattleView view)
    {
        var line=Map.Lines[(int)unit.Side];
        var positions=PlatoonPositions(unit,view,returning:false);
        var blocked=Blocked(unit,view);
        var claimed=Reserved(unit);
        var safe=SafeSupportRoute(view);
        bool Free(Cell c) => board.Open(c) && !board.Trenches.Contains(c) && safe(c) &&
            !blocked.Contains(c) && !claimed.Contains(c) &&
            !view.Own.Any(p=>p.Kind==Kind.Flame && (p.Target ?? p.Cell).Distance(c)<=2);
        var choices=positions.SelectMany(c=>Nearby(c,3)).Distinct().Where(Free)
            .OrderBy(line.BeyondFront)
            .ThenBy(c=>Board.Cardinal(c).Any(board.Trenches.Contains))
            .ThenByDescending(c=>positions.Count(at=>c.Within(at,Platoon.Radius)))
            .ThenBy(c=>positions.Sum(at=>c.Distance(at))-(view.Cover(c) ? 4 : 0)-(c==(unit.Target ?? unit.Cell) ? 2 : 0))
            .ThenBy(c=>c.Distance(unit.Cell));
        foreach (var c in choices)
        {
            if (c==unit.Cell || board.Route(unit.Cell,c,blocked,breaches,leaveHouse:unit.Garrisoned,
                allowed:safe)!=null) return c;
        }
        return null;
    }

    private Platoon ArrangeRetreat(Platoon group,Piece officer,Piece[] members,BattleView view)
    {
        var guard=group.Guard;
        if (!group.Regrouping.IsEmpty) group=group with { Regrouping=[] };
        if (!officer.Withdrawing || officer.Health*2<=officer.Stats.Health)
            return guard==null ? group : group with { Guard=null };
        var column=members.Where(p=>p.Assignment?.Kind==OrderKind.Retreat && p.Target!=null &&
            p.Cell.Within(officer.Cell,Platoon.Radius)).ToArray();
        if (column.Length<2 || view.Incoming.Any(s=>column.Any(p=>s.Impact.Contains(p.Cell))))
            return group with { Guard=null, ResumeAt=0 };
        // Let the last watch catch up. Only the leading, sheltered part of
        // the column may pause, never a squad in the enemy's field of fire.
        Platoon Gather()
        {
            if (guard==null && Tick>=group.ResumeAt) return group;
            var safe=SafeSupportRoute(view);
            int Distance(Piece p) => p.Cell.Distance(group.Order!.Goal);
            int rear=column.Max(Distance);
            int wait=group.Tactic==MarchTactic.Objective ? TicksPerSecond : 2*TicksPerSecond;
            return group with { Guard=null, ResumeAt=guard==null ? group.ResumeAt : Tick+wait,
                Regrouping=[..column.Where(p=>safe(p.Cell) && Distance(p)+2<rear).Select(p=>p.Id)] };
        }
        if (Tick<group.ResumeAt) return Gather();
        var threats=Threats(view).Where(t=>column.Any(p=>t.Stats.Reaches(t.Cell,p.Cell) && ClearSight(t,p))).ToArray();
        if (threats.Length==0) return Gather();

        bool CanCover(Piece p) => threats.Any(t=>CanEngage(p,t));
        var fit=column.Where(p=>!p.Kind.SupportRole() && p.Kind!=Kind.Flame && !p.Garrisoned &&
            p.Health*2>p.Stats.Health).ToArray();
        if (fit.Length<2) return Gather();
        bool depleted=members.Length*2<=group.Strength.Length+1 || fit.Length*2<column.Count(p=>!p.Kind.SupportRole());
        int pressure=threats.Sum(t=>MarchDecision.Power(t.Kind,HealthPercent(t)));
        int strength=fit.Sum(p=>MarchDecision.Power(p.Kind,HealthPercent(p)));
        bool heavy=threats.Length>1 || threats[0].Kind is Kind.Nest or Kind.Sniper or Kind.Flame ||
            pressure*2>=strength;
        bool alternate=!depleted && fit.Length>=4 && (group.Tactic==MarchTactic.Bounding ||
            group.Tactic==MarchTactic.Flexible && heavy);
        var targets=threats.Select(p=>p.Id).ToImmutableArray();
        if (guard!=null)
        {
            // A change of orders, serious injury or a blocked passage must
            // never leave the rear guard waiting for an impossible relief.
            int limit=group.Tactic==MarchTactic.Objective || depleted ? 2*TicksPerSecond : BoundDuration;
            var watch=fit.Where(p=>guard.Covering.Contains(p.Id)).ToArray();
            if (Tick-guard.Started>=limit || watch.Length!=guard.Covering.Length || !watch.Any(CanCover) ||
                guard.Number>0 && !alternate) return Gather();
            var moving=column.Where(p=>guard.Departures.ContainsKey(p.Id)).ToArray();
            if (moving.Length!=guard.Departures.Count) return Gather();
            if (!moving.All(guard.Ready))
                return guard.Threats.SequenceEqual(targets) ? group : group with { Guard=guard with { Threats=targets } };
            if (guard.Number>0 && moving.All(p=>fit.Contains(p)) && moving.Any(CanCover))
                return ChangeWatch(guard.Number+1,moving,watch);
            // If relief cannot fire back, keep the old watch and let the
            // exposed group move out of range instead of freezing both.
            if (!moving.Any(CanCover) && moving.Any(p=>threats.Any(t=>t.Stats.Reaches(t.Cell,p.Cell))))
                return group with { Guard=guard with { Number=0,Threats=targets } };
            return Gather();
        }

        // Prefer protected firing positions. No one moves towards a contact.
        var ready=fit.Where(CanCover)
            .OrderByDescending(p=>threats.Any(t=>CanEngage(p,t) && MarchCover(view,p,t.Cell)))
            .ThenByDescending(p=>HealthPercent(p)).ThenByDescending(p=>p.Stats.Range).ThenBy(p=>p.Id).ToArray();
        if (ready.Length==0) return group;
        if (alternate && ready.Length>=fit.Length/2)
        {
            var watch=ready.Take(fit.Length/2).ToArray();
            return ChangeWatch(1,watch,fit.Except(watch).ToArray());
        }
        int count=depleted || group.Tactic==MarchTactic.Objective || fit.Length<6 ? 1 : 2;
        var detail=ready.Take(count).ToArray();
        return ChangeWatch(0,detail,fit.Except(detail).ToArray());

        Platoon ChangeWatch(int number,Piece[] covering,Piece[] moving) => group with
        {
            Guard=new(Tick,number,[..covering.Select(p=>p.Id)],moving.ToImmutableDictionary(p=>p.Id,p=>p.Cell),targets)
        };
    }
}
