namespace Redoubt;

public static class Nearest
{
    public static IEnumerable<Decision> Plan(View view)
    {
        foreach (var squad in view.Own)
        {
            if (squad.Rest > 0)
                continue;
            var closest = view.Zones
                .Select(zone => (zone.Cell, Steps: view.Board.Route(squad.Cell, zone.Cell)?.Length))
                .Where(option => option.Steps.HasValue)
                .OrderBy(option => option.Steps)
                .FirstOrDefault();
            if (closest.Steps is int steps)
                yield return new Decision(new Order(squad.Id, closest.Cell), $"Nächste Zone in {steps} Schritten");
            else
                yield return new Decision(new Order(squad.Id, null), "Kein erreichbares Ziel");
        }
    }
}
