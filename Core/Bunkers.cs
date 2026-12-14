using System.Collections.Immutable;

namespace Redoubt;

// A reserved surface position remains free for the same squad to return to.
// The underground places are separate from regular movement along the trench.
public sealed record ShelterVisit(Cell Door, ImmutableArray<Cell> Trail, int InsideAt);

public sealed partial class Battle
{
    public const int BunkerCapacity = 3, BunkerProtection = 5, BunkerSeconds = 10;
    private readonly Dictionary<Cell,int> bunkerHits = [];
    private readonly Dictionary<Cell,ImmutableArray<Cell>> bunkerLines = [];

    // Space doors by walking distance along the original trench graph. Each
    // branch can have its own entrance. Leave ladders clear for normal exits.
    internal static ImmutableHashSet<Cell> PlaceBunkers(Board board)
    {
        var doors = ImmutableHashSet.CreateBuilder<Cell>();
        var nearby = new HashSet<Cell>();
        foreach (var cell in board.Trenches.OrderBy(c=>c.Y).ThenBy(c=>c.X))
        {
            if (nearby.Contains(cell) || board.Ladders.Contains(cell) ||
                board.TrenchLinks(cell).Count()!=2)
                continue;
            var distances = new Dictionary<Cell,int> { [cell]=0 };
            var queue = new Queue<Cell>();
            queue.Enqueue(cell);
            while (queue.TryDequeue(out var here))
            {
                if (distances[here]==5)
                    continue;
                foreach (var next in board.TrenchLinks(here))
                    if (distances.TryAdd(next,distances[here]+1))
                        queue.Enqueue(next);
            }
            if (distances.Count<6)
                continue;
            doors.Add(cell);
            nearby.UnionWith(distances.Keys);
        }
        return doors.ToImmutable();
    }

    private bool FrontThreatened(Side side,Cell door)
    {
        // Only a proximity signal. No hidden unit or position is added to
        // the player's contacts. Use the connected line, not just the door.
        if (!bunkerLines.TryGetValue(door,out var line))
        {
            line = TrenchSection(Map,side.Other(),door);
            foreach (var cell in line)
                if (Map.Bunkers.Contains(cell))
                    bunkerLines[cell] = line;
        }
        return pieces.Values.Any(p=>p.Side!=side && p.Kind.GroundTroop() && p.Ready(Tick) &&
            !p.Concealed && !p.Underground(Tick) && line.Any(c=>c.Within(p.Cell,10)));
    }

    private CoverResponse? ShelterBelow(Piece unit,int deadline)
    {
        if (!board.Trenches.Contains(unit.Cell) || breaches.Contains(unit.Cell) ||
            !EnemyTrench(Map,unit.Side.Other(),unit.Cell))
            return null;
        var paths = new Queue<ImmutableArray<Cell>>();
        var seen = new HashSet<Cell> { unit.Cell };
        paths.Enqueue([unit.Cell]);
        while (paths.TryDequeue(out var trail))
        {
            var door = trail[^1];
            int enter = Tick+trail.Length;
            if (enter>deadline)
                break;
            if (Map.Bunkers.Contains(door) &&
                pieces.Values.Count(p=>p.Response?.Visit?.Door==door)<BunkerCapacity)
            {
                if (FrontThreatened(unit.Side,door))
                    return null;
                return new(null,enter+BunkerSeconds*TicksPerSecond,true,
                    Visit:new(door,trail,enter));
            }
            if (trail.Length>=5)
                continue;
            foreach (var next in board.TrenchLinks(door))
                if (seen.Add(next) && !breaches.Contains(next) && EnemyTrench(Map,unit.Side.Other(),next))
                    paths.Enqueue(trail.Add(next));
        }
        return null;
    }

    private void LeaveShelters()
    {
        foreach (var unit in pieces.Values)
        {
            if (unit.Response?.Visit is not { } visit)
                continue;
            if (Tick>=unit.Response.Until || breaches.Contains(visit.Door) ||
                !unit.Underground(Tick) && visit.Trail.Any(breaches.Contains) ||
                FrontThreatened(unit.Side,visit.Door))
                pieces[unit.Id] = unit with { Response=null };
        }
    }

    private bool BreakTrench(Cell at)
    {
        if (!board.Trenches.Contains(at) || breaches.Contains(at))
            return false;
        if (Map.Bunkers.Contains(at))
        {
            int hits = bunkerHits.GetValueOrDefault(at)+1;
            bunkerHits[at] = hits;
            if (hits<=BunkerProtection)
                return false;
        }
        return breaches.Add(at);
    }
}
