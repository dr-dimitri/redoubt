namespace Redoubt;

// A single logical piece can cover a square. Keep its map anchor for
// references, and use the nearest edge for distances to the piece.
public readonly record struct Footprint(Cell Anchor, Cell Opposite)
{
    public static Footprint Site(Kind kind, Cell anchor) =>
        new(anchor,kind==Kind.Factory ? new(anchor.X+1,anchor.Y+1) : anchor);

    public int Left => Math.Min(Anchor.X,Opposite.X);
    public int Top => Math.Min(Anchor.Y,Opposite.Y);
    public int Right => Math.Max(Anchor.X,Opposite.X);
    public int Bottom => Math.Max(Anchor.Y,Opposite.Y);
    public float CenterX => (Anchor.X+Opposite.X)*.5f;
    public float CenterY => (Anchor.Y+Opposite.Y)*.5f;
    public bool Contains(Cell cell) => cell.X>=Left && cell.X<=Right && cell.Y>=Top && cell.Y<=Bottom;
    public Cell Nearest(Cell cell) => new(Math.Clamp(cell.X,Left,Right), Math.Clamp(cell.Y,Top,Bottom));
    public bool Within(Cell cell,int radius) => cell.Within(Nearest(cell),radius);
    public IEnumerable<Cell> Cells()
    {
        for (int y=Top; y<=Bottom; y++)
        for (int x=Left; x<=Right; x++)
            yield return new(x,y);
    }

    internal static Footprint Read(Cell anchor, List<Cell> extra)
    {
        if (extra.Count==0)
            return new(anchor,anchor);
        var area = new Footprint(anchor,extra.MaxBy(c=>c.Distance(anchor)));
        if (area.Right-area.Left!=1 || area.Bottom-area.Top!=1 || extra.Count!=3 || !extra.All(area.Contains))
            throw new ArgumentException($"Ungültige HQ-Fläche bei {anchor}");
        return area;
    }
}

public static class Occupancy
{
    // Avoid allocating a separate collection per unit on every simulation step.
    public static HashSet<Cell> OccupiedCells(this IEnumerable<Piece> units)
    {
        var occupied = new HashSet<Cell>();
        foreach (var piece in units)
            if (piece.Opposite == null)
                occupied.Add(piece.Cell);
            else
                occupied.UnionWith(piece.Area.Cells());
        return occupied;
    }
}
