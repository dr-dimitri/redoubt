using Redoubt;

internal static class Scenarios
{
    public static void Check()
    {
        foreach (var map in Somme.Maps)
        {
            foreach (var squad in map.Starts)
            foreach (var zone in map.Zones)
                if (map.Board.Route(squad.Cell, zone.Cell) == null)
                    throw new Exception($"Zone in {map.Name} unerreichbar");

            foreach (var side in Enum.GetValues<Side>())
            foreach (var level in Enum.GetValues<Difficulty>())
                Run(map, side, level);
        }
        try
        {
            _ = new Scenario("", "", "", "", "", 0, 0);
            throw new Exception("Leeres Szenario akzeptiert");
        }
        catch (ArgumentException) { }
    }

    private static void Run(Scenario map, Side side, Difficulty level)
    {
        var game = new Session(map.Create, side, level);
        var history = new Dictionary<int, Queue<Cell>>();
        int loops = 0;
        int idle = 0;
        while (!game.Match.Finished)
        {
            foreach (var action in Nearest.Plan(game.View))
                if (game.Match.Submit(side, action.Order) != null)
                    throw new Exception("Unzulässiger Testbefehl");

            game.Step();
            var view = game.Match.Observe(game.Computer);
            if (view.Own.All(s => s.Target == null) && view.Own.Any(s => s.Rest == 0) && view.Remaining > 30)
                idle++;
            else
                idle = 0;
            if (idle > 6)
                throw new Exception($"Stillstand in {map.Name}, {level}, {view.Tick}");
            foreach (var squad in view.Own)
            {
                if (!history.TryGetValue(squad.Id, out var path))
                    history[squad.Id] = path = new Queue<Cell>();
                if (squad.Rest > 0 || squad.Cell == squad.Target)
                    path.Clear();
                else if (squad.Target is Cell target && (path.Count == 0 || path.Last() != target))
                {
                    path.Enqueue(target);
                    if (path.Count >= 4)
                    {
                        Console.WriteLine($"Wechsel {view.Tick} {squad} {string.Join(' ', path)}");
                        loops++;
                    }
                }
            }
        }
        var end = game.View;
        Console.WriteLine($"{map.Name} {side} {level}: {end.Score} zu {end.RivalScore}, Schleifen {loops}");
        if (loops != 0 || end.Score + end.RivalScore == 0)
            throw new Exception("Kein Fortschritt");
        game.Restart();
        if (game.View.Tick != 0 || game.View.Score + game.View.RivalScore != 0 ||
            game.View.Own.Any(s => s.Target != null))
            throw new Exception("Szenario nicht zurückgesetzt");
    }
}
