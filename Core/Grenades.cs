namespace Redoubt;

public readonly record struct Toss(Cell From, Explosion Impact)
{
    public const int FlightTicks = 2;
}

public sealed partial class Battle
{
    public const int GrenadeCooldown = 8*TicksPerSecond;
    public const int GrenadePower = 28;
    private readonly Random grenadeRoll;
    private readonly List<Toss> throws = [];

    private bool TryGrenade(Piece actor, Piece target, Piece[] units)
    {
        if (actor.Kind!=Kind.Infantry || !target.Kind.GroundTroop() || actor.GrenadeAt>Tick ||
            !actor.Cell.Within(target.Cell,2))
            return false;

        Explosion At(Cell c) => Explosion.Create(c,actor.Cell,Kind.Infantry,Tick+Toss.FlightTicks,explosionId+1);
        bool Clear(Explosion blast) => !units.Any(p=>p.Side==actor.Side && !p.Kind.Airborne() &&
            (blast.Contains(p.Cell) || p.Id!=actor.Id && p.Kind.GroundTroop() &&
                (p.Response?.Destination ?? p.Target) is Cell goal && blast.Contains(goal)));
        var hit = At(target.Cell);
        if (!Clear(hit))
            return false;

        // Both outcomes must be possible before rolling. A miss cannot
        // accidentally count as a hit on the same stationary target.
        var misses = new List<Explosion>();
        for (int x=-1;x<=1;x++)
        for (int y=-1;y<=1;y++)
        {
            var c = new Cell(target.Cell.X+x,target.Cell.Y+y);
            if (!board.Contains(c))
                continue;
            var miss = At(c);
            if (!miss.Contains(target.Cell) && Clear(miss))
                misses.Add(miss);
        }
        if (misses.Count==0)
            return false;
        var blast = grenadeRoll.Next(10)<7 ? hit : misses[grenadeRoll.Next(misses.Count)];
        explosionId++;
        throws.Add(new(actor.Cell,blast));
        pieces[actor.Id] = actor with
        {
            GrenadeAt = Tick+GrenadeCooldown, FireAt = Tick+actor.Stats.Cooldown, LastAttack = Tick
        };
        return true;
    }
}
