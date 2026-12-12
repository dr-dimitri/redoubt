using Redoubt;

internal static class Profiles
{
    public static void Check(Func<int, Match> create)
    {
        CheckLookahead();
        var means = new List<double>();
        foreach (var level in Enum.GetValues<Difficulty>())
        {
            CheckReactionTime(level);
            var scores = new List<(int Seed, Side Side, int Difference)>();
            int invalid = 0;
            int stalls = 0;
            foreach (var seed in Enumerable.Range(1916, 10))
            {
                foreach (var side in Enum.GetValues<Side>())
                {
                    var game = create(seed);
                    var other = side == Side.Blue ? Side.Gold : Side.Blue;
                    while (!game.Finished)
                    {
                        var view = game.Observe(side);
                        var orders = Planner.Decide(view, level).ToArray();
                        foreach (var decision in orders)
                            if (game.Submit(side, decision.Order) != null)
                                invalid++;
                        foreach (var decision in Nearest.Plan(game.Observe(other)))
                            if (game.Submit(other, decision.Order) != null)
                                invalid++;

                        game.Advance();
                        var next = game.Observe(side);
                        if (orders.Length > 0 &&
                            view.Own.All(s => !view.Zones.Any(z => z.Cell == s.Cell)) &&
                            view.Own.Select(s => s.Cell).SequenceEqual(next.Own.Select(s => s.Cell)) &&
                            view.Own.Any(s => s.Rest == 0 && view.Zones.Any(z =>
                                view.Board.Route(s.Cell, z.Cell)?.Length <= view.Remaining)))
                            stalls++;
                    }
                    var end = game.Observe(side);
                    scores.Add((seed, side, end.Score - end.RivalScore));
                }
            }

            means.Add(scores.Average(s => s.Difference));
            Console.WriteLine($"{level}: {scores.Count} Spiele, Ø Differenz {means.Last():F2}, ungültig {invalid}, Stillstände {stalls}");
            Console.WriteLine($"Min {scores.MinBy(s => s.Difference)}, Max {scores.MaxBy(s => s.Difference)}");
            if (invalid != 0 || stalls != 0)
                throw new Exception($"Profil {level} überprüfen");
        }
        if (!(means[0] < means[1] && means[1] < means[2]))
            throw new Exception("Stufen nicht klar geordnet");
    }

    private static void CheckReactionTime(Difficulty level)
    {
        var match = new Match(new Board(5, 1, []), [new Zone(new(0, 0), 2), new Zone(new(4, 0))],
            [new Squad(1, Side.Gold, new(2, 0), new(0, 0))], 15);
        var changed = match.Observe(Side.Gold) with { Zones = [new Zone(new(0, 0)), new Zone(new(4, 0), 3)] };
        int tick = Enumerable.Range(0, 6).First(t =>
            Planner.Decide(changed with { Tick = t }, level).SingleOrDefault()?.Order.Destination == new Cell(4, 0));
        int expected = level switch { Difficulty.Leicht => 5, Difficulty.Normal => 2, _ => 0 };
        if (tick != expected)
            throw new Exception($"Falsche Reaktionszeit für {level}");
    }

    private static void CheckLookahead()
    {
        int Score(Difficulty level)
        {
            var match = new Match(new Board(6, 1, []), [new Zone(new(2, 0)), new Zone(new(5, 0))],
                [new Squad(1, Side.Blue, new(3, 0)), new Squad(2, Side.Blue, new(0, 0))], 3);
            foreach (var choice in Planner.Plan(match.Observe(Side.Blue), level))
                match.Submit(Side.Blue, choice.Order);
            while (!match.Finished)
                match.Advance();
            return match.Observe(Side.Blue).Score;
        }
        if (Score(Difficulty.Schwer) != 4 || Score(Difficulty.Normal) != 3)
            throw new Exception("Folgeauftrag bei knappem Zeitbudget");
    }
}
