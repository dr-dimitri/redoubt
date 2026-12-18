namespace Redoubt;

public sealed partial class Battle
{
    // Called only after checking both lines. Bunker doors are on the
    // trench itself. Their underground places do not replace the sentry.
    private (Cell At,Posting Post) ReservePosition(Piece unit,BattleView view,TrenchLine line,
        HashSet<Cell> blocked,HashSet<Cell> claimed,Func<Cell,bool>? limit)
    {
        var reserve=new Posting(null,false,AfterRetreat:true);
        bool Free(Cell cell) => !blocked.Contains(cell) && !claimed.Contains(cell) &&
            (unit.Passage==null || cell!=unit.Cell);
        Cell? Nearest(IEnumerable<Cell> cells,bool houses=false)
        {
            var choices=cells.Where(Free).ToHashSet();
            var path=board.NearestRoute(unit.Cell,choices,blocked,breaches,unit.Garrisoned,houses,limit);
            return path==null ? null : path.Length==0 ? unit.Cell : path[^1];
        }

        if (unit.Automatic is { Bunker:not null } sheltered)
            return (unit.Cell,sheltered);
        if (unit.Assignment is RetreatToPost { Post.Bunker:not null } march &&
            unit.Target is Cell bank && Free(bank))
            return (bank,march.Post);
        var approaches=BunkerApproaches(unit,line,blocked);
        // Leave craters available to squads without an underground slot.
        if ((Nearest(approaches.Keys.Where(c=>!Map.Crater(c))) ?? Nearest(approaches.Keys)) is Cell access)
            return (access,reserve with { Bunker=approaches[access] });

        foreach (var row in line.ReserveCover)
        {
            var sites=row.Where(c=>Map.Crater(c) || view.StandingHouse(c));
            if (Nearest(sites,houses:true) is Cell cover) return (cover,reserve);
        }

        // Even when every shelter is full, finish withdrawing from no
        // man's land before holding a position on the ground.
        var stop=unit.StopCell;
        if (line.BeyondFront(stop) || board.Trenches.Contains(stop))
        {
            var rear=line.Front.Concat(line.Rear).SelectMany(Board.Cardinal)
                .Where(c=>board.Open(c) && !line.BeyondFront(c) && !board.Trenches.Contains(c));
            stop=Nearest(rear) ?? stop;
        }
        return (stop,reserve with { Prone=true });
    }
}
