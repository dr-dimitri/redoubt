using System.Collections.Immutable;

namespace Redoubt;

public enum MarchTactic { Closed, Flexible, Objective }

// A detour has no detail. A screen keeps the same IDs until they return,
// fall or receive a direct command. Only the owning side sees its platoons.
public sealed record MarchContact(int Enemy, Cell At, int Range, int Started, int Seen, ImmutableArray<int> Detail)
{
    public bool Bypass => Detail.IsEmpty;
    public bool Clear(Cell cell) => !cell.Within(At,Range);
    public bool Includes(Piece p) => Detail.Contains(p.Id);
}

public sealed partial class Battle
{
    private const int ScreenDuration = 12*TicksPerSecond;
    private const int ContactGrace = TicksPerSecond;

    public string? SetTactic(Side side,int number,MarchTactic tactic)
    {
        if (Paused || Finished) return "Partie angehalten";
        var groups=platoons[(int)side];
        if (!Enum.IsDefined(tactic) || !groups.TryGetValue(number,out var group))
            return "Zug oder Taktik nicht verfügbar";
        if (tactic==MarchTactic.Closed) group=Recall(group);
        groups[number]=group with { Tactic=tactic };
        return null;
    }

    public string? RecallScreen(Side side,int number)
    {
        if (Paused || Finished) return "Partie angehalten";
        var groups=platoons[(int)side];
        if (!groups.TryGetValue(number,out var group) || group.Contact is not { Bypass:false })
            return "Keine Sicherung im Einsatz";
        groups[number]=Recall(group);
        return null;
    }

    private Platoon Recall(Platoon group)
    {
        if (group.Contact is not { } contact) return group;
        return group with
        {
            Contact=null, Returning=contact.Bypass ? group.Returning : contact,
            ReleasedEnemy=contact.Enemy, ResumeAt=Tick+3*TicksPerSecond
        };
    }

    // A validated order overrides the detail immediately, even between ticks.
    private Platoon LeaveDetail(Platoon group,int id)
    {
        if (group.Leader==id) return Recall(group);
        if (group.Screen is not { } contact || !contact.Detail.Contains(id)) return group;
        var rest=contact.Detail.Remove(id);
        if (group.Returning!=null)
            return group with { Returning=rest.IsEmpty ? null : contact with { Detail=rest } };
        return rest.IsEmpty ? Recall(group) with { Returning=null } :
            group with { Contact=contact with { Detail=rest } };
    }

    private Platoon? FormationOf(Piece unit) => unit.PlatoonNumber is int n ?
        platoons[(int)unit.Side].GetValueOrDefault(n) : null;

    // Only the assigned contact can be passed. Other targets, forced stops,
    // manual orders and the ordinary rules for combat still apply.
    private bool PassContact(Piece unit,Piece enemy)
    {
        if (unit.Target!=null || unit.Station==null || unit.Directed) return false;
        var group=FormationOf(unit);
        return group?.Returning is { } returning && returning.Includes(unit) ?
            enemy.Id==returning.Enemy : enemy.Id==group?.Contact?.Enemy;
    }

    private static int DetailLimit(int effective) => effective>=8 ? 2 : effective>=6 ? 1 : 0;
    private static bool Fit(Piece p) => !p.Kind.SupportRole() && p.Health*2>p.Stats.Health &&
        !p.Joining && Available(p) && !p.Garrisoned;
    private static int DistanceSquared(Cell a,Cell b) =>
        (a.X-b.X)*(a.X-b.X)+(a.Y-b.Y)*(a.Y-b.Y);

