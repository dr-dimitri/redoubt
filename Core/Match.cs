namespace Redoubt;

public enum Side { Blue, Gold }
public record Squad(int Id, Side Side, Cell Cell, Cell? Target = null);
public record Order(int Id, Cell? Destination);
public record Decision(Order Order, string Reason);
public record View(Board Board, Zone[] Zones, Squad[] Own, Cell[] Contacts,
    int Tick, int Remaining, int Score, int RivalScore);

public sealed class Match
{
    private readonly Squad[] squads;
    private readonly Zone[] zones;
    private readonly int[] points = new int[2];
    private readonly int duration;
    public Board Board { get; }
    public int Tick { get; private set; }
    public bool Finished => Tick >= duration;

    public Match(Board board, IEnumerable<Zone> zones, IEnumerable<Squad> squads, int duration)
    {
        Board = board;
        this.zones = zones.ToArray();
        this.squads = squads.ToArray();
        this.duration = duration;
        if (duration <= 0 || this.squads.Select(s => s.Id).Distinct().Count() != this.squads.Length ||
            this.squads.Any(s => !board.Open(s.Cell)) || this.zones.Any(z => !board.Open(z.Cell)))
            throw new ArgumentException("Ungültiges Testfeld oder Zeitlimit.");
    }

    public View Observe(Side side)
    {
        var own = squads.Where(s => s.Side == side).ToArray();
        var contacts = squads.Where(s => s.Side != side &&
            own.Any(observer => observer.Cell.Distance(s.Cell) <= 3)).Select(s => s.Cell).ToArray();
        return new View(Board, [.. zones], own, contacts, Tick, duration - Tick,
            points[(int)side], points[1 - (int)side]);
    }

    public string? Submit(Side side, Order order)
    {
        if (Finished)
            return "Partie beendet";
        var index = Array.FindIndex(squads, s => s.Id == order.Id && s.Side == side);
        if (index < 0)
            return "Kein eigener Trupp";
        var squad = squads[index];
        if (order.Destination is Cell target && Board.Route(squad.Cell, target) is null)
            return "Ziel unerreichbar";
        squads[index] = squad with { Target = order.Destination };
        return null;
    }

    public void Advance()
    {
        if (Finished)
            return;
        for (int i = 0; i < squads.Length; i++)
        {
            var squad = squads[i];
            if (squad.Target is not Cell target)
                continue;
            var route = Board.Route(squad.Cell, target);
            if (route is { Length: > 0 })
                squads[i] = squad with { Cell = route[0] };
        }
        Tick++;
        foreach (var zone in zones)
        {
            var occupants = squads.Where(s => s.Cell == zone.Cell).Select(s => s.Side).Distinct().ToArray();
            if (occupants.Length == 1)
                points[(int)occupants[0]] += zone.Value;
        }
    }
}
