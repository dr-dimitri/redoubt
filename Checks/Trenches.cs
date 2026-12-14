using Redoubt;

internal static class Trenches
{
    private static void Require(bool ok, string error)
    {
        if (!ok)
            throw new InvalidOperationException(error);
    }

    private static void Step(Battle battle, int ticks)
    {
        for (int i = 0; i < ticks; i++)
            battle.Advance();
    }

    public static void Check()
    {
        foreach (var map in Somme.Maps)
        {
            var board = map.Board;
            // Count only the cells strictly between the two front lines.
            // Totals across the previous 32-row scenario layouts.
            int previous = map.IsVillage ? 1852 : 1702;
            int removed = (int)Math.Round(previous * .10 / 32);
            int gap = board.Trenches.GroupBy(c => c.Y).Sum(row =>
                row.Where(c => c.X >= board.Width / 2).Min(c => c.X) -
                row.Where(c => c.X < board.Width / 2).Max(c => c.X) - 1);
            Require(board.Height == 32 && board.Width == (map.IsVillage ? 82 : 83) - removed && gap == previous - removed * 32,
                $"Abstand der Fronten in {map.Name}");
            Require(board.Ladders.Count > 1 && board.Ladders.IsSubsetOf(board.Trenches), "Leitern fehlen");
            Require(board.Ladders.All(c => board.TrenchLinks(c).Count() >= 2),
                "Leiter an einem losen Ende");
            Require(board.Trenches.Any(c => board.TrenchLinks(c).Any(n => n.Distance(c) == 2)), "Keine Bögen");
            foreach (var cell in board.Trenches)
            {
                Require(board.TrenchLinks(cell).Any(), $"Isolierter Abschnitt {cell}");
                var path = board.Route(cell, map.Base(Side.Blue));
                Require(path != null, $"Sackgasse {map.Name} {cell}");
                var from = cell;
                foreach (var to in path!)
                {
                    Require(!board.Trenches.Contains(from) || board.Trenches.Contains(to) ||
                        board.Ladders.Contains(from), "Graben ohne Leiter verlassen");
                    from = to;
                }
            }
            foreach (var side in Enum.GetValues<Side>())
            foreach (var type in Roster.Menu.Where(k => k.Artillery()))
            {
                if (type != Kind.Heavy)
                    CheckRange(map, side, type, (double)gap / board.Height);
                Breach(map, side, type);
            }
        }
        Walk();
        OccupiedTrench();
        Wire();
    }

    private static void CheckRange(Scenario map, Side side, Kind kind, double gap)
    {
        int forward = side == Side.Blue ? 1 : -1;
        var site = map.Lines[(int)side].Front.Select(c => c with { X = c.X - forward })
            .First(c => map.Terrain(c) == '.');
        var game = map.Create();
        game.Add(side,kind,site,0);
        var post = game.Observe(side).Own.Single(p => p.Kind == kind);
        int max = post.Stats.Range;
        double depth = gap * (kind == Kind.Light ? .30 : .50);
        Require(Math.Abs(max - 1 - depth) <= .5 && post.Stats == map.Info(kind) &&
            post.Stats.Hint.Contains($"4–{max} "), $"Reichweitenanzeige {map.Name} {kind}");
        foreach (int d in new[] { 3, 4, max, max + 1 })
        {
            var target = site with { X = site.X + d * forward };
            bool valid = d >= 4 && d <= max;
            Require(Battle.CanBombard(post, map, target) == valid &&
                (game.Command(side,[post.Id],target) == null) == valid, $"Grenze {map.Name} {side} {kind} {d}");
        }
    }

    private static void Breach(Scenario map, Side side, Kind type)
    {
        var battle = map.Aligned();
        var board = map.Board;
        if (type==Kind.Heavy) Step(battle,58*Battle.TicksPerSecond);
        var before = battle.Observe(side);
        var (site, trench, outside) = (from t in board.Trenches
            where !board.Ladders.Contains(t) && !map.Bunkers.Contains(t)
            from c in board.Cells()
            where t.Distance(c) == 1 && board.Open(c) && !board.Trenches.Contains(c)
            from b in board.Cells()
            where map.Info(type).Reaches(b,t) && (type!=Kind.Heavy || t.X>=2 && t.Y>=2 && t.X<board.Width-2 && t.Y<board.Height-2) && Battle.PlacementError(before, Kind.Nest, b) == null
            select (b, t, c)).First();
        Require(board.Route(outside, trench) is { Length: 1 }, "Einstieg fehlt");
        Require(board.Route(trench, outside) is { Length: > 1 }, "Leiter umgangen");
        Require(battle.Stage(side, type, site) == null, "Bau fehlgeschlagen");
        Step(battle, type.Info().BuildTicks);
        int id = battle.Observe(side).Own.Single(p => p.Kind == type).Id;
        Require(battle.Command(side, [id], trench) == null, "Leerer Graben als Ziel abgelehnt");
        battle.Paused = true;
        battle.Advance();
        Require(battle.Observe(side).Breaches.Count == 0, "Schaden in Pause");
        battle.Paused = false;
        Step(battle,1+Battle.WarningTicks);
        var after = battle.Observe(side);
        Require(after.Breaches.SetEquals([trench]) && after.Ground(trench) > before.Ground(trench),
            "Einsturz fehlt");
        Require(after.Own.Single(p=>p.Id==id).Target==trench, "Dauerfeuer bricht beim ersten Treffer ab");
        Require(board.Route(trench, outside, breaches: after.Breaches) is { Length: 1 }, "Ausstieg fehlt");
        Require(battle.Observe(side.Other()).Breaches.Contains(trench), "Ausstieg einseitig");
        Require(before.Breaches.Count == 0 && map.Create().Observe(side).Breaches.Count == 0,
            "Schaden außerhalb der Partie");
    }

