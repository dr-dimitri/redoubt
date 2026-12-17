namespace Redoubt;

// Immutable decisions are calculated entirely from a side's observation.
// The same allocation is available to the player, with a smaller set of
// eligible squads and without orders to assault the opposing headquarters.
internal readonly record struct Directive(int Id, Cell Goal, Duty Duty);

// Only the geometric part of target planning survives a new observation.
// Reservations, mobile units and travel times are checked anew for each choice.
internal sealed class PlanningRoutes
{
    private readonly Board board;
    private readonly Side side;
    private readonly HashSet<Cell> breaches;
    internal readonly IReadOnlySet<Cell> Sites;
    private readonly Dictionary<(Cell,Cell,int,bool),Cell[]?> paths = [];

    private PlanningRoutes(BattleView view, HashSet<Cell> sites)
    {
        board = view.Board;
        side = view.Side;
        breaches = new(view.Breaches);
        Sites = sites;
    }

    internal static PlanningRoutes For(BattleView view, PlanningRoutes? previous = null)
    {
        var sites = view.Own.Concat(view.Contacts).Where(p => !p.Kind.Mobile()).OccupiedCells();
        return previous != null && previous.side == view.Side && previous.board == view.Board &&
            previous.Sites.SetEquals(sites) && previous.breaches.SetEquals(view.Breaches)
            ? previous : new(view,sites);
    }

    internal Cell[]? Route(Piece unit, Cell target, int reach = 0)
    {
        var key = (unit.Cell,target,reach,unit.Garrisoned);
        if (paths.TryGetValue(key,out var path)) return path;
        if (paths.Count >= 512) paths.Clear();
        return paths[key] = board.Route(unit.Cell,target,Sites,breaches,reach,unit.Garrisoned);
    }
}

