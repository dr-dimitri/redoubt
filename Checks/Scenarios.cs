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

    public static void Check(TextWriter log)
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
                    for (int step=0; !game.Match.Finished && step<3600; step++)
                    {
                        BattlePlanner.Play(game.Match, side, Difficulty.Schwer);
                        game.Step();
                        Require(game.Match.Tick==step+1,"Simulationsschritt im KI-Duell fehlt");
                    }
                    var end = game.View;
                    Require(end.Finished, $"KI-Stillstand {map.Name} {side} gegen {other}");
                    log.WriteLine($"KI {map.Name} {side} Schwer gegen {other} {end.Outcome} {end.Tick}");
                }
                foreach (var level in Enum.GetValues<Difficulty>())
                {
                    var first = Run(map, side, level);
                    Require(first == Run(map, side, level), $"Wiederholung weicht ab · {map.Name} {side} {level}");
                    log.WriteLine($"{map.Name} {side} {level}: {first}");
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

    private static void CheckObservers(BattleView start)
    {
        var mask = new bool[start.Board.Width*start.Board.Height];
        void CheckMask(BattleView view)
        {
            view.FillVisibility(mask);
            foreach (var cell in view.Board.Cells())
                Require(mask[cell.Y*view.Board.Width+cell.X]==view.Visible(cell), "Sichtmaske weicht von der Spielsituation ab");
        }
        CheckMask(start);
        CheckMask(start with { Own = [] });
        var unit = start.Own.First(p => p.Kind.GroundTroop());
        CheckMask(start with { Own = [unit with { Cell = new(1,1), Opposite = new(0,0) }] });
        var area = start with { Own = [unit], Tick = 1 };
        var later = area with { Tick = 2, Supply = area.Supply + 1 };
        Require(later.SameObservers(area), "Unveränderte Sicht neu aufgebaut");
        Require(!area.SameObservers(start) && !area.SameObservers(area with { Side = area.Side.Other() }),
            "Andere Seite oder Truppzahl übernommen");
        void Change(Piece before, Piece after)
        {
            var old = area with { Own = [before] };
            var current = later with { Own = [after] };
            CheckMask(old);
            CheckMask(current);
            Require(!current.SameObservers(old) && !old.SameObservers(current), "Veraltete Sicht übernommen");
        }
        var next = unit.Cell with { X = unit.Cell.X + 1 };
        Change(unit, unit with { Cell = next });
        Change(unit, unit with { Opposite = next });
        Change(unit, unit with { Stats = unit.Stats with { Sight = unit.Stats.Sight + 1 } });
        var building = unit with { ReadyAt = 2 };
        Change(building, building);
        var shelter = unit with { Response = new(null, 5, true, Visit: new(unit.Cell, [unit.Cell], 2)) };
        Change(shelter, shelter);
        var flight = new Flight(FlightPhase.Parked, default, 0);
        Change(unit with { Flight = flight }, unit with { Flight = flight with { Phase = FlightPhase.Climb } });
    }

    private static void Rules(Scenario map, Side side)
    {
        var session = new Session(map.Create, side, Difficulty.Normal);
        var game = session.Match;
        BattleView View() => game.Observe(side);
        var start = View();
        CheckObservers(start);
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
        var factory = map.Board.Cells().First(c => Battle.PlacementError(aiBefore,Kind.Factory,c)==null);
        Require(unseen.Build(side,Kind.Factory,factory)==null,"Fabrik fehlt");
        Advance(unseen,94*Battle.TicksPerSecond);
        Require(unseen.Build(side,Kind.Heavy,factory)==null,"Artillerie fehlt");
        var funded = unseen.Observe(side);
        int id = funded.Own.Single(p=>p.Kind==Kind.Factory).Id;
        Require(funded.Supply==0 && funded.Training[id].Current==Kind.Heavy &&
            unseen.CancelTraining(side,id,0,true) && unseen.Observe(side).Supply==Kind.Heavy.Info().Cost/2,
            "Kosten und Erstattung bei Abbruch");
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

        foreach (var kind in Roster.Construction.Where(k=>!k.Barrier()))
        {
            game = map.Create();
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
            Require(plane.Flight?.Phase == FlightPhase.Taxi && plane.Target==null, "Hangarausfahrt fehlt");
            Advance(game,12);
            Require(game.Command(side,[plane.Id],zone)==null,"Startbefehl");
            Advance(game,8);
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
        for (int step=0; !game.Match.Finished && step<2400; step++)
        {
            game.Step();
            Require(game.Match.Tick==step+1,"Simulationsschritt im Gefecht fehlt");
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
