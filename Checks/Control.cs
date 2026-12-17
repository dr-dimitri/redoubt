using Redoubt;

internal static class ControlChecks
{
    private static void Check(bool value, string error)
    {
        if (!value) throw new InvalidOperationException("Grabenherrschaft · " + error);
    }

    private static void Step(Battle game, int steps)
    {
        for (int i = 0; i < steps; i++) game.Advance();
    }

    private static int Place(Battle game, Side side, Cell site, Kind kind = Kind.Infantry)
    {
        game.Add(side, kind, site, 0);
        int id = game.Observe(side).Own.Single(p => p.Cell == site).Id;
        if (kind.GroundTroop()) game.Order(side,[id],OrderKind.Hold);
        return id;
    }

    public static void Check()
    {
        foreach (var map in Somme.TrenchMaps)
        {
            var original = Somme.Maps.Single(m => m.Name == map.Name);
            Check(map.TrenchVictory && map.Zones.Count == 3 && !original.TrenchVictory &&
                original.Zones.Count == 2 && original.Board.Trenches.Count + 21 == map.Board.Trenches.Count,
                "Szenarien vermischt");
            Check(original.Bunkers.SetEquals(map.Bunkers) &&
                map.Info(Kind.Field).Range == original.Info(Kind.Field).Range, "Heimatgraben verändert");
            Check(map.Info(Kind.HQ).Hint.Contains("Unzerstörbar") && original.Info(Kind.HQ)==Kind.HQ.Info(),
                "Unpassender HQ-Hinweis zur Siegbedingung");
            foreach (var zone in map.Zones)
            {
                Check(zone.Section.Length == 7 && zone.Section.Count(map.Board.Ladders.Contains) == 3 &&
                    zone.Section.All(c => map.Board.Trenches.Contains(c) &&
                        !Battle.EnemyTrench(map, Side.Gold, c) && !Battle.EnemyTrench(map, Side.Blue, c)),
                    "Zielgraben oder Ausstieg fehlt");
                foreach (var ladder in zone.Section.Where(map.Board.Ladders.Contains))
                foreach (int side in new[] { -1, 1 })
                {
                    var bank = ladder with { X = ladder.X + side };
                    Check(!map.Board.Trenches.Contains(bank) &&
                        map.Board.Route(ladder,bank) is { Length:1 } &&
                        map.Board.Route(bank,ladder) is { Length:1 },
                        $"{map.Name} · Zugang bei {ladder} nach {bank} versperrt");
                }
                foreach (var start in map.Starts)
                    Check(map.Board.Route(start.Cell,zone.Cell)!=null && map.Board.Route(zone.Cell,start.Cell)!=null,
                        $"{map.Name} · Hin- oder Rückweg {start.Cell} / {zone.Cell}");
            }
            foreach (var side in Enum.GetValues<Side>())
            {
                Takeover(map,side);
                Protection(map,side);
                Orders(map,side);
                OppositeEnds(map,side);
                Race(map,side);
            }
            var draw = map.Create();
            Place(draw, Side.Blue, map.Zones[0].Section[0]);
            Place(draw, Side.Gold, map.Zones[2].Section[^1]);
            Step(draw, Battle.CaptureTicks + (Battle.VictoryScore - 1) * Battle.TicksPerSecond);
            Check(draw.Finished && draw.Observe(Side.Blue).Outcome == "Unentschieden", "Gleichstand");
            var sweep = map.Create();
            foreach (var zone in map.Zones)
                Place(sweep,Side.Blue,zone.Cell);
            Step(sweep,Battle.CaptureTicks+4*Battle.TicksPerSecond);
            var lead = sweep.Observe(Side.Blue);
            Check(lead.Score==15 && lead.RivalScore==0 && lead.Income==Battle.BaseIncome+3*Battle.ZoneIncome &&
                lead.AmmunitionDelivery==11 && sweep.Observe(Side.Gold).AmmunitionDelivery==8,
                "Wertung pro gehaltenem Abschnitt");
            Step(sweep,Battle.TicksPerSecond);
            Check(lead.Points.SequenceEqual([5,5,5]) && sweep.Observe(Side.Gold).RivalPoints.SequenceEqual([6,6,6]),
                "Punkte der einzelnen Abschnitte oder unveränderliche Auswertung");
        }
        Console.WriteLine("Drei Gräben, Zehn-Sekunden-Regel, Besitzwechsel, HQ-Schutz und Punktsieg bestanden.");
    }

