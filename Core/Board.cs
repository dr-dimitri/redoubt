namespace Redoubt;

public readonly record struct Cell(int X, int Y)
{
    public int Distance(Cell other) => Math.Abs(X - other.X) + Math.Abs(Y - other.Y);
    public bool Within(Cell other, int radius)
    {
        int dx = X - other.X, dy = Y - other.Y;
        return dx * dx + dy * dy <= radius * radius;
    }
    public override string ToString() => $"({X},{Y})";
}

public sealed record Zone(Cell Cell, int Value = 1)
{
    public System.Collections.Immutable.ImmutableArray<Cell> Section { get; init; } = [];
    public bool Contains(Cell at) => Section.IsEmpty ? at.Within(Cell, 1) : Section.Contains(at);
    public IEnumerable<Cell> Sites() => Section.IsEmpty ? Board.Cardinal(Cell).Prepend(Cell) : Section;
}

public sealed class Board
{
    internal const int StepCost = 20;
    private const int DiagonalCost = 28;
    private readonly HashSet<Cell> blocked;
    private readonly Cell[][] neighbors;
    public int Width { get; }
    public int Height { get; }
    public IReadOnlySet<Cell> Trenches { get; }
    public IReadOnlySet<Cell> Ladders { get; }

    public Board(int width, int height, IEnumerable<Cell> walls, IEnumerable<Cell>? trenches = null,
        IEnumerable<Cell>? ladders = null)
    {
        Width = width;
        Height = height;
        blocked = new(walls);
        Trenches = new HashSet<Cell>(trenches ?? []);
        Ladders = new HashSet<Cell>(ladders ?? []);
        neighbors = Cells().Select(c => Neighbors(c).Where(Open).ToArray()).ToArray();
    }

    // A snapshot keeps its own routes when a wall disappears in a later tick.
    internal Board WithoutWalls(IEnumerable<Cell> cells) =>
        new(Width, Height, blocked.Except(cells), Trenches, Ladders);

    private int Index(Cell cell) => cell.Y * Width + cell.X;
    internal bool Adjacent(Cell from, Cell to) => neighbors[Index(from)].Contains(to);
    public IEnumerable<Cell> TrenchLinks(Cell cell) => neighbors[Index(cell)].Where(Trenches.Contains);
    public bool Exit(Cell cell, IReadOnlySet<Cell>? breaches) =>
        Ladders.Contains(cell) || breaches?.Contains(cell) == true;

    public bool Contains(Cell cell) => cell.X >= 0 && cell.Y >= 0 &&
        cell.X < Width && cell.Y < Height;

    public bool Open(Cell cell) => Contains(cell) && !blocked.Contains(cell);

    public IEnumerable<Cell> Cells()
    {
        for (int y = 0; y < Height; y++)
        for (int x = 0; x < Width; x++)
            yield return new Cell(x, y);
    }

    // Two friendly squads approaching each other's waypoints can make
    // room with a single reversible step. Never jump out of a trench.
    internal Cell? PassingPlace(Cell from, IReadOnlySet<Cell> occupied, IReadOnlySet<Cell> breaches)
    {
        bool trench = Trenches.Contains(from);
        foreach (var next in neighbors[Index(from)])
            if (!occupied.Contains(next) && CornerClear(from,next,occupied) &&
                (trench == Trenches.Contains(next) ||
                Exit(trench ? from : next,breaches)))
                return next;
        return null;
    }

    // The route excludes the starting cell.
    public Cell[]? Route(Cell start, Cell target, IReadOnlySet<Cell>? occupied = null,
        IReadOnlySet<Cell>? breaches = null, int reach = 0, bool leaveHouse = false, bool enterHouse = false,
        Func<Cell,bool>? allowed = null)
        => Search(start,target,occupied,breaches,reach,leaveHouse,enterHouse,null,allowed:allowed);

    internal Cell? Closest(Cell start, IReadOnlySet<Cell> goals, IReadOnlySet<Cell> occupied,
        IReadOnlySet<Cell> breaches, bool leaveHouse, Func<Cell,bool>? allowed = null)
    {
        var path = NearestRoute(start,goals,occupied,breaches,leaveHouse,allowed:allowed);
        return path == null ? null : path.Length == 0 ? start : path[^1];
    }

    internal Cell[]? NearestRoute(Cell start, IReadOnlySet<Cell> goals, IReadOnlySet<Cell> occupied,
        IReadOnlySet<Cell> breaches, bool leaveHouse, bool includeHouses = false, Func<Cell,bool>? allowed = null)
        => goals.Count == 0 ? null : Search(start,start,occupied,breaches,0,leaveHouse,includeHouses,goals,allowed:allowed);

    // For ordinary diagonal moves the two flanking cells must remain free.
    // The precomputed links already exclude walls, trees and trench edges.
    internal bool CornerClear(Cell from, Cell to, IReadOnlySet<Cell> occupied) =>
        from.X == to.X || from.Y == to.Y || Trenches.Contains(from) ||
        !occupied.Contains(new(from.X,to.Y)) && !occupied.Contains(new(to.X,from.Y));

    internal Cell[]? WeightedRoute(Cell start, Cell goal, IReadOnlySet<Cell> occupied,
        IReadOnlySet<Cell> breaches, Func<Cell,int> penalty, Func<Cell,bool>? allowed = null, bool enterHouse = false) =>
        Search(start,goal,occupied,breaches,0,!Open(start),enterHouse,null,penalty,allowed);