    private Platoon PlanContact(Platoon group,Piece officer,Piece[] members,BattleView view,bool conducting)
    {
        var order=group.Order;
        bool marching=conducting && group.Tactic!=MarchTactic.Closed &&
            order?.Task is Mission.Position or Mission.Capture or Mission.Patrol &&
            !officer.Cell.Within(order.Goal,3);
        if (group.ReleasedEnemy is int prior && !view.Contacts.Any(p=>p.Id==prior))
            group=group with { ReleasedEnemy=null };
        if (!marching) return Recall(group);
        if (group.Contact==null && Tick<group.ResumeAt) return group;

        var threats=Threats(view);
        bool Clear(Cell c) => !threats.Any(t=>t.Stats.Reaches(t.Cell,c));
        var goal=order!.Goal;
        if (group.Contact is { } active)
        {
            if (!active.Bypass && Tick-active.Started>=ScreenDuration) return Recall(group);
            var target=threats.FirstOrDefault(p=>p.Id==active.Enemy);
            if (target==null)
                return Tick-active.Seen>=ContactGrace ? Recall(group) : group;
            bool leaving=target.Cell!=active.At &&
                DistanceSquared(target.Cell,officer.Cell)>DistanceSquared(active.At,officer.Cell);
            if (leaving || target.Cell.Within(goal,target.Stats.Range+1) ||
                officer.Cell.Within(target.Cell,target.Stats.Range) ||
                (officer.Waiting || target.Cell!=active.At) &&
                board.Route(officer.Cell,goal,TravelObstacles(view,officer),breaches,allowed:Clear)==null)
                return Recall(group);
            if (active.Bypass)
            {
                if (!members.Any(p=>p.Cell.Within(target.Cell,Platoon.Radius))) return Recall(group);
            }
            else
            {
                var detail=members.Where(active.Includes).ToArray();
                if (members.Count(Fit)<6 || detail.Any(p=>p.Health*2<=p.Stats.Health) ||
                    !detail.Any(p=>Available(p) && CanEngage(p,target))) return Recall(group);
                // Allow the column to clear the first step before checking
                // the tail. React to withdrawals and heavy damage immediately.
                if (Tick-active.Started>=TicksPerSecond && !members.Any(p=>!active.Includes(p) &&
                    Available(p) && !p.Joining && target.Stats.Reaches(target.Cell,p.Cell))) return Recall(group);
            }
            return group with { Contact=active with { At=target.Cell, Seen=Tick } };
        }

        // Do not split in a crossfire or at the objective. Work from the
        // visible side snapshot, never from a hidden target or its orders.
        var nearby=threats.Where(t=>officer.Cell.Within(t.Cell,Platoon.Radius)).ToArray();
        if (nearby.Length!=1) return group;
        var enemy=nearby[0];
        if (enemy.Id==group.ReleasedEnemy || enemy.Cell.Within(goal,enemy.Stats.Range+1) ||
            !Clear(officer.Cell) || officer.Health*2<=officer.Stats.Health) return group;
        if (group.Returning is { } returning) members=members.Where(p=>!returning.Includes(p)).ToArray();
        var troops=members.Where(p=>p.Cell.Within(officer.Cell,Platoon.Radius) && Fit(p)).ToArray();
        if (troops.Length==0) return group;
        var sites=FixedSites(view);
        var direct=board.Route(officer.Cell,goal,sites,breaches);
        if (direct is not { Length:>0 }) return group;
        bool exposed=members.Any(p=>Available(p) && !p.Joining && enemy.Stats.Reaches(enemy.Cell,p.Cell));
        if (!exposed && !direct.Any(c=>enemy.Stats.Reaches(enemy.Cell,c))) return group;
        var path=board.Route(officer.Cell,goal,sites,breaches,allowed:Clear);
        if (path is not { Length:>0 }) return group;
        bool urgent=order.Task==Mission.Capture && view.Map.TrenchVictory &&
            view.RivalScore>=VictoryScore-30 && view.Control[order.Zone]!=view.Side;
        int extra=group.Tactic==MarchTactic.Objective || urgent ? 7 : 3;
        if (path.Length>direct.Length+extra) return group;

        // A safe detour always wins. Once in contact only a weak flank
        // contact can be covered, never a nest or the only way forward.
        ImmutableArray<int> detailIds=[];
        if (exposed)
        {
            int limit=DetailLimit(troops.Length);
            if (group.Returning!=null || limit==0 || enemy.Kind is not (Kind.Infantry or Kind.Pioneer or Kind.Officer) ||
                direct.Take(Platoon.Radius).Any(c=>c.Within(enemy.Cell,1)) ||
                threats.Any(t=>t.Id!=enemy.Id && troops.Any(p=>t.Stats.Reaches(t.Cell,p.Cell)))) return group;
            bool CanReturn(Piece p) => board.Route(p.Cell,path[0],sites,breaches,allowed:Clear)!=null;
            var candidates=troops.Where(p=>p.Kind!=Kind.Flame && CanEngage(p,enemy) &&
                p.Cell.Within(enemy.Cell,enemy.Stats.Range+1) && CanReturn(p))
                .OrderBy(p=>p.Kind==Kind.Pioneer).ThenByDescending(p=>view.Cover(p.Cell))
                .ThenBy(p=>p.Kind!=Kind.Infantry).ThenByDescending(p=>p.Health*100/p.Stats.Health)
                .ThenBy(p=>p.Id);
            int needed=enemy.Kind==Kind.Infantry && enemy.Health*2>enemy.Stats.Health ? 2 : 1;
            detailIds=[..candidates.Take(Math.Min(limit,needed)).Select(p=>p.Id)];
            if (detailIds.IsEmpty || !troops.Any(p=>!detailIds.Contains(p.Id) && p.Kind!=Kind.Pioneer)) return group;
        }
        return group with { Contact=new(enemy.Id,enemy.Cell,enemy.Stats.Range,Tick,Tick,detailIds) };
    }

