using System.Collections.Immutable;

namespace Redoubt;

public sealed record TrenchOrder(OrderKind Mode, ImmutableArray<Cell> Section, int Index = 0)
    : Assignment(Mode);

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

    private string Assault(Piece[] group, BattleView view, Cell focus)
    {
        var section = TrenchSection(Map,view.Side,focus);
        if (section.IsEmpty)
            return "Einen gegnerischen Graben wählen";
        int posts = 0, troops = 0;
        var fixedSites = FixedSites(view);
        foreach (var unit in group.Where(p=>CanAssault(p.Kind)))
        {
            if (unit.Kind.Artillery())
            {
                var targets = section.Where(c=>unit.Stats.Reaches(unit.Cell,c)).ToImmutableArray();
                if (targets.IsEmpty)
                    continue;
                int index = posts++ % targets.Length;
                pieces[unit.Id] = unit with
                {
                    Assignment = new TrenchOrder(OrderKind.Barrage,targets,index), Target = targets[index]
                };
                continue;
            }
            if (AssaultPlace(unit,section,fixedSites) is not Cell goal)
                continue;
            ApplyCommand(unit.Side,[unit.Id],null);
            pieces[unit.Id] = pieces[unit.Id] with
            {
                Target = goal, Assignment = new TrenchOrder(OrderKind.Assault,section)
            };
            troops++;
        }
        if (posts+troops==0)
            return group.Any(p=>CanAssault(p.Kind)) ? "Kein Grabenabschnitt erreichbar" :
                "Infanterie, Flammenwerfer oder Artillerie wählen";
        return $"Grabenangriff   ·   {troops} Trupps   ·   {posts} im Trommelfeuer";
    }

    private Cell? AssaultPlace(Piece unit, ImmutableArray<Cell> section, HashSet<Cell> fixedSites)
    {
        var allies = pieces.Values.Where(p=>p.Id!=unit.Id && p.Side==unit.Side && p.Kind.GroundTroop()).ToArray();
        var taken = allies.Select(p=>p.Cell).ToHashSet();
        foreach (var friend in allies)
            if (friend.Target is Cell target)
                taken.Add(target);
        int Crowd(Cell c) => allies.Sum(p=>Math.Max(Crowding(unit.Kind,c,p.Kind,p.Cell),
            p.Target is Cell end ? Crowding(unit.Kind,c,p.Kind,end) : 0));
        // Stable ordering breaks ties by distance along the trench from the click.
        foreach (var c in section.Where(c=>!taken.Contains(c)).OrderBy(Crowd).ThenBy(breaches.Contains))
            if (board.Route(unit.Cell,c,fixedSites,breaches,leaveHouse:unit.Garrisoned)!=null)
                return c;
        return null;
    }

    private void Barrage(Piece post, TrenchOrder order)
    {
        var aim = order.Section[order.Index];
        Launch(post,aim,houses.GetValueOrDefault(aim)>0);
        int next = (order.Index+1)%order.Section.Length;
        pieces[post.Id] = pieces[post.Id] with
        {
            Target = order.Section[next], Assignment = order with { Index = next }
        };
    }

    public string StopBarrage(Side side)
    {
        var posts = pieces.Values.Where(p=>p.Side==side && p.Assignment?.Kind==OrderKind.Barrage)
            .Select(p=>p.Id).ToArray();
        return posts.Length==0 ? "Kein Trommelfeuer aktiv" :
            Command(side,posts,null) ?? $"Trommelfeuer beendet   ·   {posts} Stellungen";
    }

    // Only observed enemy positions contribute to route costs. A dangerous
    // tile is still passable when the map offers no alternative.
    public static Cell[]? AssaultPath(BattleView view, Piece unit, Cell goal, IReadOnlySet<Cell> occupied)
    {
        var nests = view.Contacts.Where(p=>p.Kind==Kind.Nest && p.Ready(view.Tick)).ToArray();
        var friends = view.Own.Where(p=>p.Id!=unit.Id && p.Kind.GroundTroop()).ToArray();
        int Penalty(Cell c)
        {
            int cost = 0;
            foreach (var post in nests)
                if (post.Stats.Reaches(post.Cell,c))
                    cost += 12;
            foreach (var ally in friends)
                cost += Crowding(unit.Kind,c,ally.Kind,ally.Cell);
            return cost;
        }
        return view.Board.WeightedRoute(unit.Cell,goal,occupied,view.Breaches,Penalty);
    }

    private static int Crowding(Kind kind, Cell c, Kind other, Cell at)
    {
        int distance = Math.Max(Math.Abs(c.X-at.X),Math.Abs(c.Y-at.Y));
        bool flame = kind==Kind.Flame || other==Kind.Flame;
        return distance<=1 ? (flame ? 9 : 3) : distance==2 && flame ? 1 : 0;
    }
}
