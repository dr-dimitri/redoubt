namespace Redoubt;

// Target is set only during the approach. At the site a null deadline means
// the enemy still has sight of the squad. Only the owner sees these orders.
public sealed record AmbushOrder(int? ReadyAt = null, bool Hidden = false) : Assignment(OrderKind.Ambush);
public sealed record AfterAmbush(int TriggeredAt) : Assignment(OrderKind.Hold);

public sealed partial record Piece
{
    public bool Concealed => Assignment is AmbushOrder { Hidden:true };
}

public sealed partial class Battle
{
    public const int AmbushTicks = 3 * TicksPerSecond;
    private readonly Random ambushRoll;

    // Both the preview and the final click use only this side's observation.
    // One route search per squad, even when highlighting a whole village.
    public static IReadOnlyDictionary<Cell,int> AmbushSites(BattleView view, IEnumerable<int> ids)
    {
        var selected = ids.ToHashSet();
        var sites = view.Board.Cells().Where(c=>view.Map.Crater(c) || view.StandingHouse(c)).ToHashSet();
        var closest = new Dictionary<Cell,int>();
        var costs = new Dictionary<Cell,int>();
        foreach (var unit in view.Own.Where(p=>selected.Contains(p.Id) && p.Kind==Kind.Infantry &&
                     p.Ready(view.Tick)).OrderBy(p=>p.Id))
        {
            foreach (var (site,cost) in AmbushCosts(view,unit,sites))
            {
                if (cost>=costs.GetValueOrDefault(site,int.MaxValue))
                    continue;
                closest[site] = unit.Id;
                costs[site] = cost;
            }
        }
        return closest;
    }

    internal static Dictionary<Cell,int> AmbushCosts(BattleView view, Piece unit,
        IReadOnlySet<Cell> sites, int budget = int.MaxValue)
    {
        var blocked = Blocked(unit,view);
        var reserved = Reservations(view.Own,unit);
        AllowPassage(unit,view,blocked,reserved);
        var costs = view.Board.CostsTo(unit.Cell,sites,blocked,view.Breaches,unit.Garrisoned,budget);
        foreach (var site in reserved)
            costs.Remove(site);
        return costs;
    }

    public static IEnumerable<Cell> AmbushFields(Board board, Cell centre)
    {
        for (int dy=-1; dy<=1; dy++)
        for (int dx=-1; dx<=1; dx++)
        {
            var cell = new Cell(centre.X+dx,centre.Y+dy);
            if (cell!=centre && board.Contains(cell))
                yield return cell;
        }
    }

    private string Ambush(BattleView view, Piece[] group, Cell? point)
    {
        if (!group.Any(p=>p.Kind==Kind.Infantry))
            return "Infanterie wählen";
        if (point is not Cell site || !Map.Crater(site) && !view.StandingHouse(site))
            return "Trichter oder stehendes Dorfgebäude wählen";
        if (!AmbushSites(view,group.Select(p=>p.Id)).TryGetValue(site,out int id))
            return "Hinterhalt hier belegt oder unerreichbar";
        var unit = pieces[id];
        bool here = unit.Cell==site;
        if (unit.Assignment is AmbushOrder && (unit.Target ?? unit.Cell)==site)
            return "Hinterhalt bereits befohlen";
        ApplyCommand(view.Side,[id],null);
        var squad = pieces[id] with
        {
            DefenceHouse = false, Entering = !here && view.StandingHouse(site),
            Target = here ? null : site, Assignment = new AmbushOrder()
        };
        pieces[id] = here ? PrepareAmbush(squad) : squad;
        return "Hinterhalt   ·   Ein Infanterietrupp bestätigt";
    }

    private Piece PrepareAmbush(Piece unit)
    {
        var order = (AmbushOrder)unit.Assignment!;
        if (pieces.Values.Any(p=>p.Side!=unit.Side && Spots(p,unit)))
            return order.ReadyAt==null ? unit : unit with { Assignment = new AmbushOrder() };
        if (order.ReadyAt==null)
            return unit with { Assignment = new AmbushOrder(Tick+AmbushTicks) };
        return Tick<order.ReadyAt ? unit : unit with { Assignment = order with { Hidden=true } };
    }

    private void TriggerAmbush(Piece actor, Piece[] visible, Dictionary<int,int> damage)
    {
        var fields = AmbushFields(board,actor.Cell);
        var target = visible.Where(p=>p.Kind.GroundTroop() && p.Ready(Tick) && CanEngage(actor,p) &&
                fields.Contains(p.Cell))
            .MinBy(p=>(!Melee(actor,p),actor.Cell.Distance(p.Cell),p.Id));
        if (target==null)
            return;

        // A single result replaces the normal attack, including the grenade
        // and both miss checks. Losses still resolve on the shared snapshot.
        bool melee = Melee(actor,target);
        bool hit = melee || ambushRoll.Next(10)!=0;
        if (hit)
            damage[target.Id] = target.Health;
        impacts.Add(new Impact(actor.Cell,target.Cell,actor.Kind,false,hit ? target.Kind : null) { Melee=melee });
        pieces[actor.Id] = actor with
        {
            Assignment = new AfterAmbush(Tick), FireAt = Tick+actor.Stats.Cooldown,
            LastAttack = melee ? actor.LastAttack : Tick
        };
    }
}
