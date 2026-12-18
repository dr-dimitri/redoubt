using System.Collections.Immutable;

namespace Redoubt;

// Keep progress with the mission. A replacement officer inherits the search,
// while a different mission (in particular a retreat) replaces it outright.
internal sealed record TrenchSweep(ImmutableArray<Cell> Section,ImmutableArray<Cell> Remaining,
    bool Searching=false,bool Secured=false);

public sealed partial class Battle
{
    private string? StormTrench(BattleView view,Platoon group,Piece officer,Piece[] members,Cell? point)
    {
        var troops=members.Where(p=>p.CanFollowPlatoon && CanAssault(p.Kind)).ToArray();
        if (troops.Length==0) return "Keine freie Infanterie oder Flammenwerfer im Zug";
        point ??= NearestTrench(view,officer);
        if (point is not Cell focus) return "Kein Grabenabschnitt erreichbar";
        var section=TrenchSection(Map,view.Side,focus);
        if (section.IsEmpty) return "Einen gegnerischen Graben wählen";
        var sites=FixedSites(view);
        if (!troops.Any(p=>board.Route(p.Cell,focus,sites,breaches,leaveHouse:p.Garrisoned)!=null))
            return "Kein Grabenabschnitt erreichbar";

        ApplyCommand(view.Side,[officer.Id],null);
        foreach (var member in members.Where(p=>p.Id!=officer.Id && p.CanFollowPlatoon))
            SetStation(member,null,false);
        platoons[(int)view.Side][group.Number]=group with
        {
            Order=new(Mission.Assault,focus) { Sweep=new(section,section) },
            Contact=null, Returning=null, Bound=null, Guard=null, Decision=null,
            ReleasedEnemy=null, ResumeAt=0, Regrouping=[]
        };
        return null;
    }

    private Platoon ArrangeAssault(Platoon group,Piece officer,Piece[] members,BattleView view,
        TrenchSweep sweep,HashSet<Cell> occupied,HashSet<Cell> reserved)
    {
        var line=sweep.Section;
        var available=members.Where(Available).ToArray();
        var troops=available.Where(p=>CanAssault(p.Kind)).ToArray();
        var inside=troops.Where(p=>line.Contains(p.Cell)).ToArray();
        var defenders=view.Contacts.Where(p=>p.Kind.GroundTroop() && !Ignored(p) && line.Contains(p.Cell)).ToArray();
        // A balloon sighting is useful for targeting but cannot clear a trench.
        // Check every branch from inside, including bends obscured by smoke.
        var observers=view.Own.Where(p=>p.Kind.GroundTroop() && p.Observing(Tick) && line.Contains(p.Cell)).ToArray();
        var remaining=sweep.Remaining.RemoveAll(c=>!defenders.Any(t=>t.Cell==c) &&
            observers.Any(p=>p.Cell.Within(c,2) && ClearSight(p.Cell,c)));
        foreach (var target in defenders)
            if (!remaining.Contains(target.Cell)) remaining=remaining.Add(target.Cell);
        var nest=troops.Length==0 ? null : view.Contacts.Where(t=>t.Kind==Kind.Nest && t.Ready(Tick) &&
                (t.Id==group.Contact?.Enemy || line.Any(c=>t.Stats.Reaches(t.Cell,c)) ||
                    troops.Any(p=>p.Cell.Within(t.Cell,Platoon.Radius))))
            .MinBy(t=>(t.Id!=group.Contact?.Enemy,troops.Min(p=>DistanceSquared(p.Cell,t.Cell)),t.Id));
        var contact=nest==null || Tick<group.ResumeAt ? null :
            AssaultDetail(group,available,troops.Length,nest,view,occupied,reserved);
        var next=sweep with { Remaining=remaining, Searching=sweep.Searching || inside.Length>0,
            Secured=remaining.IsEmpty && nest==null && inside.Length>0 };
        group=group with { Order=group.Order! with { Sweep=next },Contact=contact,Returning=null };

        void Post(Piece p,Cell at)
        {
            SetStation(p,at,false);
            reserved.Add(at);
        }
        bool Main(Piece p) => contact?.Includes(p)!=true;
        foreach (var member in members.Where(p=>!Available(p))) SetStation(member,null,false);
        // Keep the entry points stable. A new recruit or a released MG detail
        // takes a free place using the same spacing as an individual assault.
        HashSet<Cell>? sites=null;
        var entering=new List<Piece>();
        foreach (var p in troops.Where(p=>Main(p) && !line.Contains(p.Cell)))
        {
            var goal=p.Station is Cell old && line.Contains(old) && !reserved.Contains(old) &&
                !view.Own.Any(a=>a.Cell==old && !Leaving(a)) ? old : AssaultPlace(p,line,sites??=FixedSites(view));
            Post(p,goal ?? p.Cell);
            if (goal!=null && p.Station==null) entering.Add(pieces[p.Id]);
        }
        if (entering.Count>1) MatchTrenchPositions(entering,Map.Lines[(int)view.Side],sites!);

        // Assign the nearest available searchers first. Leave the other squads
        // in cover. A visible defender always takes precedence over an empty gap.
        var free=inside.Where(Main).ToList();
        void Search(IEnumerable<Cell> cells)
        {
            var goals=cells.Where(c=>!reserved.Contains(c)).ToHashSet();
            while (free.Count>0 && goals.Count>0)
            {
                var (unit,at)=(from p in free from c in goals select (p,c))
                    .MinBy(pair=>(DistanceSquared(pair.p.Cell,pair.c),pair.p.Station!=pair.c,pair.p.Id));
                Post(unit,at);
                free.Remove(unit);
                goals.RemoveWhere(c=>c.Within(at,2));
            }
        }
        Search(defenders.Select(p=>p.Cell));
        Search(remaining);
        foreach (var p in free) Post(p,p.Cell);

        // Keep the command post and support close behind the main body.
        var main=troops.Where(Main).OrderBy(p=>p.Cell.Distance(line[0])).ToArray();
        var centre=main.Length==0 ? officer.Cell : inside.Length>0 ? line[0] : main[main.Length/2].Cell;
        var behind=Map.Lines[(int)view.Side].Behind(centre,2);
        var safe=SafeSupportRoute(view);
        foreach (var p in available.Where(p=>Main(p) && !CanAssault(p.Kind)))
        {
            if (p.Treating!=null) continue;
            if ((p.Cell.Within(centre,3) || p.Cell.Within(behind,2)) && safe(p.Cell) || main.Length==0)
            {
                Post(p,p.Cell);
                continue;
            }
            var places=Nearby(behind,2).Where(c=>board.Open(c) && !reserved.Contains(c) &&
                !occupied.Contains(c) && !board.Trenches.Contains(c) && safe(c)).ToHashSet();
            var site=board.Closest(p.Cell,places,TravelObstacles(view,p),breaches,p.Garrisoned,safe);
            Post(p,site ?? p.Cell);
        }
        return group;
    }

