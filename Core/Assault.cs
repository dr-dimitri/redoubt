using System.Collections.Immutable;

namespace Redoubt;

public sealed record TrenchOrder(ImmutableArray<Cell> Section,Cell? Previous=null) : Assignment(OrderKind.Assault);

public sealed partial class Battle
{
    // Use the same ownership as automatic posting. Breaches remain part of
    // the original earthwork, even when they no longer give protection.
    public static bool EnemyTrench(Scenario map, Side side, Cell at)
    {
        var line = map.Lines[(int)side.Other()];
        return line.Front.Contains(at) || line.Rear.Contains(at);
    }

    public static ImmutableArray<Cell> TrenchSection(Scenario map, Side side, Cell focus)
    {
        if (!EnemyTrench(map,side,focus))
            return [];
        var seen = new HashSet<Cell> { focus };
        var cells = ImmutableArray.CreateBuilder<Cell>();
        cells.Add(focus);
        for (int i=0; i<cells.Count; i++)
            foreach (var next in map.Board.TrenchLinks(cells[i]))
                if (EnemyTrench(map,side,next) && seen.Add(next))
                    cells.Add(next);
        return cells.ToImmutable();
    }

    public static bool CanAssault(Kind kind) => kind is Kind.Infantry or Kind.Flame || kind.Artillery();

    private Cell? NearestTrench(BattleView view,Piece unit)
    {
        var line=Map.Lines[(int)view.Side.Other()];
        var goals=line.Front.Concat(line.Rear).ToHashSet();
        return board.Closest(unit.Cell,goals,FixedSites(view),breaches,unit.Garrisoned);
    }

    // Keep an officer selection (or his complete platoon) intact, even
    // when several platoons and independent squads are ordered together.
    public static (Platoon[] Platoons,Piece[] Individual) AssaultSelection(BattleView view,Piece[] selection)
    {
        var formations=selection.Where(p=>p.PlatoonNumber!=null).GroupBy(p=>p.PlatoonNumber)
            .Select(g=>SelectedGroundPlatoon(view,g)).OfType<Platoon>().ToArray();
        var foot=selection.Where(p=>p.Kind is Kind.Infantry or Kind.Flame &&
            !formations.Any(g=>g.Number==p.PlatoonNumber)).ToArray();
        return (formations,foot);
    }

    private string Assault(Piece[] group, BattleView view, Cell? focus)
    {
        if (focus is Cell at && !EnemyTrench(Map,view.Side,at))
            return "Einen gegnerischen Graben wählen";
        int led=0;
        string? failure=null;
        var (formations,foot)=AssaultSelection(view,group);
        foreach (var platoon in formations)
        {
            string? error=DirectPlatoon(view.Side,platoon.Number,Mission.Assault,focus);
            if (error==null) led++;
            else failure=error;
        }
        bool bombard=focus!=null && group.Any(p=>p.Kind.Artillery());
        string label=led==1 ? "1 Zug" : $"{led} Züge";
        if (foot.Length==0 && !bombard)
            return led>0 ? $"Grabenangriff · {label}" : failure ?? "Infanterie, Flammenwerfer oder geführten Zug wählen";
        if (focus==null) focus=foot.Select(p=>NearestTrench(view,p)).FirstOrDefault(c=>c!=null);
        if (focus is not Cell goalCell)
            return led>0 ? $"Grabenangriff · {label}" : failure ?? "Kein Grabenabschnitt erreichbar";
        var section=TrenchSection(Map,view.Side,goalCell);
        int posts = bombard ? AssignFire(group,OrderKind.Assault,section) : 0;
        var troops = new List<Piece>();
        var fixedSites = FixedSites(view);
        foreach (var unit in foot)
        {
            if (AssaultPlace(unit,section,fixedSites) is not Cell goal)
                continue;
            ApplyCommand(unit.Side,[unit.Id],null);
            pieces[unit.Id] = pieces[unit.Id] with
            {
                Target = goal, Assignment = new TrenchOrder(section)
            };
            troops.Add(pieces[unit.Id]);
        }
        MatchTrenchPositions(troops,Map.Lines[(int)view.Side],fixedSites);
        if (led+posts+troops.Count==0)
            return failure ?? "Kein Grabenabschnitt erreichbar";
        string prefix=led==0 ? "" : $"   ·   {label}";
        return $"Grabenangriff{prefix}   ·   {troops.Count} Trupps   ·   {posts} im Trommelfeuer";
    }

