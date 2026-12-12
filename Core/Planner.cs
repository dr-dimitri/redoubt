namespace Redoubt;

public static class Planner
{
    private sealed record Candidate(Squad Squad, Zone Zone, int Travel, double Merit);

    public static IEnumerable<Decision> Plan(View view)
    {
        // Reserve both the destination and the squad when accepting an assignment.
        var candidates = new List<Candidate>();
        foreach (var squad in view.Own)
        {
            foreach (var zone in view.Zones)
            {
                if (view.Board.Route(squad.Cell, zone.Cell) is not { } route)
                    continue;
                int travel = route.Length;
                int scoringTicks = view.Remaining - Math.Max(0, travel - 1);
                if (scoringTicks <= 0)
                    continue;
                double merit = scoringTicks * zone.Value;
                if (squad.Target == zone.Cell)
                    merit *= 1.10;
                candidates.Add(new Candidate(squad, zone, travel, merit));
            }
        }

        var reserved = new HashSet<Cell>();
        var assignments = new Dictionary<int, Candidate>();
        foreach (var choice in candidates.OrderByDescending(c => c.Merit).ThenBy(c => c.Travel))
        {
            if (assignments.ContainsKey(choice.Squad.Id) || !reserved.Add(choice.Zone.Cell))
                continue;
            assignments.Add(choice.Squad.Id, choice);
        }

        foreach (var squad in view.Own)
        {
            if (!assignments.TryGetValue(squad.Id, out var choice))
            {
                yield return new Decision(new Order(squad.Id, null), "Ziele vergeben oder außer Reichweite");
                continue;
            }

            var reason = $"Wert {choice.Zone.Value}, Weg {choice.Travel}, Restzeit {view.Remaining}, Bewertung {choice.Merit:F1}";
            yield return new Decision(new Order(squad.Id, choice.Zone.Cell), reason);
        }
    }
}
