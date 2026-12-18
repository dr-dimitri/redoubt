using System.Collections.Immutable;

namespace Redoubt;

public sealed record ConstructionLine(Kind Kind, ImmutableArray<Cell> Cells, int Next = 0)
{
    public IEnumerable<Cell> Pending => Cells.Skip(Next);
}

public partial record BattleView
{
    public IReadOnlyList<ConstructionLine> Lines { get; init; } = [];
}

public sealed partial class Battle
{
    private readonly List<ConstructionLine>[] lines = [[],[]];
    private readonly int?[] buildingSection = [null,null];

    // Follow every grid edge crossed by the pointer segment. Resolve corner
    // ties in reverse order on the way back so all pieces join on a side.
    public static ImmutableArray<Cell> ConstructionPath(Cell start, Cell end)
    {
        int dx=end.X-start.X, dy=end.Y-start.Y, width=Math.Abs(dx), height=Math.Abs(dy);
        var cells = ImmutableArray.CreateBuilder<Cell>(width+height+1);
        cells.Add(start);
        int x=0,y=0;
        while (x<width || y<height)
        {
            int cross = (2*x+1)*height - (2*y+1)*width;
            if (cross<0 || cross==0 && dx>0) x++;
            else y++;
            cells.Add(new(start.X+x*Math.Sign(dx),start.Y+y*Math.Sign(dy)));
        }
        return cells.MoveToImmutable();
    }

    public static string? SectionError(BattleView view, Kind kind, Cell cell) =>
        view.Lines.Any(line=>line.Pending.Contains(cell)) ? "Abschnitt bereits geplant" :
            PlacementError(view,kind,cell);

    public string? OrderLine(Side side, Kind kind, Cell start, Cell end)
    {
        if (Paused || Finished) return "Partie angehalten";
        if (!kind.Barrier() || start==end || !board.Contains(start) || !board.Contains(end))
            return "Zwei verschiedene Felder für die Baulinie wählen";
        var view = Observe(side);
        var cells = ConstructionPath(start,end);
        foreach (var cell in cells)
            if (SectionError(view,kind,cell) is string error)
                return error;
        lines[(int)side].Add(new(kind,cells));
        StartSection(side);
        return null;
    }

    private void UpdateLines()
    {
        if (lines[0].Count>0) StartSection(Side.Blue);
        if (lines[1].Count>0) StartSection(Side.Gold);
    }

    private void StartSection(Side side)
    {
        int owner = (int)side;
        if (buildingSection[owner] is int id && pieces.TryGetValue(id,out var section) && !section.Ready(Tick))
            return;
        var queue = lines[owner];
        var view = Observe(side);
        while (queue.Count>0)
        {
            var line = queue[0];
            var cell = line.Cells[line.Next];
            bool valid = PlacementError(view,line.Kind,cell)==null &&
                !pieces.Values.Any(p=>p.Kind!=Kind.Biplane && p.BlocksSite(cell));
            if (valid && !Rules.UnlimitedSupply && supply[owner]<line.Kind.Info().Cost)
                return;
            if (line.Next+1==line.Cells.Length) queue.RemoveAt(0);
            else queue[0] = line with { Next=line.Next+1 };
            if (valid && Place(side,line.Kind,cell))
            {
                buildingSection[owner] = nextId-1;
                return;
            }
        }
    }
}