    private static Scenario Course() => new("Graben", "1916", "Testfeld", "Blau", "Gold",
        ".H...............Q.",
        "..A~.............D.",
        "...~...............",
        "...L...............",
        ".A...*.......*...D.",
        ".A...............D.");

    private static void Walk()
    {
        var game = Course().Create();
        Piece Troop() => game.Observe(Side.Blue).Own.Single(p => p.Kind == Kind.Infantry);
        void Order(Cell next) => Require(game.Command(Side.Blue, [Troop().Id], next) == null, "Marsch");
        Order(new(3, 1));
        game.Advance();
        Require(Troop().Cell == new Cell(3, 1), "Sprung fehlt");
        Order(new(4, 1));
        Step(game, 8);
        Require(Troop().Cell == new Cell(3, 3), "Leiter nicht erreicht");
        Step(game, 4);
        Require(Troop().Cell == new Cell(4, 3) && Troop().MoveAt == game.Tick + 5, "Kletterzeit fehlt");
        Step(game, 10);
        Require(Troop().Cell == new Cell(4, 1), "Ziel verfehlt");
    }

    private static void OccupiedTrench()
    {
        var map = new Scenario("Deckung", "1916", "Testfeld", "Blau", "Gold",
            "......L............",
            "..H...~........Q...",
            "......~............",
            "......L............",
            "....*.........*....",
            ".A...............D.",
            ".A...............D.",
            ".A...............D.");
        Cell trench = new(6, 1);
        foreach (var attacker in new[] { Kind.Sniper, Kind.Field })
        {
            var game = map.Create();
            Require(game.Stage(Side.Blue, Kind.Infantry, trench) == null, "Trupp im Graben fehlt");
            Require(game.Stage(Side.Gold, attacker, new(10, 1)) == null, "Angreifer fehlt");
            Step(game,attacker.Info().BuildTicks);
            if (attacker.Artillery())
            {
                var gun = game.Observe(Side.Gold).Own.Single(p=>p.Kind==attacker);
                game.Command(Side.Gold,[gun.Id],trench);
                Step(game,1+Battle.WarningTicks);
            }
            var view = game.Observe(Side.Blue);
            var troop = view.Own.Single(p => p.Cell == trench);
            Require(view.Breaches.Contains(trench) == attacker.Artillery(), "Einsturz beim Treffer");
            int damage = troop.Stats.Health - troop.Health;
            Require(damage == (attacker.Artillery() ? attacker.Info().Power : attacker.Info().Power * 3 / 4),
                "Deckung im intakten oder zerstörten Graben falsch");
        }
    }

    private static void Wire()
    {
        var game = Course().Create();
        Cell site = new(2, 2);
        var side = Side.Blue;
        Require(game.OrderLine(side,Kind.Wire,new(3,3),new(2,3)) != null, "Leiter überbaut");
        Require(game.OrderLine(side,Kind.Wire,site,new(1,2)) == null, "Drahtbau");
        Require(game.Build(side, Kind.Infantry, site) != null, "Doppelbelegung");
        var wire = game.Observe(side).Own.Single(p => p.Kind == Kind.Wire);
        Require(wire.ReadyAt == 8 && game.Observe(side).Supply == Battle.StartingSupply - 20, "Baukosten");
        Step(game, wire.ReadyAt);
        var own = game.Observe(side).Own.Single(p => p.Kind == Kind.Infantry);
        Require(game.Command(side, [own.Id], new Cell(2, 3)) == null, "Umweg");
        for (int t = 0; t < 20; t++)
        {
            game.Advance();
            Require(game.Observe(side).Own.All(p => p.Kind == Kind.Wire || p.Cell != site), "Draht überquert");
        }
        Require(game.Observe(side).Own.Single(p => p.Id == own.Id).Cell == new Cell(2, 3), "Umweg fehlt");
        Require(game.Dismantle(side, wire.Id) == null && game.Stage(side, Kind.Wire, site) == null,
            "Rückbau und Wiederaufbau");

        // The opposing side can approach the occupied square, destroy the barrier and cross.
        var crossing = Course().Create();
        Cell barrier = new(6, 0), beyond = new(5, 0);
        Require(crossing.Stage(side, Kind.Wire, barrier) == null, "Sperre fehlt");
        var enemy = crossing.Observe(Side.Gold).Own.Single(p => p.Kind == Kind.Infantry);
        Require(crossing.Command(enemy.Side, [enemy.Id], barrier) == null, "Sperre als Ziel abgelehnt");
        bool destroyed = false;
        for (int tick = 0; tick < 100; tick++)
        {
            crossing.Advance();
            var position = crossing.Observe(enemy.Side).Own.Single(p => p.Id == enemy.Id).Cell;
            if (crossing.Observe(side).Own.All(p => p.Kind != Kind.Wire))
            {
                destroyed = true;
                break;
            }
            Require(position != barrier, "Draht vor Zerstörung durchquert");
        }
        Require(destroyed && crossing.Command(enemy.Side, [enemy.Id], beyond) == null, "Sperre unzerstörbar");
        // Once it arrives the squad can take cover in the wreck again.
        bool reached = false;
        for (int tick = 0; tick < 20 && !reached; tick++)
        {
            crossing.Advance();
            reached = crossing.Observe(enemy.Side).Own.Single(p => p.Id == enemy.Id).Cell == beyond;
        }
        Require(reached && crossing.Observe(side).Board.Route(barrier,beyond) is { Length: 1 },
            "Weg nach Zerstörung blockiert");
    }
}
