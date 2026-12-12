using Redoubt;

internal static class Planning
{
    public static void Check()
    {
        foreach (var side in Enum.GetValues<Side>())
        {
            foreach (bool mirror in new[] { false, true })
            {
                CheckAssignments(side, mirror);
                CheckChanges(side, mirror);
            }
        }
    }

    private static void CheckAssignments(Side side, bool mirror)
    {
        Cell At(int x) => new(mirror ? 6 - x : x, 0);
        var match = new Match(new Board(7, 1, []), [new Zone(At(0)), new Zone(At(6))],
            [new Squad(1, side, At(3)), new Squad(2, side, At(3))], 5);
        while (!match.Finished)
        {
            var view = match.Observe(side);
            var orders = Planner.Plan(view).Select(d => d.Order).ToArray();
            if (orders.Select(o => o.Destination).Distinct().Count() != 2)
                throw new Exception("Doppelte Vergabe");
            foreach (var order in orders)
                if (match.Submit(side, order) != null)
                    throw new Exception("Ungültige Zuweisung");
            match.Advance();
        }
        if (match.Observe(side).Score != 6)
            throw new Exception("Beide Zonen müssen je drei Punkte bringen");

        var occupied = match.Observe(side) with
        {
            Remaining = 10,
            Own = [new Squad(1, side, At(1)), new Squad(2, side, At(0))]
        };
        if (Planner.Plan(occupied).First().Order.Destination != At(6))
            throw new Exception("Freier Trupp belegt bereits besetzte Zone");
    }

    private static void CheckChanges(Side side, bool mirror)
    {
        Cell At(int x) => new(mirror ? 6 - x : x, 0);
        var field = new Board(7, 1, []);
        var view = new Match(field, [new Zone(At(0), 20), new Zone(At(6), 21)],
            [new Squad(1, side, At(3), At(0))], 10).Observe(side);
        Cell? Target(View observation) => Planner.Plan(observation).Single().Order.Destination;
        if (Target(view) != At(0))
            throw new Exception("Instabil bei kleiner Wertänderung");
        var blocked = view with { Board = new Board(7, 1, [At(1)]) };
        if (Target(blocked) != At(6))
            throw new Exception("Neues Hindernis ignoriert");
        var isolated = view with { Board = new Board(7, 1, [At(1), At(5)]) };
        if (Target(isolated) != null || Target(blocked) == null)
            throw new Exception("Warten und erneutes Planen");
    }
}