    private static void Race(Scenario map,Side side)
    {
        var view = map.Create().Observe(side);
        var middle = map.Zones[1].Cell;
        var start = Board.Cardinal(middle).First(c=>map.Board.Open(c) && !map.ObjectiveTrench(c));
        var squad = view.Own.Single(p=>p.Kind==Kind.Infantry) with { Cell=start };
        // A is being challenged. One free squad stands near enemy-held B.
        // With the lead protect A, when behind turn B, and with an imminent
        // loss of A give the rescue priority even when behind.
        int Choice(int score,int theirs,int challenge)
        {
            var snapshot = view with
            {
                Own=[squad], Control=[side,side.Other(),null],
                Captures=[new(side.Other(),challenge,false),default,default],
                Points=[score,0,0], RivalPoints=[0,theirs,0]
            };
            var assignment = new Strategy(snapshot,Difficulty.Schwer,false).Plan().Single();
            Check(assignment.Duty.Kind==DutyKind.Zone,"Falscher Zieltyp im Punktespiel");
            return assignment.Duty.Zone;
        }
        Check(Choice(260,180,2)==0 && Choice(180,260,2)==1 && Choice(180,260,39)==0,
            $"Punkterennen oder Besitzwechsel ignoriert {map.Name} {side}");
    }

    private static void OppositeEnds(Scenario map,Side side)
    {
        var game = map.Create();
        var zone = map.Zones[0];
        int id = Place(game,side,zone.Section[0]);
        Place(game,side.Other(),zone.Section[^1],Kind.Pioneer);
        game.SetAutonomy(side,Autonomy.Independent,[id]);
        game.Order(side,[id],OrderKind.Capture,0);
        for (int i=0; i<160 && game.Observe(side).Control[0]!=side; i++)
        {
            var troop = game.Observe(side).Own.Single(p=>p.Id==id);
            Check(zone.Contains(troop.Cell) && troop.Assignment?.Kind==OrderKind.Capture && troop.Duty==null,
                "Auftrag im umkämpften Abschnitt verloren");
            game.Advance();
        }
        Step(game,Battle.TicksPerSecond);
        Check(game.Observe(side).Control[0]==side &&
            game.Observe(side).Own.Single(p=>p.Id==id).Duty?.Kind==DutyKind.Zone,
            "Kein Abschluss zwischen gegenüberliegenden Grabenenden");
    }

    private static void Takeover(Scenario map, Side side)
    {
        var match = new Session(map.Create,side,Difficulty.Normal);
        var game = match.Match;
        var zone = map.Zones[0];
        var rival = side.Other();
        BattleView View() => game.Observe(side);
        var exit = Board.Cardinal(zone.Section[0]).First(c=>map.Board.Open(c) && !zone.Contains(c));
        var opponent = Place(game,rival,exit);
        Step(game,45);
        Check(View().Control[0]==null && View().Score==0, "Grabenrand gewertet");
        int id = Place(game,side,zone.Section[^1]);
        Step(game,Battle.CaptureTicks-1);
        var previous = View();
        Check(previous.Captures[0].Ticks==39 && previous.Control[0]==null,"Vorzeitige Eroberung");
        game.Paused = true;
        Step(game,20);
        Check(View().Tick==previous.Tick && View().Captures[0].Ticks==39,"Einnahme in Pause");
        game.Paused = false;
        Check(game.Command(rival,[opponent],zone.Section[0])==null,"Eingang gesperrt");
        game.Advance();
        Check(View().Captures[0].Contested && View().Control[0]==null &&
            previous.Captures[0].Ticks==39,"Gemeinsame Präsenz oder veränderliche Sicht");
        Check(game.Command(rival,[opponent],exit)==null,"Ausgang gesperrt");
        Step(game,5);
        int missing = Battle.CaptureTicks - View().Captures[0].Ticks;
        Step(game,missing-1);
        Check(View().Control[0]==null && View().Captures[0].Ticks==39,"Fortsetzung statt Neubeginn");
        game.Advance();
        Check(View().Control[0]==side && View().Income==Battle.BaseIncome+Battle.ZoneIncome &&
            View().InTerritory(zone.Cell), "Besitz, Nachschub oder Baugebiet");
        int first = View().Score;
        var away = Board.Cardinal(zone.Section[^1]).First(c=>map.Board.Open(c) && !zone.Contains(c));
        game.Command(side,[id],away);
        Step(game,20);
        Check(View().Own.Single(p=>p.Id==id).Cell == away && View().Control[0]==side &&
            View().Score==first+5,"Verlassener Graben");
        game.Command(rival,[opponent],zone.Section[0]);
        Step(game,39);
        Check(View().Control[0]==side && View().AmmunitionDelivery==9 && View().Captures[0].Claimant==rival &&
            View().Captures[0].Ticks==39,"Rückeroberung");
        game.Advance();
        Check(View().Control[0]==rival && View().AmmunitionDelivery==8 && !View().InTerritory(zone.Cell) &&
            View().Income==Battle.BaseIncome,"Rückeroberung ohne Übergang");
        Step(game,1300);
        var end = View();
        Check(end.Finished && end.RivalScore==Battle.VictoryScore && end.Outcome=="Niederlage" &&
            game.Observe(rival).Outcome=="Sieg", "Wertung");
        game.Advance();
        Check(View().Tick==end.Tick && View().RivalScore==end.RivalScore,"Nachwertung");
        match.Restart();
        Check(match.View.Score==0 && match.View.RivalScore==0 && match.View.Control.All(s=>s==null) &&
            match.View.Captures.All(c=>c==default),"Neustart");
    }

