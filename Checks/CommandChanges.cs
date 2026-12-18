using Redoubt;

// Mix ordinary player orders with changes of level and selection. Check
// the invariants immediately after input and after each simulation step.
internal static class CommandChanges
{
    public static void Run(int seeds,TargetEvaluator? model)
    {
        if (seeds < 1) throw new ArgumentOutOfRangeException(nameof(seeds));
        var matches = from map in Somme.Maps.Concat(Somme.TrenchMaps)
                      from side in Enum.GetValues<Side>()
                      from seed in Enumerable.Range(810,seeds)
                      select (map,side,seed);
        var results = matches.AsParallel().WithDegreeOfParallelism(4)
            .Select(m => Play(m.map,m.side,m.seed,model)).ToArray();
        Console.WriteLine($"Wechseltest bestanden · {results.Length} Durchläufe, " +
            $"{results.Sum(r=>r.Inputs)} Eingaben, {results.Sum(r=>r.Steps)} Schritte");
    }

    private static (int Inputs,int Steps) Play(Scenario map,Side side,int seed,TargetEvaluator? model)
    {
        var random = new Random(seed);
        var session = new Session(() => new Battle(map,seed),side,(Difficulty)(seed%3));
        var game = session.Match;
        if (model!=null) game.SetTargetEvaluator(side,model);
        var initial = session.View;
        var spot = map.Board.Cells().First(c=>Battle.PlacementError(initial,Kind.Barracks,c)==null);
        if (game.Build(side,Kind.Barracks,spot) is string failure)
            throw new InvalidOperationException(failure);
        game.SetAutonomy(side,Autonomy.Independent);
        int inputs = 0;
        string? last = null;
        void Require(bool ok,string detail)
        {
            if (!ok) throw new InvalidOperationException(
                $"{map.Name} Gräben={map.TrenchVictory} {side} Startwert {seed} Schritt {game.Tick} · {detail} · {last}");
        }

        while (!game.Finished && game.Tick < 300*Battle.TicksPerSecond)
        {
            var before = session.View;
            var school = before.Own.FirstOrDefault(p=>p.Kind==Kind.Barracks && p.Ready(before.Tick));
            if (school!=null && before.Training.Count==0)
                foreach (var kind in new[] {Kind.Infantry,Kind.Sniper,Kind.Pioneer,Kind.Flame})
                    Require(game.Train(side,school.Id,kind,kind==Kind.Infantry ? 4 : 1)==null,"Ausbildung");
            var troops = before.Own.Where(p=>p.Kind.GroundTroop()).ToArray();
            if (game.Tick%5==1 && troops.Length>0)
            {
                var ids = troops.OrderBy(_=>random.Next()).Take(random.Next(1,5)).Select(p=>p.Id).ToArray();
                int input = random.Next(16);
                int zone = random.Next(map.Zones.Count);
                var level = (Autonomy)random.Next(4);
                var point = new Cell(random.Next(map.Board.Width),random.Next(map.Board.Height));
                // Include blocked cells and forbidden headquarters. Rejections
                // are legal and must leave the existing assignment intact.
                string? result = input switch
                {
                    0 => game.SetAutonomy(side,level),
                    1 => game.SetAutonomy(side,level,ids),
                    2 => game.SetAutonomy(side,null,ids),
                    3 => game.Command(side,ids,point),
                    4 => game.Order(side,ids,OrderKind.Cover),
                    5 => game.Order(side,ids,OrderKind.Hold),
                    6 => game.Order(side,ids,OrderKind.Stop),
                    7 => game.Order(side,ids,OrderKind.Patrol,point:point,end:map.Zones[zone].Cell),
                    8 => game.Order(side,ids,OrderKind.Advance,point:point),
                    9 => game.Order(side,ids,OrderKind.Retreat),
                    10 => game.Release(side,ids).ToString(),
                    11 => game.Order(side,ids,OrderKind.Attack),
                    12 => game.Command(side,ids,map.Base(side.Other())),
                    13 => game.SetAutonomy(side,Autonomy.Independent),
                    14 => game.Order(side,ids,OrderKind.Ambush,point:
                        map.Board.Cells().Where(c=>map.Crater(c) || before.StandingHouse(c)).MinBy(c=>c.Distance(point))),
                    _ => game.Order(side,ids,OrderKind.Capture,zone)
                };
                last = $"Eingabe {input} [{string.Join(',',ids)}] {result}";
                inputs++;
                if (input is 3 or 12 && result!=null)
                    Require(session.View.Own.SequenceEqual(before.Own),"Abgelehnter Befehl ändert Trupps");
            }
            var ordered = session.View;
            session.Step();
            var view = session.View;
            Require(view.Tick==ordered.Tick+1,"Simulationsschritt");
            Require(view.Contacts.All(p=>p.Target==null && p.Override==null && p.Duty==null &&
                !p.Halted && p.Response==null && p.Rally==null),"Private Kontaktdaten");
            Require(view.Own.All(p=>p.Kind.GroundTroop() || p.Kind is Kind.Barracks or Kind.HQ),"Unbestellter Bau");
            if (map.TrenchVictory)
            {
                Require(view.Own.Concat(view.Contacts).Count(p=>p.Kind==Kind.HQ && p.Health==p.Stats.Health)==2,"HQ");
                int Gain(Side owner) => view.Tick%Battle.TicksPerSecond==0 ? view.Control.Count(c=>c==owner) : 0;
                Require(view.Score-ordered.Score==Gain(side) && view.RivalScore-ordered.RivalScore==Gain(side.Other()),
                    "Wertung");
            }
            Require(TrafficChecks.SeparateStops(view.Own,view.Tick),"Kollision");
            foreach (var unit in view.Own.Where(p=>p.Kind.GroundTroop()))
            {
                var prior = ordered.Own.FirstOrDefault(p=>p.Id==unit.Id);
                if (prior?.Halted==true || prior?.Assignment?.Kind==OrderKind.Hold && prior.Directed)
                    Require(unit.CanRelease && (unit.Cell==prior.Cell || prior.Passage?.Steps[0]==unit.Cell) && unit.Duty==null,"S oder V übergangen");
                if (prior?.Assignment?.Kind==OrderKind.Patrol)
                    Require(unit.Assignment?.Kind==OrderKind.Patrol,"Patrouille beendet");
                if (unit.Directed)
                    Require(unit.Duty==null && unit.Response==null,"Konkurrierende Aufgaben");
                if (unit.Concealed)
                    Require(unit.Target==null && (unit.Garrisoned || map.Crater(unit.Cell)) &&
                        game.Observe(side.Other()).Contacts.All(p=>p.Id!=unit.Id),"Tarnung oder Versteck");
                if (view.Level(unit)==Autonomy.Manual)
                    Require(unit.Response==null && unit.Automatic is not { AfterRetreat:false },"Manuelle Bewegung");
                if (unit.Duty!=null)
                    Require(view.Level(unit)==Autonomy.Independent && unit.Duty.Kind!=DutyKind.Headquarters,
                        "Unzulässige Delegation");
            }
        }
        return (inputs,game.Tick);
    }
}