    // Collect all candidates in one search. The computer can limit the
    // distance without giving up the movement rules of the order preview.
    internal Dictionary<Cell,int> CostsTo(Cell start, IReadOnlySet<Cell> goals, IReadOnlySet<Cell> occupied,
        IReadOnlySet<Cell> breaches, bool leaveHouse, int budget)
    {
        var costs = new Dictionary<Cell,int>();
        Search(start,start,occupied,breaches,0,leaveHouse,true,goals,distances:costs,budget:budget);
        return costs;
    }

    // A* for a known destination, Dijkstra for the nearest of several goals.
    // A straight step costs 20, a diagonal 28. Prefer the line between the
    // endpoints when paths have equal cost, then use a stable insertion order.
    private Cell[]? Search(Cell start, Cell target, IReadOnlySet<Cell>? occupied, IReadOnlySet<Cell>? breaches,
        int reach, bool leaveHouse, bool enterHouse, IReadOnlySet<Cell>? goals, Func<Cell,int>? penalty = null,
        Func<Cell,bool>? allowed = null, Dictionary<Cell,int>? distances = null, int budget = int.MaxValue)
    {
        if (!Contains(start) || !Contains(target) || !leaveHouse && !Open(start) ||
            goals == null && !enterHouse && reach <= 0 && !Open(target))
            return null;

        int count = neighbors.Length;
        Span<int> previous = count <= 4096 ? stackalloc int[count] : new int[count];
        Span<int> costs = count <= 4096 ? stackalloc int[count] : new int[count];
        costs.Fill(int.MaxValue);
        int first = Index(start), last = Index(target);
        var queue = new PriorityQueue<(int Index,int Cost),(int Estimate,int Offset,int Sequence)>();
        int serial = 0;
        costs[first] = 0;
        queue.Enqueue((first,0),(0,0,serial++));
        while (queue.TryDequeue(out var item,out _))
        {
            var (index,cost) = item;
            if (cost>budget) break; // Only the multi-goal Dijkstra search has a finite budget.
            if (cost != costs[index])
                continue;
            var current = new Cell(index % Width, index / Width);
            if (goals != null ? goals.Contains(current) : index == last || reach > 0 && current.Within(target, reach))
            {
                if (distances == null)
                {
                    var route = new List<Cell>();
                    for (int step = index; step != first; step = previous[step])
                        route.Add(new(step % Width, step / Width));
                    route.Reverse();
                    return route.ToArray();
                }
                distances[current] = cost;
                if (index != first && !Open(current))
                    continue; // An entered house is never a through route.
            }

            bool confined = Trenches.Contains(current) && !Exit(current, breaches);
            foreach (var next in neighbors[index])
            {
                int n = Index(next);
                if (costs[n] <= cost + StepCost || confined && !Trenches.Contains(next) ||
                    occupied != null && (next != target && occupied.Contains(next) || !CornerClear(current,next,occupied)) ||
                    allowed != null && !allowed(next))
                    continue;
                int total = cost + (current.X != next.X && current.Y != next.Y ? DiagonalCost : StepCost);
                if (penalty != null)
                    total += penalty(next) * 5;
                if (total >= costs[n])
                    continue;
                previous[n] = index;
                costs[n] = total;
                int estimate = 0, offset = 0;
                if (goals == null)
                {
                    int dx = Math.Max(0, Math.Abs(next.X - target.X) - reach);
                    int dy = Math.Max(0, Math.Abs(next.Y - target.Y) - reach);
                    estimate = StepCost * Math.Max(dx,dy) + (DiagonalCost-StepCost) * Math.Min(dx,dy);
                    offset = Math.Abs((target.X-start.X)*(next.Y-start.Y) - (target.Y-start.Y)*(next.X-start.X));
                }
                queue.Enqueue((n,total),(total+estimate,offset,serial++));
            }

            // Closed houses are only reachable as final goals through a
            // cardinal doorway, never as shortcuts or from another house.
            if (!enterHouse || confined || leaveHouse && index == first)
                continue;
            foreach (var door in Cardinal(current))
            {
                if (goals == null ? door != target : !goals.Contains(door))
                    continue;
                if (!Contains(door) || Open(door) || goals != null && occupied?.Contains(door) == true ||
                    allowed != null && !allowed(door))
                    continue;
                int n = Index(door);
                if (costs[n] <= cost + StepCost)
                    continue;
                previous[n] = index;
                costs[n] = cost + StepCost;
                queue.Enqueue((n,costs[n]),(costs[n],0,serial++));
            }
        }
        return null;
    }

    internal static IEnumerable<Cell> Cardinal(Cell cell)
    {
        yield return cell with { X = cell.X - 1 };
        yield return cell with { X = cell.X + 1 };
        yield return cell with { Y = cell.Y - 1 };
        yield return cell with { Y = cell.Y + 1 };
    }

    private IEnumerable<Cell> Neighbors(Cell cell)
    {
        foreach (var next in Cardinal(cell))
            yield return next;
        if (!Open(cell))
            yield break;
        bool trench = Trenches.Contains(cell);
        for (int dx = -1; dx <= 1; dx += 2)
        for (int dy = -1; dy <= 1; dy += 2)
        {
            var next = new Cell(cell.X + dx, cell.Y + dy);
            var across = new Cell(next.X, cell.Y);
            var along = new Cell(cell.X, next.Y);
            // Keep the original trench links. Entry, exit and house doors
            // remain cardinal so diagonals cannot skip a bank or a ladder.
            if (Trenches.Contains(next) != trench || Trenches.Contains(across) || Trenches.Contains(along))
                continue;
            if (trench || Open(across) && Open(along))
                yield return next;
        }
    }
}
