using System.Collections.Immutable;

namespace Redoubt;

public enum MarchTactic { Closed, Flexible, Objective, Bounding }

// A detour has no detail. A screen keeps the same IDs until they return,
// fall or receive a direct command. Only the owning side sees its platoons.
public sealed record MarchContact(int Enemy, Cell At, int Range, int Started, int Seen, ImmutableArray<int> Detail)
{
    internal int? WaitUntil { get; init; }
    public bool Bypass => Detail.IsEmpty;
    public bool Clear(Cell cell) => !cell.Within(At,Range);
    public bool Includes(Piece p) => Detail.Contains(p.Id);
}

public sealed partial class Battle
{
    private const int ScreenDuration = 12*TicksPerSecond;
    private const int ContactGrace = TicksPerSecond;
    private const int LookAhead = 2*Platoon.Radius;

    // A diagonal step can change both coordinates by one.
    private static bool InReachOfMarch(Piece enemy,Cell from)
    {
        int reach=LookAhead+enemy.Stats.Range;
        return Math.Abs(enemy.Cell.X-from.X)<=reach && Math.Abs(enemy.Cell.Y-from.Y)<=reach;
    }

    private static bool ThreatensRoute(Piece enemy,Cell[] route)
    {
        for (int i=0;i<Math.Min(route.Length,LookAhead);i++)
            if (enemy.Stats.Reaches(enemy.Cell,route[i])) return true;
        return false;
    }

    public string? SetTactic(Side side,int number,MarchTactic tactic)
    {
        if (Paused || Finished) return "Partie angehalten";
        var groups=platoons[(int)side];
        if (!Enum.IsDefined(tactic) || !groups.TryGetValue(number,out var group))
            return "Zug oder Taktik nicht verfügbar";
        if (tactic==group.Tactic) return null;
        if (tactic is MarchTactic.Closed or MarchTactic.Bounding) group=Recall(group);
        groups[number]=group with { Tactic=tactic, Bound=null, Guard=null, Decision=group.Contact==null ? null : group.Decision };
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
        if (group.Contact is not { } contact) return group.Decision==null ? group : group with { Decision=null };
        return group with
        {
            Contact=null, Returning=contact.Bypass ? group.Returning : contact, Decision=null,
            ReleasedEnemy=contact.Enemy, ResumeAt=Tick+3*TicksPerSecond
        };
    }

    // A validated order overrides the detail immediately, even between ticks.
    private Platoon LeaveDetail(Platoon group,int id)
    {
        if (group.Guard is { } guard && (group.Leader==id || guard.Includes(id)))
            group=group with { Guard=null, ResumeAt=Tick+ContactGrace };
        if (group.Bound is { } bound && (group.Leader==id || bound.Includes(id)))
            group=group with { Bound=null, Decision=null };
        if (group.Leader==id) return Recall(group);
        if (group.Screen is not { } contact || !contact.Detail.Contains(id)) return group;
        var rest=contact.Detail.Remove(id);
        if (group.Returning!=null) return UpdateReturning(group,contact,rest);
        return rest.IsEmpty ? Recall(group) with { Returning=null } :
            group with { Contact=contact with { Detail=rest } };
    }

    private static Platoon UpdateReturning(Platoon group,MarchContact contact,ImmutableArray<int> remaining) =>
        group with { Returning=remaining.IsEmpty ? null : contact with { Detail=remaining },
            Decision=remaining.IsEmpty && group.Decision?.Choice.Action==MarchAction.Regroup ? null : group.Decision };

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

    private static bool Fit(Piece p) => !p.Kind.SupportRole() && p.Health*2>p.Stats.Health &&
        !p.Joining && Available(p) && !p.Garrisoned;
    private static int HealthPercent(Piece p) => 100*p.Health/p.Stats.Health;
    private static int DistanceSquared(Cell a,Cell b) =>
        (a.X-b.X)*(a.X-b.X)+(a.Y-b.Y)*(a.Y-b.Y);

