namespace Redoubt;

public enum Side { Blue, Gold }
public record Squad(int Id, Side Side, Cell Cell, Cell? Target = null, int Energy = 4, int Rest = 0)
{
    public const int Capacity = 4;
}
public record Contact(Cell Cell, int Energy, int Rest);
public record Order(int Id, Cell? Destination);
public record Decision(Order Order, string Reason);
public record View(Board Board, Zone[] Zones, Squad[] Own, Contact[] Contacts,
    int Tick, int Remaining, int Score, int RivalScore, int Interval)
{
    public string Outcome => Score.CompareTo(RivalScore) switch
    {
        > 0 => "Sieg",
        < 0 => "Niederlage",
        _ => "Unentschieden"
    };
}

public sealed class Match
{
    private readonly Squad[] squads;
    private readonly Zone[] zones;
    private readonly int[] points = new int[2];
    private readonly int duration;
    private readonly int interval;
    private readonly Cell[] starts;
    public Board Board { get; }
    public int Tick { get; private set; }
    public bool Finished => Tick >= duration;
    public bool Paused { get; set; }

    public Match(Board board, IEnumerable<Zone> zones, IEnumerable<Squad> squads, int duration, int interval = 1)
    {
        Board = board;
        this.zones = zones.ToArray();
        this.squads = squads.ToArray();
        this.duration = duration;
        this.interval = interval;
        starts = this.squads.Select(s => s.Cell).ToArray();
        if (duration <= 0 || interval <= 0 || this.squads.Select(s => s.Id).Distinct().Count() != this.squads.Length ||
            this.squads.Any(s => !board.Open(s.Cell)) || this.zones.Any(z => !board.Open(z.Cell)))
            throw new ArgumentException("Ungültiges Testfeld oder Zeitlimit.");
    }

    public View Observe(Side side)
    {
        var own = squads.Where(s => s.Side == side).ToArray();
        var contacts = squads.Where(s => s.Side != side &&
            own.Any(observer => observer.Cell.Distance(s.Cell) <= 3))
            .Select(s => new Contact(s.Cell, s.Energy, s.Rest)).ToArray();
        return new View(Board, [.. zones], own, contacts, Tick, duration - Tick,
            points[(int)side], points[1 - (int)side], interval);
    }

    public string? Validate(Side side, Order order)
    {
        if (Finished)
            return "Partie beendet";
        if (Paused)
            return "Partie pausiert";
        var index = Array.FindIndex(squads, s => s.Id == order.Id && s.Side == side);
        if (index < 0)
            return "Kein eigener Trupp";
        var squad = squads[index];
        if (squad.Rest > 0)
            return "Trupp erholt sich";
        if (order.Destination is Cell target && Board.Route(squad.Cell, target) is null)
            return "Ziel unerreichbar";
        return null;
    }

    public string? Submit(Side side, Order order)
    {
        var error = Validate(side, order);
        if (error != null)
            return error;
        var index = Array.FindIndex(squads, s => s.Id == order.Id);
        squads[index] = squads[index] with { Target = order.Destination };
        return null;
    }

    public void Advance()
    {
        if (Finished || Paused)
            return;
        for (int i = 0; i < squads.Length; i++)
        {
            var squad = squads[i];
            if (squad.Rest > 0)
            {
                squads[i] = squad with
                {
                    Rest = squad.Rest - 1,
                    Energy = squad.Rest == 1 ? Squad.Capacity : 0
                };
                continue;
            }
            if (squad.Target is not Cell target)
                continue;
            var route = Board.Route(squad.Cell, target);
            if (route is { Length: > 0 })
                squads[i] = squad with { Cell = route[0] };
        }
        Tick++;
        if (Tick % interval != 0)
            return;
        foreach (var zone in zones)
        {
            var occupants = squads.Where(s => s.Cell == zone.Cell && s.Rest == 0).ToArray();
            if (occupants.Length == 0)
                continue;
            if (occupants.All(s => s.Side == occupants[0].Side))
            {
                points[(int)occupants[0].Side] += zone.Value;
                continue;
            }
            foreach (var squad in occupants)
            {
                int i = Array.IndexOf(squads, squad);
                squads[i] = squad.Energy == 1
                    ? squad with { Cell = starts[i], Target = null, Energy = 0, Rest = 2 * interval }
                    : squad with { Energy = squad.Energy - 1 };
            }
        }
    }
}
