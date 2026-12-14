using Redoubt;

internal static class Scenarios
{
    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new Exception(message);
    }

    private static void Advance(Battle match, int ticks)
    {
        for (int i = 0; i < ticks; i++)
            match.Advance();
    }

    public static void Check()
    {
        foreach (var map in Somme.Maps)
        {
            foreach (var start in map.Starts)
            foreach (var zone in map.Zones)
                Require(map.Board.Route(start.Cell, zone.Cell) != null, $"Zone in {map.Name} unerreichbar");

            foreach (var side in Enum.GetValues<Side>())
            {
                Rules(map, side);
                foreach (var other in new[] { Difficulty.Leicht, Difficulty.Normal })
                {
                    var game = new Session(map.Create, side, other);
                    while (!game.Match.Finished && game.Match.Tick < 3600)
                    {
                        BattlePlanner.Play(game.Match, side, Difficulty.Schwer);
                        game.Step();
                    }
                    Require(game.View.Finished, $"KI-Stillstand {map.Name} {side} gegen {other}");
                    Console.WriteLine($"KI {map.Name} {side} Schwer gegen {other} {game.View.Outcome} {game.View.Tick}");
                }
                foreach (var level in Enum.GetValues<Difficulty>())
                {
                    var first = Run(map, side, level);
                    Require(first == Run(map, side, level), "Abweichung bei identischen Aufträgen");
                    Console.WriteLine($"{map.Name} {side} {level}: {first}");
                }
            }
        }
        try
        {
            _ = new Scenario("", "", "", "", "");
            throw new Exception("Leeres Szenario akzeptiert");
        }
        catch (ArgumentException) { }
    }

    private static void Rules(Scenario map, Side side)
    {
        var session = new Session(map.Create, side, Difficulty.Normal);
        var game = session.Match;
        BattleView View() => game.Observe(side);
        var start = View();
        Require(start.Own.Select(p => p.Kind).Order().SequenceEqual(
            new[] { Kind.Infantry, Kind.Sniper, Kind.Flame, Kind.HQ }), "Startaufstellung");
        var troops = start.Own.Where(p => p.Kind.Mobile()).ToArray();
        var hidden = game.Observe(side.Other()).Own.First(p => p.Kind.GroundTroop());
        Require(start.Contacts.All(p => p.Kind == Kind.HQ), "Sichtgrenzen am Start");
        var unseen = map.Create();
        var aiBefore = unseen.Observe(side);
        var rival = unseen.Observe(side.Other());
        var hiddenSite = map.Board.Cells().First(c => !aiBefore.Visible(c) && Battle.PlacementError(rival, Kind.Nest, c) == null);
        Require(unseen.Build(side.Other(), Kind.Nest, hiddenSite) == null, "Verdeckter Bau fehlt");
        var aiAfter = unseen.Observe(side);
        Require(aiBefore.Contacts.SequenceEqual(aiAfter.Contacts) &&
            BattlePlanner.Orders(aiBefore, Difficulty.Schwer).SequenceEqual(BattlePlanner.Orders(aiAfter, Difficulty.Schwer)) &&
            BattlePlanner.Purchase(aiBefore, Difficulty.Schwer) == BattlePlanner.Purchase(aiAfter, Difficulty.Schwer),
            "Verdeckter Bau beeinflusst KI");
        Require(Kind.Heavy.Info().Cost==630 && Kind.Heavy.Info().Cooldown==30*Battle.TicksPerSecond,
            "Preis und Intervall der schweren Artillerie");
        Advance(unseen,58*Battle.TicksPerSecond);
        var funded = unseen.Observe(side);
        var expensive = map.Board.Cells().First(c => Battle.PlacementError(funded, Kind.Heavy, c) == null);
        Require(unseen.Build(side, Kind.Heavy, expensive) == null, "Artillerie fehlt");
        int left = unseen.Observe(side).Supply;
        Require(left==0 && unseen.Build(side, Kind.Heavy, expensive) == "Zu wenig Nachschub" &&
            unseen.Observe(side).Supply == left, "Kostenprüfung");
        int id = unseen.Observe(side).Own.Single(p => p.Kind == Kind.Heavy).Id;
        Require(unseen.Dismantle(side, id) == null &&
            unseen.Observe(side).Supply == left + Kind.Heavy.Info().Cost / 2, "Erstattung bei Bauabbruch");
        session.Select([troops[0].Id], false);
        session.Select([troops[1].Id, hidden.Id], true);
        var zone = map.Zones.MinBy(z => z.Cell.Distance(troops[0].Cell))!.Cell;
        session.Command(zone);
        Require(session.Selection.Count == 2 && View().Own.Count(p => p.Target == zone) == 2, "Mehrfachauswahl");
        Require(game.Command(side, [troops[0].Id, hidden.Id], null) != null &&
            session.Command(new Cell(-1, 0)) == "Außerhalb der Karte" &&
            View().Own.Count(p => p.Target == zone) == 2, "Ungültiger Gruppenauftrag verändert Ziele");
        session.Command(null);
        Require(View().Own.All(p => p.Target == null), "Halt");
        game.Paused = true;
        session.Step();
        Require(View().Tick == 0 && game.Build(side, Kind.Infantry, new(0, 0)) != null, "Pause");
        game.Paused = false;
        Advance(game, 400);
        Require(!game.Finished && View().Tick == 400 && View().Supply == Battle.StartingSupply + 100 * Battle.BaseIncome,
            "Zeitlimit oder falscher Grundnachschub");
        Require(game.Build(side, Kind.Infantry, map.Base(side)) != null &&
            game.Build(side, Kind.Infantry, map.Base(side.Other())) != null &&
            game.Build(side, Kind.HQ, zone) != null && game.Build(side, Kind.Biplane, map.Base(side)) != null,
            "Ungültiger Bau angenommen");

        var unit = troops.MinBy(p => p.Cell.Distance(zone))!;
        var forward = map.Board.Cells().First(c => c.Within(zone, 2) && map.Board.Open(c) &&
            map.Terrain(c) == '.' && !start.InTerritory(c));
        Require(game.Build(side, Kind.Nest, forward) != null, "Vorzeitig in neutraler Zone gebaut");
        game.Command(side, [unit.Id], zone);
        Advance(game, 220);
        Require(View().Control.Contains(side) && View().Income == Battle.BaseIncome + Battle.ZoneIncome &&
            game.Build(side, Kind.Nest, forward) == null, "Zonenbesitz, Nachschub oder Vorposten");
        session.Restart();
        Require(session.View.Tick == 0 && session.View.Supply == Battle.StartingSupply && session.Selection.Count == 0 &&
            session.View.Own.SequenceEqual(start.Own), "Neustart");

        foreach (var kind in Roster.Menu.Where(k => k != Kind.Biplane && !k.Trained()))
        {
            game = map.Create();
            if (kind==Kind.Heavy) Advance(game,58*Battle.TicksPerSecond);
            var before = View();
            Cell site = map.Board.Cells().First(c => Battle.PlacementError(before, kind, c) == null);
            Require(game.Build(side, kind, site) == null && game.Build(side, kind, site) != null &&
                View().Supply == before.Supply - kind.Info().Cost, $"Baukosten / doppelt belegt {kind}");
            var build = View().Own.Single(p => p.Cell == site);
            Require(game.Command(side, [build.Id], zone) != null, "Baustelle aktiv");
            Advance(game, kind.Info().BuildTicks - 1);
            Require(!build.Ready(game.Tick), "Bauzeit zu kurz");
            game.Advance();
            Require(build.Ready(game.Tick), "Bauzeit zu lang");
            if (kind != Kind.Airfield)
            {
                Require(game.Dismantle(side.Other(), build.Id) != null &&
                    (game.Dismantle(side, build.Id) != null) == kind.Mobile(), "Rückbau");
                continue;
            }
            Require(game.Build(side, Kind.Biplane, site) == null && game.Build(side, Kind.Biplane, site) != null,
                "Flugplatz belegt");
            Advance(game, Kind.Biplane.Info().BuildTicks);
            var plane = View().Own.Single(p => p.Kind == Kind.Biplane);
            Require(plane.Flight?.Phase == FlightPhase.Takeoff && plane.Target != null, "Startlauf fehlt");
            Advance(game, 8);
            Require(View().Own.Single(p => p.Id == plane.Id).Cell != site, "Doppeldecker startet nicht");
        }
    }

    private static string Run(Scenario map, Side side, Difficulty level)
    {
        var game = new Session(map.Create, side, level);
        var view = game.View;
        foreach (var p in view.Own.Where(p => p.Kind.GroundTroop()))
            game.Match.Command(side, [p.Id], map.Zones[p.Id % 2].Cell);
        int maxForces = 0;
        var goals = new Dictionary<int, Queue<Cell>>();
        while (!game.Match.Finished && game.Match.Tick < 2400)
        {
            game.Step();
            var ai = game.Match.Observe(side.Other());
            maxForces = Math.Max(maxForces, ai.Own.Length);
            foreach (var p in ai.Own.Where(p => p.Kind.GroundTroop()))
            {
                if (!goals.TryGetValue(p.Id, out var history))
                    goals[p.Id] = history = new Queue<Cell>();
                if (p.Target == null || p.Cell == p.Target)
                    history.Clear();
                else if (history.Count == 0 || p.Target != history.Last())
                {
                    history.Enqueue(p.Target.Value);
                    Require(history.Count < 6, $"Wiederholter Zielwechsel {map.Name} {p}");
                }
            }
        }
        var end = game.View;
        Require(end.Finished && end.Outcome == "Niederlage" && maxForces > 4,
            $"Keine Entscheidung oder keine Verstärkung {map.Name} {side} {level}");
        game.Step();
        Require(end.Tick == game.View.Tick && game.Match.Build(side, Kind.Infantry, new(0, 0)) != null, "Spielende");
        return $"{end.Outcome}, Schritt {end.Tick}, maximal {maxForces} KI-Einheiten und Bauten";
    }
}
