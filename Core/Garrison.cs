namespace Redoubt;

public sealed partial class Battle
{
    // One doorway order goes to the closest reachable squad in the selection.
    // Other selected squads keep their orders. Only friendly orders reserve a site.
    private string? EnterHouse(Side side, int[] group, Cell site)
    {
        if (houses.GetValueOrDefault(site) <= 0)
            return "Stehendes Dorfgebäude wählen";
        var view = Observe(side);
        if (view.Occupant(site) != null)
            return "Gebäude bereits besetzt";
        if (view.Own.Any(p => p.Entering && p.Target == site && !group.Contains(p.Id)))
            return "Ein Trupp ist bereits unterwegs";
        Piece? candidate = null;
        var fixedSites = FixedSites(view);
        int distance = int.MaxValue;
        bool infantry = false;
        foreach (int id in group.Order())
        {
            if (!pieces.TryGetValue(id, out var unit) || unit.Side != side || !unit.Ready(Tick))
                return "Einheit nicht verfügbar";
            if (!unit.Kind.GroundTroop())
                continue;
            infantry = true;
            var route = board.Route(unit.Cell, site, fixedSites, breaches,
                leaveHouse: unit.Garrisoned, enterHouse: true);
            if (route == null || route.Length >= distance)
                continue;
            candidate = unit;
            distance = route.Length;
        }
        if (candidate == null)
            return infantry ? "Gebäude unerreichbar" : "Einen Bodentrupp wählen";
        foreach (var other in view.Own)
            if (other.Id != candidate.Id && other.Target == site && other.Entering)
                pieces[other.Id] = other with { Target = null, Entering = false,
                    Assignment = other.Assignment is AmbushOrder ? null : other.Assignment };
        pieces[candidate.Id] = candidate with
        {
            Station = null, Joining = false, Waiting = false, Treating = null, PatientOrder = null, AidBase = null,
            Response = null, Duty = null, Halted = false,
            Target = site, Assignment = null, Automatic = null, Entering = true, WindowOrder = false, Repairing = null, RepairOrder = null
        };
        return null;
    }

    private void Collapse(Cell site, Dictionary<int,int> damage)
    {
        foreach (var p in pieces.Values.Where(p => p.Target == site || p.Garrisoned && p.Cell == site).ToArray())
        {
            if (p.Garrisoned && p.Cell == site)
            {
                damage[p.Id] = damage.GetValueOrDefault(p.Id) + Buildings.CollapseDamage(p.Stats.Health);
                // A squad may already have a confirmed march out of the
                // house while its next movement step is still pending.
                pieces[p.Id] = p with
                {
                    Garrisoned = false, DefenceHouse = false, Entering = false, WindowOrder = false,
                    Target = p.Assignment is MarchOrder ? p.Target : null,
                    Assignment = p.Assignment is AmbushOrder ? new Assignment(OrderKind.Hold) :
                        p.Assignment is MarchOrder or { Kind: OrderKind.Hold } ? p.Assignment : null,
                    Repairing = null, RepairOrder = null
                };
            }
            else if (p.Assignment?.Kind!=OrderKind.Barrage)
                pieces[p.Id] = p with { Target = null, Entering = false,
                    Assignment = p.Assignment?.Kind == OrderKind.Cover ? p.Assignment : null };
        }
    }
}