    private Platoon PlanContact(Platoon group,Piece officer,Piece[] members,BattleView view,bool conducting)
    {
        if (group.ReleasedEnemy is int prior && !view.Contacts.Any(p=>p.Id==prior))
            group=group with { ReleasedEnemy=null };
        if (group.Tactic==MarchTactic.Bounding) return group;
        if (!conducting || group.Tactic==MarchTactic.Closed ||
            group.Order is not { Task:Mission.Position or Mission.Capture or Mission.Patrol } order ||
            officer.Cell==order.Goal) return Recall(group);

        var threats=Threats(view);
        if (group.Bound is { } bound)
            return ReviewBound(group,bound,officer,members,view,order,threats);
        if (group.Contact is not { } active)
            return AssessContact(group,officer,members,view,order,threats);
        bool Clear(Cell c) => !threats.Any(t=>t.Stats.Reaches(t.Cell,c));
        if (officer.Cell.Within(order.Goal,3) || officer.Health*2<=officer.Stats.Health ||
            !active.Bypass && Tick-active.Started>=ScreenDuration) return Recall(group);
        var target=threats.FirstOrDefault(p=>p.Id==active.Enemy);
        if (!Clear(officer.Cell)) return Recall(group);
        if (target!=null)
        {
            bool moved=target.Cell!=active.At;
            if (moved && DistanceSquared(target.Cell,officer.Cell)>DistanceSquared(active.At,officer.Cell) ||
                target.Cell.Within(order.Goal,target.Stats.Range+1) ||
                (officer.Waiting || moved) &&
                board.Route(officer.Cell,order.Goal,TravelObstacles(view,officer),view.Breaches,allowed:Clear)==null)
                return Recall(group);
            active=active with { At=target.Cell, Seen=Tick };
        }
        // The officer can lose the safe corridor even if the original
        // opponent has not moved. Check the detour, not just the direct line.
        bool Other(Piece t) => t.Id!=active.Enemy && t.Id!=group.ReleasedEnemy && InReachOfMarch(t,officer.Cell);
        if (threats.Any(Other))
        {
            var detour=FormationRoute(view,officer,order.Goal) ??
                board.Route(officer.Cell,order.Goal,FixedSites(view),view.Breaches,allowed:active.Clear);
            if (detour!=null && threats.Any(t=>Other(t) && ThreatensRoute(t,detour)))
            {
                var interrupted=active.Bypass ? group with { Contact=null, Decision=null } : Recall(group);
                return AssessContact(interrupted,officer,members,view,order,threats,detour);
            }
        }
        if (target==null) return Tick-active.Seen>=ContactGrace ? Recall(group) : group;
        if (active.Bypass)
        {
            if (!members.Any(p=>p.Cell.Within(target.Cell,Platoon.Radius)) &&
                (board.Route(officer.Cell,order.Goal,FixedSites(view),view.Breaches) is not { } path ||
                 !ThreatensRoute(target,path))) return Recall(group);
        }
        else
        {
            var detail=members.Where(active.Includes).ToArray();
            if (MarchSituation.GuardLimit(members.Count(Fit))<detail.Length ||
                detail.Any(p=>p.Health*2<=p.Stats.Health) ||
                threats.Any(t=>t.Id!=target.Id && (t.Cell.Within(officer.Cell,Platoon.Radius) ||
                    members.Any(p=>Available(p) && t.Stats.Reaches(t.Cell,p.Cell)))) ||
                !detail.Any(p=>Available(p) && CanEngage(p,target))) return Recall(group);
            // Allow the tail one second to clear the contact.
            if (Tick-active.Started>=TicksPerSecond && !members.Any(p=>!active.Includes(p) &&
                Available(p) && !p.Joining && target.Stats.Reaches(target.Cell,p.Cell))) return Recall(group);
        }
        return group with { Contact=active };
    }

