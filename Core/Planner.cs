namespace Redoubt;

public enum Difficulty { Leicht, Normal, Schwer }

public static class Planner
{
    private sealed record Candidate(Squad Squad, Zone Zone, int Travel, double Merit);

    public static IEnumerable<Decision> Decide(View view, Difficulty level = Difficulty.Normal)
    {
        int interval = level switch
        {
            Difficulty.Leicht => 6,
            Difficulty.Normal => 3,
            Difficulty.Schwer => 1,
            _ => throw new ArgumentOutOfRangeException(nameof(level))
        };
        return (view.Tick + 1) % interval == 0 ? Plan(view, level) : [];
    }

    public static IEnumerable<Decision> Plan(View view, Difficulty level = Difficulty.Normal)
    {
        var available = view.Own.Where(s => s.Rest == 0).ToArray();
        var candidates = new List<Candidate>();
        foreach (var squad in available)
        {
            foreach (var zone in view.Zones)
            {
                if (view.Board.Route(squad.Cell, zone.Cell) is not { } route)
                    continue;
                int travel = route.Length;
                int last = (view.Tick + view.Remaining) / view.Interval;
                int scoringTicks = last - (view.Tick + Math.Max(0, travel - 1)) / view.Interval;
                if (scoringTicks <= 0)
                    continue;
                double merit = scoringTicks * zone.Value;
                // Value a fresh replacement consistently, even as contacts leave sight.
                merit *= .75 + .25 * squad.Energy / Squad.Capacity;
                if (squad.Target == zone.Cell)
                    merit *= 1.10;
                candidates.Add(new Candidate(squad, zone, travel, merit));
            }
        }

        var ranked = candidates.OrderByDescending(c => c.Merit).ThenBy(c => c.Travel).ToArray();
        var assignments = Assign(ranked, level);
        if (level == Difficulty.Schwer)
            PlanRelief(view, ranked, assignments);

        foreach (var squad in available)
        {
            if (!assignments.TryGetValue(squad.Id, out var choice))
            {
                yield return new Decision(new Order(squad.Id, null), "Ziele vergeben oder außer Reichweite");
                continue;
            }

            var reason = $"{level}, Wert {choice.Zone.Value}, Weg {choice.Travel}, Restzeit {view.Remaining}, Bewertung {choice.Merit:F1}";
            yield return new Decision(new Order(squad.Id, choice.Zone.Cell), reason);
        }
    }

    private static void PlanRelief(View view, Candidate[] ranked, Dictionary<int, Candidate> assignments)
    {
        // A spare squad can arrive as the current occupant runs out of energy.
        foreach (var choice in ranked)
        {
            if (assignments.ContainsKey(choice.Squad.Id))
                continue;
            var zone = choice.Zone.Cell;
            var occupant = view.Own.FirstOrDefault(s => s.Cell == zone && s.Rest == 0);
            if (occupant == null || !view.Contacts.Any(c => c.Cell == zone))
                continue;
            int untilRest = occupant.Energy * view.Interval - view.Tick % view.Interval;
            if (choice.Travel >= untilRest || choice.Squad.Target == zone)
                assignments.Add(choice.Squad.Id, choice);
        }
    }

    private static Dictionary<int, Candidate> Assign(Candidate[] ranked, Difficulty level)
    {
        var result = new Dictionary<int, Candidate>();
        if (ranked.Length == 0)
            return result;

        // With two zones, each first choice leaves at most one useful follow-up.
        if (level == Difficulty.Schwer)
        {
            double Combined(Candidate first)
            {
                var second = ranked.FirstOrDefault(c =>
                    c.Squad.Id != first.Squad.Id && c.Zone != first.Zone);
                return first.Merit + (second?.Merit ?? 0);
            }
            var best = ranked.MaxBy(Combined)!;
            result.Add(best.Squad.Id, best);
        }

        foreach (var choice in ranked)
        {
            if (level != Difficulty.Leicht && result.Values.Any(c => c.Zone == choice.Zone))
                continue;
            result.TryAdd(choice.Squad.Id, choice);
        }
        return result;
    }
}