    private Platoon ArrangeDetail(Platoon group,Piece officer,Piece[] members,BattleView view,
        HashSet<Cell> occupied,HashSet<Cell> reserved)
    {
        if (group.Screen is not { } contact) return group;
        var remaining=contact.Detail;
        var target=view.Contacts.FirstOrDefault(p=>p.Id==contact.Enemy);
        foreach (var unit in members.Where(contact.Includes))
        {
            if (!Available(unit))
            {
                SetStation(unit,null,false);
                continue;
            }
            if (group.Returning!=null)
            {
                if (unit.Cell.Within(officer.Cell,4) &&
                    !Threats(view).Any(p=>p.Stats.Reaches(p.Cell,unit.Cell)))
                    remaining=remaining.Remove(unit.Id);
                else Assemble(unit,officer.Cell,view,reserved);
                continue;
            }
            // One step into cover, never towards a retreating opponent.
            var station=unit.Cell;
            if (target!=null && Level(unit)>=Autonomy.Protection && !view.Cover(unit.Cell))
            {
                bool WayBack(Cell c) => !board.Trenches.Contains(c) || board.Trenches.Contains(unit.Cell) ||
                    board.Route(c,officer.Cell,FixedSites(view),breaches)!=null;
                var cover=board.PassingPlaces(unit.Cell,occupied,breaches).Where(c=>
                    view.Cover(c) && !reserved.Contains(c) &&
                    DistanceSquared(c,target.Cell)>=DistanceSquared(unit.Cell,target.Cell) &&
                    CanEngage(unit with { Cell=c },target) && !view.Incoming.Any(s=>s.Impact.Contains(c)) && WayBack(c));
                int Crowd(Cell c) => Level(unit)<Autonomy.Support ? 0 :
                    members.Where(p=>p.Id!=unit.Id).Sum(p=>Crowding(unit.Kind,c,p.Kind,p.Cell));
                station=cover.OrderBy(Crowd).ThenBy(c=>c.Distance(officer.Cell)).FirstOrDefault(unit.Cell);
            }
            SetStation(unit,station,false);
            reserved.Add(station);
        }
        if (remaining==contact.Detail) return group;
        return group with { Returning=remaining.IsEmpty ? null : contact with { Detail=remaining } };
    }
}