    // Use our side's information. Once assigned, a detail keeps its members
    // until released, even if a different squad would now have a better rating.
    private Platoon AssessContact(Platoon group,Piece officer,Piece[] members,BattleView view,
        PlatoonOrder order,Piece[] threats,Cell[]? detour=null)
    {
        var goal=order.Goal;
        bool Clear(Cell c) => !threats.Any(t=>t.Stats.Reaches(t.Cell,c));
        bool Known(Piece t) => t.Id!=group.ReleasedEnemy && InReachOfMarch(t,officer.Cell);
        if (!threats.Any(Known)) return Recall(group);
        var sites=FixedSites(view);
        var direct=board.Route(officer.Cell,goal,sites,view.Breaches);
        bool Ahead(Piece t) => direct!=null && ThreatensRoute(t,direct) ||
            detour!=null && ThreatensRoute(t,detour);
        var main=members.Where(p=>group.Returning?.Includes(p)!=true &&
            p.Cell.Within(officer.Cell,Platoon.Radius) && !p.Joining && Available(p)).ToArray();
        bool Threatens(Piece t) => main.Any(p=>t.Stats.Reaches(t.Cell,p.Cell));
        var nearby=threats.Where(t=>Known(t) && (officer.Cell.Within(t.Cell,Platoon.Radius) ||
            Threatens(t) || Ahead(t))).ToArray();
        if (nearby.Length==0) return Recall(group);
        var enemy=nearby.MinBy(t=>(!Threatens(t),DistanceSquared(t.Cell,officer.Cell),t.Id))!;
        var troops=main.Where(Fit).ToArray();
        var fighters=main.Where(p=>!p.Kind.SupportRole()).ToArray();
        int health=fighters.Length==0 ? 0 : fighters.Sum(HealthPercent)/fighters.Length;
        int power=troops.Sum(p=>MarchDecision.Power(p.Kind,HealthPercent(p)));
        // A newly ordered slot isn't a casualty. A replacement still in school
        // doesn't restore the missing fighting strength until it has arrived.
        int newSlots=view.Training.Values.SelectMany(l=>l.Batches)
            .Where(b=>b.PlatoonNumber==group.Number && !b.Kind.SupportRole()).Sum(b=>b.NewSlots);
        int losses=group.Strength.Count(k=>!k.SupportRole())-members.Count(p=>!p.Kind.SupportRole())-newSlots;
        bool exposed=Threatens(enemy);
        bool urgent=UrgentCapture(view,order);
        var situation=new MarchSituation(group.Tactic,troops.Length,losses,health,power,
            enemy.Kind,HealthPercent(enemy),MarchCover(view,enemy,officer.Cell),nearby.Length,exposed,
            direct?.Length ?? officer.Cell.Distance(goal),urgent);
        Platoon Stay(string why) => group with { Decision=MarchDecision.Together(situation,why) };
        // Let the one returning detail catch up before a contested approach.
        // The deadline belongs to this detail and cannot slide with the officer.
        bool guarded=nearby.Any(t=>t.Cell.Within(goal,t.Stats.Range+1));
        if (group.Returning is { } returning && !urgent && Clear(officer.Cell) && officer.WarningUntil<=Tick &&
            direct is { Length:>4 } && (nearby.Length>1 || guarded) && nearby.Any(Ahead))
        {
            int until=returning.WaitUntil ?? Tick+(group.Tactic==MarchTactic.Objective ? 3 : 5)*TicksPerSecond;
            if (Tick<until)
                return group with { Returning=returning with { WaitUntil=until },
                    Decision=new(situation,new(MarchAction.Regroup,0),null,"Sicherung schließt auf") };
        }
        if (guarded) return Stay("Gegner am Ziel");
        if (officer.Cell.Within(goal,3)) return Stay("Ziel fast erreicht");
        if (nearby.Length>1) return Stay("Mehrere Gegner");
        if (!Clear(officer.Cell) || officer.Health*2<=officer.Stats.Health) return Stay("Offizier gefährdet");
        if (troops.Length==0) return Stay("Keine freien Trupps");
        if (direct is not { Length:>0 }) return Stay("Weg versperrt");
        if (!exposed && !Ahead(enemy))
            return group with { Decision=new(situation,new(MarchAction.Advance,0),null,"Weg frei") };
        if (Tick<group.ResumeAt) return Stay("Zug bleibt zusammen");

        sites.UnionWith(view.Contacts.Where(p=>!p.Kind.Mobile()).OccupiedCells());
        var path=board.Route(officer.Cell,goal,sites,view.Breaches,allowed:Clear);
        if (path is not { Length:>0 }) return Stay("Kein sicherer Weg");
        situation=situation with { ExtraSteps=Math.Max(0,path.Length-direct.Length),
            DelayTicks=Math.Max(0,ArrivalTicks(view,officer,path)-ArrivalTicks(view,officer,direct)) };
        if (situation.ExtraSteps>situation.MaxDetour) return Stay("Umweg zu lang");

        ImmutableArray<int> detailIds=[];
        if (exposed)
        {
            if (group.Returning!=null) return Stay("Rückkehr läuft");
            if (situation.MaxGuards==0) return Stay("Unter sechs Trupps");
            if (enemy.Kind is not (Kind.Infantry or Kind.Pioneer or Kind.Officer))
                return Stay("Gegner zu stark");
            if (direct.Take(Platoon.Radius).Any(c=>c.Within(enemy.Cell,1))) return Stay("Weg blockiert");

            var ready=troops.Where(p=>p.Kind!=Kind.Flame && CanEngage(p,enemy) &&
                (p.Kind==Kind.Sniper || p.Cell.Within(enemy.Cell,enemy.Stats.Range+1))).ToArray();
            if (ready.Length==0) return Stay("Keine freie Sicherung");
            int needed=enemy.Kind==Kind.Infantry && enemy.Health*2>enemy.Stats.Health ? 2 : 1;
            var chosen=ScreenCandidates(view,ready,enemy,path[0],sites,Clear)
                .OrderBy(p=>p.Risk-(p.Cover ? 2 : 0)+p.Return/2)
                .ThenBy(p=>p.Unit.Kind!=Kind.Infantry).ThenBy(p=>p.Unit.Id)
                .Take(Math.Min(situation.MaxGuards,needed)).ToArray();
            if (chosen.Length==0) return Stay("Rückweg versperrt");
            detailIds=[..chosen.Select(p=>p.Unit.Id)];
            if (!troops.Any(p=>!detailIds.Contains(p.Id) && p.Kind!=Kind.Pioneer)) return Stay("Keine Reserve");
            situation=situation with { Guards=chosen.Length, GuardRisk=chosen.Sum(p=>p.Risk),
                ReturnTicks=chosen.Max(p=>p.Return), Sheltered=chosen.Count(p=>p.Cover) };
        }
        var decision=MarchDecision.Compare(situation);
        return group with { Decision=decision,
            Contact=decision.Choice.Action is MarchAction.Bypass or MarchAction.Screen
                ? new(enemy.Id,enemy.Cell,enemy.Stats.Range,Tick,Tick,detailIds) : null };
    }