    // Reuse the march screen's combat priority and pass rule. Unlike a flank
    // screen this detail must first close to firing range of a fixed target.
    private MarchContact? AssaultDetail(Platoon group,Piece[] members,int storming,
        Piece nest,BattleView view,HashSet<Cell> occupied,HashSet<Cell> reserved)
    {
        var old=group.Contact;
        var ready=members.Where(p=>!p.Kind.SupportRole() && p.Ready(Tick)).ToArray();
        int count=group.Tactic==MarchTactic.Objective ? 1 : Math.Max(1,MarchSituation.GuardLimit(ready.Count(Fit)));
        var detail=ImmutableArray.CreateBuilder<int>();
        foreach (var p in ready.OrderByDescending(p=>old?.Includes(p)==true)
            .ThenByDescending(Fit).ThenByDescending(p=>CanEngage(p,nest))
            .ThenBy(p=>p.Cell.Distance(nest.Cell)-p.Stats.Range).ThenBy(p=>p.Id))
        {
            if (CanAssault(p.Kind) && storming==1 && ready.Length>1) continue;
            var at=p.Cell;
            if (!CanEngage(p,nest))
            {
                var places=Nearby(nest.Cell,p.Stats.Range).Where(c=>board.Open(c) && !reserved.Contains(c) &&
                    !occupied.Contains(c) && CanEngage(p with { Cell=c },nest)).ToHashSet();
                if (board.Closest(p.Cell,places,TravelObstacles(view,p),breaches,p.Garrisoned) is not Cell post)
                    continue;
                at=post;
            }
            SetStation(p,at,false);
            reserved.Add(at);
            detail.Add(p.Id);
            if (CanAssault(p.Kind)) storming--;
            if (detail.Count==count) break;
        }
        return detail.Count==0 ? null : new(nest.Id,nest.Cell,nest.Stats.Range,
            old?.Enemy==nest.Id ? old.Started : Tick,Tick,detail.ToImmutable());
    }
}