internal sealed partial class Strategy(BattleView view, Difficulty difficulty, bool delegated,
    TargetEvaluator? evaluate = null, Action<TargetChoice,int>? record = null, PlanningRoutes? previous = null)
{
    private readonly Cell home = view.Map.Base(view.Side);
    private readonly Cell rival = view.Map.Base(view.Side.Other());
    internal PlanningRoutes Routes { get; } = PlanningRoutes.For(view,previous);
    private readonly HashSet<Cell> reserved = [];
    private readonly List<Directive> orders = [];
    private readonly List<Piece> available = [];
    private readonly int[] assigned = new int[view.Control.Length];

    private bool CanDirect(Piece p, bool freeOnly) => p.PlatoonNumber==null && p.Kind.GroundTroop() &&
        !p.Kind.SupportRole() && p.Ready(view.Tick) && p.Response==null &&
        p.Repairing==null && p.RepairOrder==null && p.Assignment is not AmbushOrder &&
        (!delegated || view.Level(p)==Autonomy.Independent) &&
        (!freeOnly || !p.Directed && !p.Garrisoned && !p.CanRelease);

    // Same view, participants and destination checks as the classical planner.
    // Query a fresh planner before assigning anything. Never advance the battle.
    internal IEnumerable<(int Unit, int Zone)> Choices(IReadOnlySet<int>? busy)
    {
        Collect(busy,freeOnly:true);
        foreach (var unit in available)
            for (int i=0;i<view.Map.Zones.Count;i++)
                if (Destination(unit,view.Map.Zones[i].Sites()) != null)
                    yield return (unit.Id,i);
    }

    private void Collect(IReadOnlySet<int>? busy, bool freeOnly)
    {
        foreach (var unit in view.Own.OrderBy(p => p.Id))
        {
            if (CanDirect(unit,freeOnly) && busy?.Contains(unit.Id) != true)
            {
                available.Add(unit);
                continue;
            }
            Battle.ReservePlaces(unit,reserved);
            if (!unit.Kind.Captures() || !unit.Ready(view.Tick))
                continue;
            var at = unit.Target ?? unit.Station ?? unit.Cell;
            reserved.Add(at);
            for (int i = 0; i < assigned.Length; i++)
                if (view.Map.Zones[i].Contains(at))
                    assigned[i]++;
        }
    }

    internal IReadOnlyList<Directive> Plan(IReadOnlySet<int>? busy = null)
    {
        Collect(busy,freeOnly:delegated);
        if (available.Count == 0)
            return orders;
        if (!view.Map.TrenchVictory)
            DefendHome();
        if (!delegated && !view.Map.TrenchVictory)
            PlanHeadquarters();
        else
            AllocateZones(available.Count);

        return orders;
    }

    private void Issue(Piece unit, Cell goal, Duty duty)
    {
        available.Remove(unit);
        reserved.Add(goal);
        if (unit.Duty != duty || (unit.Target ?? unit.Cell) != goal || unit.Automatic != null)
            orders.Add(new(unit.Id,goal,duty));
    }

    private void DefendHome()
    {
        if (view.Own.SingleOrDefault(p => p.Kind == Kind.HQ) is not Piece hq)
            return; // Practice continues after the loss of a headquarters.
        var threats = view.Contacts.Where(p => p.Kind.Captures() &&
            hq.Area.Within(p.Cell, difficulty == Difficulty.Schwer ? 9 : 6)).ToArray();
        // Damage without a visible attacker justifies a guard, but tells us
        // nothing about the unseen attacker's location.
        if (threats.Length == 0 && (hq.AlertUntil <= view.Tick ||
            view.Contacts.Any(p => p.Kind == Kind.Biplane && hq.Area.Within(p.Cell,8))))
            return;
        int guards = difficulty == Difficulty.Leicht ? 1 :
            Math.Min(4, Math.Max(1,threats.Length) + (hq.Health * 2 < hq.Stats.Health ? 1 : 0));
        if (difficulty == Difficulty.Schwer && threats.Length > 0 &&
            threats.Any(p => p.Stats.Reaches(p.Cell,hq.Nearest(p.Cell))))
            guards++;
        int onSite = view.Own.Count(p => p.Kind.Captures() && !available.Contains(p) &&
            p.Ready(view.Tick) && !p.Underground(view.Tick) && hq.Area.Within(p.Cell,4));
        var approach = threats.MinBy(p => (p.Cell.Distance(home),p.Id))?.Cell ?? rival;
        var posts = hq.Area.Cells().SelectMany(Board.Cardinal).SelectMany(c => Board.Cardinal(c).Append(c)).Distinct()
            .Where(c => view.Board.Open(c) && !Routes.Sites.Contains(c)).ToArray();
        foreach (var guard in available.OrderBy(p => p.Cell.Distance(home) -
            (p.Duty?.Kind == DutyKind.Defence ? 4 : 0)).ThenByDescending(p => p.Health).ToArray())
        {
            if (onSite >= guards)
                break;
            // Do not recall the only squad already completing a winning push.
            if (!delegated && view.Map.Headquarters(view.Side.Other()).Within(guard.Cell,guard.Stats.Range) &&
                view.Contacts.Any(p => p.Kind == Kind.HQ && p.Health * 4 < p.Stats.Health))
                continue;
            var candidates = posts.OrderBy(c => c.Distance(approach) + c.Distance(guard.Cell) / 3 -
                (guard.Duty?.Kind == DutyKind.Defence && (guard.Target ?? guard.Cell) == c ? 6 : 0));
            if (Destination(guard,candidates) is not Cell spot)
                continue;
            Issue(guard,spot,new(DutyKind.Defence));
            onSite++;
        }
    }

    private void PlanHeadquarters()
    {
        var target = view.Contacts.FirstOrDefault(p => p.Kind == Kind.HQ);
        bool close = target != null && target.Health * 3 <= target.Stats.Health;
        bool opening = view.Tick < Battle.TicksPerSecond * (difficulty switch
        {
            Difficulty.Leicht => 40, Difficulty.Normal => 28, _ => 20
        });
        // Keep anyone already close to the winning objective on task.
        foreach (var unit in available.Where(p => view.Map.Headquarters(view.Side.Other()).Within(p.Cell,8) ||
            p.Duty?.Kind == DutyKind.Headquarters && p.Cell.Distance(rival) < p.Cell.Distance(home)).ToArray())
            if (CanReachHeadquarters(unit))
                Issue(unit,rival,new(DutyKind.Headquarters));

        bool pushing = orders.Any(o => o.Duty.Kind == DutyKind.Headquarters) ||
            view.Own.Any(p => p.Duty?.Kind == DutyKind.Headquarters && p.Cell.Distance(rival)<p.Cell.Distance(home));
        bool regroup = difficulty == Difficulty.Schwer && view.Tick < 300*Battle.TicksPerSecond &&
            view.Control.Any(owner => owner != view.Side);
        int reserve = opening || pushing || regroup ? available.Count : Math.Max(0, available.Count - 1);
        if (!opening && close && difficulty != Difficulty.Leicht)
            reserve = 0;
        else if (!opening)
        {
            int budget = difficulty == Difficulty.Leicht ? 1 : 2;
            reserve = Math.Min(reserve,budget);
        }
        AllocateZones(reserve);
        foreach (var unit in available.ToArray())
        {
            if (CanReachHeadquarters(unit))
                Issue(unit,rival,new(DutyKind.Headquarters));
        }
        AllocateZones(available.Count);
    }

    private bool CanReachHeadquarters(Piece unit) => Routes.Route(unit,rival,unit.Stats.Range) != null;

    private int Priority(int i)
    {
        var section = view.Map.Zones[i];
        var owner = view.Control[i];
        var progress = view.Captures[i];
        int rivals = view.Contacts.Count(p => p.Kind.Captures() && p.Cell.Within(section.Cell,5));
        bool losing = progress.Claimant == view.Side.Other();
        int value = owner == view.Side ? 42 : 62;
        if (difficulty != Difficulty.Leicht)
        {
            if (owner == view.Side.Other()) value += 13;
            if (progress.Contested || losing) value += 23;
            value += Math.Min(2,rivals) * 7;
        }
        if (view.Front is { } front)
        {
            if (i==front.Active) value+=front.Next==null ? 112 : 64;
            if (i==front.Next) value+=96;
        }
        else if (difficulty == Difficulty.Schwer && view.Map.TrenchVictory)
        {
            // If current possession would lose the race to 300, converting an
            // enemy trench both slows their clock and speeds up ours.
            int mine = view.Control.Count(c => c == view.Side);
            int theirs = view.Control.Count(c => c == view.Side.Other());
            bool behind = (Battle.VictoryScore - view.Score) * theirs >=
                (Battle.VictoryScore - view.RivalScore) * mine;
            if (owner == view.Side.Other() && behind) value += 19;
            if (owner == view.Side && losing) value += 30 + progress.Ticks / 2;
            if (progress.Claimant == view.Side) value += 10;
        }
        // Diminishing returns spread the first squads across the front.
        return value - assigned[i] * 26 - (assigned[i] > 0 ? 20 : 0);
    }

    private void AllocateZones(int slots)
    {
        if (slots == 0 || available.Count == 0)
            return;
        var priorities = Enumerable.Range(0,assigned.Length).Select(Priority).ToArray();
        var blocked = new HashSet<(int Id,int Zone)>();
        var full = new bool[assigned.Length];
        while (slots > 0 && available.Count > 0)
        {
            Piece? best = null;
            int zone = -1, highest = int.MinValue;
            foreach (var unit in available)
            for (int i = 0; i < assigned.Length; i++)
            {
                if (full[i] || blocked.Contains((unit.Id,i))) continue;
                var area = view.Map.Zones[i];
                int distance = unit.Cell.Distance(area.Cell);
                bool staying = unit.Duty?.Zone == i;
                int value = priorities[i] - distance + (staying ? 16 : 0);
                if (area.Contains(unit.Cell)) value += 23;
                if (!view.Map.TrenchVictory && unit.Kind == Kind.Pioneer) value += 25;
                if (value <= highest) continue;
                best = unit;
                highest = value;
                zone = i;
            }
            if (best == null)
                break;
            if (ZoneDestination(best,zone,out int travel) is not Cell goal)
            {
                // Once all sites are reserved, the remaining squads would
                // each try the same full section in this planning pass.
                if (view.Map.Zones[zone].Sites().All(c => reserved.Contains(c) || Routes.Sites.Contains(c) || !view.Board.Open(c)))
                    full[zone] = true;
                else
                    blocked.Add((best.Id,zone));
                continue;
            }
            slots--;
            // Special computer duties (e.g. leaving a house) still follow
            // their ordinary rules. Only free squads cross the model boundary.
            if (CanDirect(best,true))
            {
                var selection=ChooseZone(best,zone,goal,travel);
                if (selection==null)
                {
                    // An invalid reply or a pass never cancels a valid order.
                    available.Remove(best);
                    reserved.Add(best.Target ?? best.Cell);
                    if (best.Duty is { Kind:DutyKind.Zone } old)
                    {
                        Journeys[best.Id]=ObserveJourney(best,old.Zone);
                        Count(old.Zone);
                    }
                    continue;
                }
                (zone,goal)=selection.Value;
                Journeys[best.Id]=ObserveJourney(best,zone);
            }
            Issue(best,goal,new(DutyKind.Zone,zone));
            Count(zone);
        }

        void Count(int zone)
        {
            priorities[zone] -= assigned[zone] == 0 ? 46 : 26;
            assigned[zone]++;
        }
    }

    private (int Zone,Cell Goal)? ChooseZone(Piece unit,int ranked,Cell goal,int travel)
    {
        var proposed=ReviewZone(unit,ranked,goal,travel);
        if (evaluate==null && record==null) return (proposed.Zone,proposed.Goal);
        var choice=Alternatives(unit,ranked,proposed.Zone,proposed.Goal,proposed.Travel);
        int index=evaluate==null ? choice.Reference : choice.Select(evaluate(choice));
        record?.Invoke(choice,index);
        if (index<0 || choice.Options[index].Zone<0) return null;
        var selected=choice.Options[index];
        return (selected.Zone,selected.Goal);
    }

    // Review only the winning assignment. Most squads keep their zone in
    // the first pass, so ordinary play need not project every alternative.
    private (int Zone,Cell Goal,int Travel) ReviewZone(Piece unit,int zone,Cell goal,int travel)
    {
        var proposed=(zone,goal,travel);
        if (delegated && !view.Map.TrenchVictory) return proposed;
        if (unit.Duty is { Kind:DutyKind.Zone, Zone:var old })
        {
            if (old==zone) return proposed;
            if (ZoneDestination(unit,old,out int remaining) is Cell current)
                return KeepZone(unit,old,remaining,zone,travel) ? (old,current,remaining) : proposed;
        }

        // Keep the sole squad on the priority objective. Compare reachable
        // sites after earlier reservations, not just distances to centres.
        if (delegated || view.Control[zone]!=view.Side.Other() ||
            available.Count==1 && assigned.All(n=>n==0)) return proposed;
        for (int i=0;i<assigned.Length;i++)
        {
            if (view.Control[i]!=view.Side || ZoneDestination(unit,i,out int ticks) is not Cell site ||
                ticks>=travel) continue;
            // Avoid oscillating between HQ duty and a nearby post. Within
            // one slow planning interval require progress towards the HQ.
            if (unit.Duty?.Kind==DutyKind.Headquarters && site.Distance(rival)>=unit.Cell.Distance(rival) &&
                (ticks<4*Battle.TicksPerSecond || site.Distance(home)<=unit.Cell.Distance(home))) continue;
            (zone,goal,travel)=(i,site,ticks);
        }
        return (zone,goal,travel);
    }

    private bool KeepZone(Piece unit,int old,int remaining,int zone,int travel)
    {
        if (ObserveJourney(unit,old).Stalled>=3) return false;
        if (!view.Map.TrenchVictory)
        {
            // Occupation gives immediate income. Let the original allocation
            // split the squads if another already covers a rival objective.
            return view.Control[old]!=view.Side.Other() || assigned[old]==0;
        }
        if (view.Front is { } front)
            return old==zone || old==front.Active && zone!=front.Next && assigned[old]==0;
        if (view.Control[zone]==view.Side && view.Captures[zone].Claimant==view.Side.Other())
            return false;
        int left=Seconds(view.RivalScore,view.Control.Count(c=>c==view.Side.Other()));
        if (!BeforeDeadline(old,remaining,left) && BeforeDeadline(zone,travel,left))
            return false;
        if (view.Map.Zones[old].Contains(unit.Cell))
            return view.Captures[old].Claimant==view.Side;
        // A free player squad can change course once its original section
        // belongs to us and the planner has picked a section yet to take.
        if (delegated) return view.Control[old]!=view.Side || view.Control[zone]==view.Side;
        // The computer can send a spare squad to a neutral section, unless
        // the first section is itself still contested and unclaimed.
        return view.Control[zone]!=null || assigned[old]==0 ||
            view.Control[old]==null && view.Captures[old].Contested;
    }

    private Cell? ZoneDestination(Piece unit,int zone,out int travel)
    {
        var area=view.Map.Zones[zone];
        // Close the gap to a visible contact within a long section.
        var contact=view.Contacts.Where(p=>p.Kind.Captures() && area.Contains(p.Cell))
            .MinBy(p=>p.Cell.Distance(unit.Cell));
        var sites=area.Sites().OrderBy(c=>contact!=null && !unit.Stats.Reaches(c,contact.Cell))
            .ThenBy(c=>c!=unit.Cell).ThenBy(c=>c!=unit.Target).ThenBy(c=>c.Distance(unit.Cell));
        return Destination(unit,sites,out travel);
    }

    private Cell? Destination(Piece unit, IEnumerable<Cell> candidates) => Destination(unit,candidates,out _);

    private Cell? Destination(Piece unit, IEnumerable<Cell> candidates,out int travel)
    {
        travel=0;
        foreach (var cell in candidates)
        {
            if (reserved.Contains(cell) || Routes.Sites.Contains(cell) || !view.Board.Open(cell) ||
                view.Own.Any(p => p.Id != unit.Id && !p.Kind.Airborne() && p.Occupies(cell)))
                continue;
            if (unit.Cell==cell) return cell;
            var path=Routes.Route(unit,cell);
            if (path==null) continue;
            // First move on the next free tick. Cooldowns follow each step
            // except the last, when the unit is already inside the zone.
            travel=Battle.ArrivalTicks(view,unit,path);
            return cell;
        }
        return null;
    }
}
