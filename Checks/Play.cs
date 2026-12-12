using Redoubt;

internal static class Play
{
    public static void Check()
    {
        var board = new Board(5, 3, [new(1, 0)]);
        Cell goal = new(2, 1);
        Match Create() => new(board, [new Zone(goal)],
            [new(1, Side.Blue, new(0, 1)), new(2, Side.Blue, new(0, 2)), new(3, Side.Gold, new(4, 1))], 40, 2);
        var game = new Session(Create, Side.Blue, Difficulty.Normal);
        game.Select(new(0, 1), false);
        game.Select(new(0, 2), true);
        game.Command(new(4, 0));
        game.Command(null);
        if (game.Selection.Count != 2 || game.View.Own.Any(s => s.Target != null))
            throw new Exception("Mehrfachauswahl oder Halt");
        game.Command(goal);
        if (game.Command(new(1, 0)) != "Ziel unerreichbar" || game.View.Own.Any(s => s.Target != goal))
            throw new Exception("Blockiertes Ziel überschreibt Auftrag");
        game.Match.Paused = true;
        game.Step();
        if (game.View.Tick != 0)
            throw new Exception("Zeit läuft in Pause");
        game.Restart();
        if (game.Selection.Count > 0 || game.Match.Paused || game.View.Own.Any(s => s.Target != null))
            throw new Exception("Neustart");

        var match = Create();
        match.Submit(Side.Blue, new(1, goal));
        match.Submit(Side.Gold, new(3, goal));
        for (int i = 0; i < 8; i++)
            match.Advance();
        var view = match.Observe(Side.Blue);
        if (view.Score != 0 || view.RivalScore != 0 || view.Own[0].Rest != 4 ||
            match.Observe(Side.Gold).Own[0].Rest != 4 || view.Own[0].Cell != new Cell(0, 1))
            throw new Exception("Gleichzeitige Erschöpfung");
        var replacement = Planner.Plan(view).Single().Order;
        if (replacement.Id != 2 || replacement.Destination != goal)
            throw new Exception("Ersatz fehlt");
        match.Submit(Side.Blue, replacement);
        for (int i = 0; i < 4; i++)
            match.Advance();
        if (match.Observe(Side.Blue).Score != 1 || match.Observe(Side.Blue).Own[0].Energy != Squad.Capacity)
            throw new Exception("Erholung oder Intervall");
        match.Submit(Side.Blue, new(2, new(0, 2)));
        match.Submit(Side.Gold, new(3, goal));
        while (!match.Finished)
            match.Advance();
        if (match.Observe(Side.Blue).Outcome != "Niederlage" || match.Observe(Side.Gold).Outcome != "Sieg")
            throw new Exception("Kontrollwechsel");
        var draw = Create();
        while (!draw.Finished)
            draw.Advance();
        if (draw.Observe(Side.Blue).Outcome != "Unentschieden")
            throw new Exception("Gleichstand");
    }
}
