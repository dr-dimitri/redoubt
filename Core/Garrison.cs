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
        if (view.Occupant(site) is Piece inside && (inside.Side!=side || group.Contains(inside.Id)))
            return "Gebäude bereits besetzt";
        bool wait=view.Own.Any(p=>!group.Contains(p.Id) && HoldsPlace(p,site));
        Piece? candidate = null;
        Cell? outside = null;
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
            var route = wait ? WaitingRoute(view,unit,site) : board.Route(unit.Cell, site, fixedSites, breaches,
                leaveHouse: unit.Garrisoned, enterHouse: true);
            if (route == null || route.Length >= distance)
                continue;
            candidate = unit;
            if (wait) outside=route.Length==0 ? unit.Cell : route[^1];
            distance = route.Length;
        }
        if (candidate == null)
            return infantry ? "Gebäude unerreichbar" : "Einen Bodentrupp wählen";
        if (view.Own.Any(p=>p.Id!=candidate.Id && group.Contains(p.Id) && p.Entering && p.Target==site))
            return "Ein Trupp ist bereits unterwegs";
        ApplyCommand(side,[candidate.Id],null);
        var ready=pieces[candidate.Id];
        pieces[candidate.Id]=outside is Cell place ? WaitAt(ready,site,place) :
            ready with { Target=site, Entering=true };
        return null;
    }

    private void Collapse(Cell site, Dictionary<int,int> damage)
    {
        foreach (var waiter in pieces.Values.Where(p=>p.WaitFor==site))
            pieces[waiter.Id]=waiter with { Target=null, WaitFor=null, Waiting=false };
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
                        p.Assignment is MarchOrder or RetreatToPost or { Kind: OrderKind.Hold } ? p.Assignment : null,
                    Repairing = null, RepairOrder = null
                };
            }
            else if (p.Assignment?.Kind!=OrderKind.Barrage)
                pieces[p.Id] = p with { Target = null, Entering = false,
                    Assignment = p.Assignment is RetreatToPost or { Kind:OrderKind.Cover } ? p.Assignment : null };
        }
    }
}
