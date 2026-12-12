namespace Redoubt;

public readonly record struct Cell(int X, int Y)
{
    public int Distance(Cell other) => Math.Abs(X - other.X) + Math.Abs(Y - other.Y);
    public override string ToString() => $"({X},{Y})";
}

public sealed record Zone(Cell Cell, int Value = 1);

public sealed class Board(int width, int height, IEnumerable<Cell> walls)
{
    private readonly HashSet<Cell> blocked = new(walls);
    public int Width { get; } = width;
    public int Height { get; } = height;

    public bool Open(Cell cell) => cell.X >= 0 && cell.Y >= 0 &&
        cell.X < Width && cell.Y < Height && !blocked.Contains(cell);

    // Breadth-first search. The route excludes the starting cell.
    public Cell[]? Route(Cell start, Cell target)
    {
        if (!Open(start) || !Open(target))
            return null;

        var previous = new Dictionary<Cell, Cell> { [start] = start };
        var frontier = new Queue<Cell>();
        frontier.Enqueue(start);
        while (frontier.TryDequeue(out var current))
        {
            if (current == target)
            {
                var route = new List<Cell>();
                for (var step = target; step != start; step = previous[step])
                    route.Add(step);
                route.Reverse();
                return route.ToArray();
            }

            foreach (var next in Neighbors(current))
                if (Open(next) && previous.TryAdd(next, current))
                    frontier.Enqueue(next);
        }
        return null;
    }

    private static IEnumerable<Cell> Neighbors(Cell cell)
    {
        yield return cell with { X = cell.X - 1 };
        yield return cell with { X = cell.X + 1 };
        yield return cell with { Y = cell.Y - 1 };
        yield return cell with { Y = cell.Y + 1 };
    }
}
