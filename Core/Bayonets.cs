namespace Redoubt;

public sealed partial record Piece
{
    public bool ManualBayonet { get; init; }
    // A visible contact shows the prop, without disclosing the order or preference.
    internal bool ContactBayonet { get; init; }

    // Derive the temporary state from the current order and terrain. Cancelling an
    // assault or stepping out of cover must not change the player's preference.
    internal bool BayonetActive(Board board, IReadOnlySet<Cell> breaches,Platoon? group) =>
        Kind==Kind.Infantry && (ManualBayonet || Concealed || Assignment?.Kind==OrderKind.Assault ||
            CanFollowPlatoon && group is { Leader:not null,Order.Sweep.Secured:false } ||
            board.Trenches.Contains(Cell) && !breaches.Contains(Cell));
}

public partial record BattleView
{
    public bool BayonetActive(Piece unit) => unit.Side==Side ? unit.BayonetActive(Board,Breaches,
        unit.PlatoonNumber is int n ? Platoons.FirstOrDefault(g=>g.Number==n) : null) : unit.ContactBayonet;
}

public sealed partial class Battle
{
    private readonly Random bayonetRoll;

    public string? SetBayonet(Side side, IEnumerable<int> ids, bool enabled)
    {
        if (Paused || Finished)
            return "Partie angehalten";
        var group = ids.Distinct().Select(id=>pieces.GetValueOrDefault(id)).ToArray();
        if (group.Any(p=>p==null || p.Side!=side || !p.Ready(Tick)))
            return "Einheit nicht verfügbar";
        var infantry = group.OfType<Piece>().Where(p=>p.Kind==Kind.Infantry).ToArray();
        if (infantry.Length==0)
            return "Infanterie wählen";
        foreach (var unit in infantry)
            pieces[unit.Id] = unit with { ManualBayonet=enabled };
        return null;
    }

    private bool BayonetActive(Piece unit) => unit.BayonetActive(board,breaches,FormationOf(unit));
    private bool MissesShot(Piece unit) => BayonetActive(unit) && bayonetRoll.Next(10)==0;

    private bool CanMelee(Piece unit, Piece target) => BayonetActive(unit) &&
        !unit.Garrisoned && target.Kind.GroundTroop() && !target.Garrisoned;

    private bool Melee(Piece unit, Piece target) =>
        CanMelee(unit,target) && board.Adjacent(unit.Cell,target.Cell);

    // Only a directed attack closes the remaining gap. A guard stays at its post.
    private bool ApproachForMelee(Piece unit, Piece target) =>
        CanMelee(unit,target) && Spots(unit,target) && !Ignored(target) &&
        (unit.Assignment?.Kind is OrderKind.Attack or OrderKind.Assault ||
            unit.Assignment==null && unit.Automatic==null && unit.Duty==null);
}