    // Test the first safe step on the officer's route. The actual reunion
    // uses the officer's current position and checks the route anew.
    private IEnumerable<(Piece Unit,int Risk,int Return,bool Cover)> ScreenCandidates(BattleView view,
        Piece[] ready,Piece enemy,Cell next,IReadOnlySet<Cell> sites,Func<Cell,bool> clear)
    {
        foreach (var p in ready)
        {
            var back=view.Board.Route(p.Cell,next,sites,view.Breaches,allowed:clear);
            if (back==null) continue;
            bool cover=MarchCover(view,p,enemy.Cell);
            int risk=(100-HealthPercent(p))/10 + (p.Kind switch
            {
                Kind.Pioneer => 7,
                Kind.Sniper when !cover || enemy.Stats.Reaches(enemy.Cell,p.Cell) => 5,
                _ => 0
            });
            yield return (p,risk,ArrivalTicks(view,p,back),cover);
        }
    }

    private bool MarchCover(BattleView view,Piece unit,Cell from)
    {
        if (view.Board.Trenches.Contains(unit.Cell))
            return !view.Breaches.Contains(unit.Cell) && !unit.Cell.Within(from,2);
        return view.Cover(unit.Cell) || BehindTree(unit.Cell,from) ||
            NearSandbags(unit,unit.Side==view.Side ? view.Own : view.Contacts);
    }

    private bool UrgentCapture(BattleView view,PlatoonOrder order)
    {
        if (order.Task!=Mission.Capture || !view.Map.TrenchVictory || view.Control[order.Zone]==view.Side)
            return false;
        if (view.Front is { } front)
            return order.Zone==front.Active && front.Remaining<=MovingFront.Warning;
        int rate=view.Control.Count(c=>c==view.Side.Other());
        return Rules.Score && rate>0 && VictoryScore-view.RivalScore<=30*rate;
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
        return UpdateReturning(group,contact,remaining);
    }
}