    // Keep the spaced positions and the mix of weapons. Assign them
    // along the front so squads no longer cross the whole formation
    // just because their IDs run in a different order than the trench.
    private void MatchTrenchPositions(IEnumerable<Piece> troops,TrenchLine line,HashSet<Cell> fixedSites)
    {
        static Cell Destination(Piece p) => (p.Target ?? p.Station)!.Value;
        foreach (var column in troops.GroupBy(p=>p.Kind))
        {
            var ordered=column.OrderBy(p=>line.Lane(p.Cell)).ThenBy(p=>p.Id).ToArray();
            var goals=ordered.Select(Destination).OrderBy(line.Lane).ToArray();
            if (ordered.Where((p,i)=>Destination(p)!=goals[i] &&
                board.Route(p.Cell,goals[i],fixedSites,breaches,leaveHouse:p.Garrisoned)==null).Any())
                continue;
            for (int i=0;i<ordered.Length;i++)
                pieces[ordered[i].Id]=ordered[i].Target!=null ? ordered[i] with { Target=goals[i] } :
                    ordered[i] with { Station=goals[i] };
        }
    }

    private Cell? AssaultPlace(Piece unit, ImmutableArray<Cell> section, HashSet<Cell> fixedSites)
    {
        var allies = pieces.Values.Where(p=>p.Id!=unit.Id && p.Side==unit.Side && p.Kind.GroundTroop()).ToArray();
        var taken = allies.Select(p=>p.Cell).ToHashSet();
        foreach (var friend in allies) ReservePlaces(friend,taken);
        int Crowd(Cell c) => allies.Sum(p=>Math.Max(Crowding(unit.Kind,c,p.Kind,p.Cell),
            (p.Target ?? p.Station) is Cell end ? Crowding(unit.Kind,c,p.Kind,end) : 0));
        // Stable ordering breaks ties by distance along the trench from the click.
        foreach (var c in section.Where(c=>!taken.Contains(c)).OrderBy(Crowd).ThenBy(breaches.Contains))
            if (board.Route(unit.Cell,c,fixedSites,breaches,leaveHouse:unit.Garrisoned)!=null)
                return c;
        return null;
    }

    // Only observed enemy positions contribute to route costs. A dangerous
    // tile is still passable when the map offers no alternative.
    public static Cell[]? AssaultPath(BattleView view, Piece unit, Cell goal, IReadOnlySet<Cell> occupied)
    {
        var group=unit.Station!=null && unit.PlatoonNumber is int n ?
            view.Platoons.FirstOrDefault(g=>g.Number==n && g.Order?.Sweep!=null) : null;
        var detail=group?.Contact is { } mg && mg.Includes(unit) ? mg : null;
        var nests = view.Contacts.Where(p=>p.Kind==Kind.Nest && p.Ready(view.Tick) && p.Id!=detail?.Enemy).ToArray();
        var friends = view.Own.Where(p=>p.Id!=unit.Id && p.Kind.GroundTroop()).ToArray();
        int Penalty(Cell c)
        {
            // Discourage backtracking through a file (up to eight adjacent
            // infantry squads at three points each). Keep MG avoidance intact.
            int cost = nests.Length==0 && unit.Assignment is TrenchOrder {Previous:Cell from} && c==from ? 24 : 0;
            foreach (var post in nests)
                if (post.Stats.Reaches(post.Cell,c))
                    cost += 12;
            int crowd=0;
            foreach (var ally in friends)
                crowd += Crowding(unit.Kind,c,ally.Kind,ally.Cell);
            return cost+(group==null ? crowd : Math.Min(2,crowd));
        }
        // Search along the links of the chosen trench. A cheaper detour
        // across the parapet would skip the very bend being checked.
        Func<Cell,bool>? limit=null;
        if (detail==null && group?.Order?.Sweep is { } sweep)
        {
            if (!CanAssault(unit.Kind)) limit=SafeSupportRoute(view);
            else if (sweep.Section.Contains(unit.Cell) && sweep.Section.Contains(goal)) limit=sweep.Section.Contains;
        }
        return view.Board.WeightedRoute(unit.Cell,goal,occupied,view.Breaches,Penalty,limit,firstStep:Blocked(unit,view));
    }

    private static int Crowding(Kind kind, Cell c, Kind other, Cell at)
    {
        int distance = Math.Max(Math.Abs(c.X-at.X),Math.Abs(c.Y-at.Y));
        bool flame = kind==Kind.Flame || other==Kind.Flame;
        return distance<=1 ? (flame ? 9 : 3) : distance==2 && flame ? 1 : 0;
    }
}