    private static void Protection(Scenario map,Side side)
    {
        var game = map.Create();
        var home = map.Base(side);
        var other = side.Other();
        var area = map.Headquarters(side);
        var nearby = Board.Cardinal(home).First(c=>map.Board.Open(c) && !area.Contains(c));
        int unit = Place(game,other,nearby);
        var post = map.Board.Cells().First(c=>c.Distance(home)==6 && map.Board.Open(c) &&
            !map.Starts.Any(s=>s.Cell==c));
        int gun = Place(game,other,post,Kind.Field);
        var rivalView = game.Observe(other);
        foreach (var tile in area.Cells())
        {
            Check(game.Command(other,[unit],tile)!=null && game.Command(other,[gun],tile)!=null &&
                game.Order(other,[gun],OrderKind.Barrage,point:tile)!=null, "Geschütztes HQ als Ziel");
            Check(Battle.PointError(rivalView,tile)!=null && Battle.PatrolPath(rivalView,nearby,tile)==null,
                "Marsch zu einem geschützten Hauptquartier");
        }
        game.Order(other,[unit],OrderKind.Advance,point:home);
        Check(game.Observe(other).Own.Single(p=>p.Id==unit).CanRelease,
            "Ungültiger Marsch hat die Stellung aufgehoben");
        var splash = Board.Cardinal(home).First(c=>c!=nearby && !area.Contains(c));
        Check(game.Command(other,[gun],splash)==null,"Benachbartes Feld");
        Step(game,16);
        Check(game.Observe(side).Own.Single(p=>p.Kind==Kind.HQ).Health==Kind.HQ.Info().Health &&
            !game.Finished,"HQ beschädigt");
    }

    private static void Orders(Scenario map, Side side)
    {
        for (int i=0; i<map.Zones.Count; i++)
        {
            var game = map.Create();
            var group = game.Observe(side).Own.Where(p=>p.Kind.GroundTroop()).Select(p=>p.Id).ToArray();
            game.Order(side,group,OrderKind.Capture,i);
            var moving = game.Observe(side).Own.Where(p=>group.Contains(p.Id)).ToArray();
            Check(moving.All(p=>p.Target is Cell goal && map.Zones[i].Contains(goal)) &&
                moving.Select(p=>p.Target).Distinct().Count()==group.Length,"Getrennte Zielplätze");
            Step(game,330);
            var end = game.Observe(side);
            Check(end.Control[i]==side && end.Own.Where(p=>group.Contains(p.Id)).All(p=>
                map.Zones[i].Contains(p.Cell) && p.Assignment?.Kind==OrderKind.Hold),
                $"Befehl {map.Name} {side} {i}");
        }
    }
}
