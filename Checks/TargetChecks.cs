using System.Collections.Immutable;
using System.Text.Json;
using Redoubt;

internal static class TargetChecks
{
    private static void Check(bool ok,string message)
    {
        if (!ok) throw new InvalidOperationException("Zielwahl · "+message);
    }

    private static ImmutableArray<float> Fastest(TargetChoice choice) =>
        [..choice.Options.Select(o=>o.Zone<0 ? float.MinValue : -o.TravelTicks)];

    private static bool Same(Piece[] a,Piece[] b)
    {
        if (a.Length!=b.Length) return false;
        // Orders and shelter visits both contain immutable paths. Compare
        // their cells even when two identical runs use different arrays.
        foreach (var (x,y) in a.Zip(b))
        {
            if (x==y) continue;
            if (x with { Assignment=y.Assignment, Response=y.Response }!=y ||
                JsonSerializer.Serialize(x.Response)!=JsonSerializer.Serialize(y.Response) ||
                JsonSerializer.Serialize<object?>(x.Assignment)!=JsonSerializer.Serialize<object?>(y.Assignment))
                return false;
        }
        return true;
    }

    internal static string Snapshot(BattleView view,bool delegated=true,TargetEvaluator? model=null)
    {
        var seen=new List<TargetChoice>();
        var plan=new Strategy(view,Difficulty.Schwer,delegated,c=>{ seen.Add(c); return (model ?? Fastest)(c); }).Plan();
        Check(seen.Count>0,"Keine freie Wahl");
        return JsonSerializer.Serialize(new { seen,plan });
    }

    public static void Run()
    {
        RouteReuse();
        HistoryChecks();
        var field=new Scenario("Wege","1916","Prüffeld","Blau","Gold",
            "HAAA..T......DDDQ",
            "......T..........",
            "......T..........",
            "....*.T.....*....",
            "......T..........",
            "......T..........",
            "......T..........",
            ".................");
        foreach (var side in Enum.GetValues<Side>())
        {
            Reinforcements(field,side);
            TrenchOrders(side);
        }
        foreach (var side in Enum.GetValues<Side>())
        foreach (int seed in new[]{1916,1917})
        {
            var game=new Battle(field,seed,false,[new(side,new(8,3),Kind.Infantry)]);
            game.SetAutonomy(side,Autonomy.Independent);
            var view=game.Observe(side);
            var before=Snapshot(view);
            var seen=new List<TargetChoice>();
            game.SetTargetEvaluator(side,c=>{ seen.Add(c); return Fastest(c); });
            game.Advance();
            var choice=seen.Single();
            var options=choice.Options;
            Check(choice.Delegated && options.Length==3 && options[0].TravelTicks>options[1].TravelTicks &&
                options[^1].Zone==-1 && options.All(o=>o.Input.Length==TargetChoice.Features.Length) &&
                game.Observe(side).Own.Single().Duty?.Zone==1,"Umweg trotz gleicher Entfernung");
            Check(choice.Select([1,1,1])==0 && choice.Select([])==-1 && choice.Select([1,float.NaN,0])==-1 &&
                before==Snapshot(view),"Gleichstand, ungültige Zahlen oder veränderte Ansicht");
            var active=game.Observe(side);
            Check(new Strategy(active,Difficulty.Schwer,true,c=>[float.NaN]).Plan().Count==0,
                "Ungültiger Vorschlag löscht Auftrag");
            var orders=new Strategy(active,Difficulty.Schwer,true,c=>
            {
                Check(c.Options.Any(o=>o.Input[TargetChoice.Features.IndexOf("keep")]==1),"Auftrag fehlt");
                return [..c.Options.Select(o=>o.Zone<0 ? 1f : 0f)];
            }).Plan();
            Check(orders.Count==0,"Abwarten löscht Auftrag");

            var match=new Battle(Somme.TrenchMaps[0],seed);
            var original=match.Observe(side);
            var other=match.Observe(side.Other()).Own.First(p=>p.Kind.GroundTroop());
            match.Order(side.Other(),[other.Id],OrderKind.Stop);
            Check(Snapshot(original,false)==Snapshot(match.Observe(side),false),"Geheimer Auftrag beeinflusst Bewertung");
            var observed=new List<TargetChoice>();
            match.SetTargetEvaluator(side,c=>{ observed.Add(c); return Fastest(c); });
            BattlePlanner.Play(match,side,Difficulty.Normal);
            Check(observed.Count==3 && observed.All(c=>!c.Delegated && c.Difficulty==Difficulty.Normal) &&
                observed.Skip(1).Any(c=>c.Options.Any(o=>o.Input[TargetChoice.Features.IndexOf("assigned")]>0)),
                "Gegnerprofil oder Reservierung fehlt");
            var stale=field.Drill(side);
            stale.SetAutonomy(side,Autonomy.Independent);
            int? stopped=null;
            stale.SetTargetEvaluator(side,c=>
            {
                if (stopped==null)
                {
                    stopped=c.Unit;
                    stale.Order(side,[c.Unit],OrderKind.Stop);
                }
                return Fastest(c);
            });
            stale.Advance();
            Check(stale.Observe(side).Own.Single(p=>p.Id==stopped) is { Halted:true, Duty:null },
                "Überholte Antwort überschreibt Halt");

            // Recording and re-selecting the classical choice must never
            // change an order, a rule-based duty or combat randomness.
            foreach (var map in new[]{Somme.TrenchMaps[1],Somme.Beaumont})
            {
                var a=new Battle(map,seed);
                var b=new Battle(map,seed);
                int count=0;
                b.RecordTarget=(c,i)=>{ Check(i==c.Reference,"Referenz"); count++; };
                b.SetTargetEvaluator(side,c=>[..c.Options.Select((_,i)=>i==c.Reference ? 1f : 0f)]);
                while (!a.Finished && a.Tick<7200)
                {
                    foreach (var m in new[]{a,b})
                    {
                        BattlePlanner.Play(m,side,Difficulty.Normal);
                        BattlePlanner.Play(m,side.Other(),Difficulty.Schwer);
                        m.Advance();
                    }
                    var x=a.Observe(side);
                    var y=b.Observe(side);
                    Check(Same(x.Own,y.Own) && Same(x.Contacts,y.Contacts) && x.Score==y.Score &&
                        x.RivalScore==y.RivalScore && x.Outcome==y.Outcome,
                        $"Verlauf mit Protokoll {side} {map.Name} {seed} {x.Tick}");
                }
                Check(count>0 && a.Finished,"Abschluss mit Protokoll");
            }
        }
        Console.WriteLine("Zielwahl, Umweg, Sicht, Befehlsvorrang und klassische Verläufe bestanden.");
    }

    private static void Reinforcements(Scenario field,Side side)
    {
        var first=new Piece(8,side,Kind.Infantry,new(8,3),100);
        var second=first with { Id=9, Cell=field.Base(side) };
        var view=field.Create().Observe(side) with
        {
            Own=[first,second], Contacts=[], Control=[side.Other(),side],
            DefaultAutonomy=Autonomy.Independent
        };
        // The distances to the two centres are equal, but A requires a detour.
        // The computer may use B for a reinforcement, never for its sole squad.
        static int Zone(BattleView state,bool delegated=false) =>
            new Strategy(state,Difficulty.Normal,delegated).Plan().Single(o=>o.Id==8).Duty.Zone;
        Check(Zone(view)==1 && Zone(view with { Own=[first] })==0 && Zone(view,true)==0,
            $"Wegzeit, einzelner Trupp oder eigene HQ-Aufträge {side}");
        var blocked=view with { Board=new Board(field.Board.Width,field.Board.Height,field.Zones[1].Sites()) };
        Check(Zone(blocked)==0,$"Gesperrte eigene Zone {side}");
        var plan=new Strategy(view,Difficulty.Normal,false).Plan();
        Check(plan.Select(o=>o.Goal).Distinct().Count()==2,$"Doppelte Reservierung {side}");

        TargetChoice? seen=null;
        var replay=new Strategy(view,Difficulty.Normal,false,c=>
        {
            if (c.Unit==first.Id) seen=c;
            return RuleComparison.Previous(c);
        }).Plan();
        Check(seen is { RankedZone:0 } && seen.Options[seen.Reference].Zone==1 &&
            seen.Options[seen.Reference].Input[TargetChoice.Features.IndexOf("reference")]==1 &&
            !JsonSerializer.SerializeToElement(seen).TryGetProperty(nameof(TargetChoice.RankedZone),out _) &&
            replay.Single(o=>o.Id==first.Id).Duty.Zone==0,$"Regelvergleich und Modellreferenz {side}");
    }

    private static void TrenchOrders(Side side)
    {
        var map=Somme.TrenchMaps[0];
        var start=Board.Cardinal(map.Zones[1].Cell).First(c=>map.Board.Open(c) && !map.ObjectiveTrench(c));
        var unit=new Piece(8,side,Kind.Infantry,start,100) { Duty=new(DutyKind.Zone,0) };
        var view=map.Create().Observe(side) with
        {
            Own=[unit], Contacts=[], Control=[null,side.Other(),side],
            DefaultAutonomy=Autonomy.Independent
        };
        foreach (bool delegated in new[]{false,true})
        {
            Strategy Plan(BattleView state,Strategy? prior=null) =>
                new(state,Difficulty.Schwer,delegated) { Previous=prior?.Journeys };
            static int Zone(Strategy strategy) => strategy.Plan().Single().Duty.Zone;

            // Advance the observation history without recording or a model.
            Strategy? previous=null;
            for (int pass=0;pass<=3;pass++)
            {
                var next=Plan(view with { Tick=pass*Battle.TicksPerSecond },previous);
                Check(Zone(next)==(pass<3 ? 0 : 1),$"Stillstand {side} {delegated} {pass}");
                previous=next;
            }
            var threatened=view with
            {
                Control=[null,side,side.Other()],
                Captures=[default,new(side.Other(),30,false),default]
            };
            Check(Zone(Plan(threatened))==1,$"Drohender Verlust {side} {delegated}");
            var secured=view with { Control=[side,side.Other(),side] };
            if (delegated)
                Check(Zone(Plan(secured))==1,$"Eigener Zielgraben bereits gesichert {side}");
            var race=view with { RivalPoints=[0,290,0] };
            Check(Zone(Plan(race))==1 && Zone(Plan(race with { Tick=1 }))==0,
                $"Letzter rechtzeitiger Schritt {side} {delegated}");
            var full=view with
            {
                Own=[unit,..map.Zones[0].Sites().Select((c,i)=>unit with
                    { Id=20+i,Cell=c,Duty=null,PlatoonNumber=1 })]
            };
            Check(Zone(Plan(full))==1,$"Belegtes bisheriges Ziel {side} {delegated}");
        }
    }

    private static void HistoryChecks()
    {
        Check(TargetChoice.Version==2 && TargetChoice.Schema(1).Length==24 &&
            TargetChoice.Features.Take(24).SequenceEqual(TargetChoice.Original),"Eingabeschema");
        var battle=new Battle(Somme.TrenchMaps[0],1916);
        var view=battle.Observe(Side.Blue);
        var unit=view.Own.First(p=>p.Kind.GroundTroop() && !p.Kind.SupportRole()) with
            { Duty=new(DutyKind.Zone,0) };
        int distance=unit.Cell.Distance(view.Map.Zones[0].Cell);
        TargetChoice Observe(int best)
        {
            TargetChoice? seen=null;
            var strategy=new Strategy(view with { Own=[unit],Tick=60 },Difficulty.Normal,false,
                record:(c,_)=>seen=c)
            {
                Previous=new() { [unit.Id]=new(0,0,distance+2,best,2) }
            };
            strategy.Plan();
            return seen ?? throw new Exception("Testtrupp ohne Wahl");
        }
        var choice=Observe(distance);
        var improving=Observe(distance+1);
        Check(choice.Options[0].Input[24]==.5f && choice.Options[0].Input[25]>0 &&
            choice.Options[0].Input[26]==1 && improving.Options[0].Input[26]==0,"Fortschritt und Stillstand");
        var audit=new SelfPlay.Feedback();
        int other=Enumerable.Range(0,choice.Options.Length).First(i=>choice.Options[i].Zone>0);
        audit.Observe(choice,other);
        audit.Observe(improving,other);
        audit.Observe(choice,choice.Options.Length-1);
        for (int i=1;i<=21;i++) audit.Idle(0,i);
        audit.Idle(0,23);
        Check(audit is { Avoidable:1,Timely:1,Stuck:1,LongIdle:1 },"Zählregel für freie Trupps");
    }

    private static void RouteReuse()
    {
        var board=new Board(5,3,[],[new(0,1)]);
        var unit=new Piece(0,Side.Blue,Kind.Infantry,new(0,1),100);
        var view=Somme.Beaumont.Create().Observe(unit.Side) with
        {
            Board=board, Own=[unit], Contacts=[], Breaches=new HashSet<Cell>()
        };
        var goal=new Cell(4,1);
        var closed=PlanningRoutes.For(view);
        Check(closed.Route(unit,goal)==null,"Graben ohne Ausstieg");
        var open=view with { Breaches=new HashSet<Cell> { unit.Cell } };
        var routes=PlanningRoutes.For(open,closed);
        var path=routes.Route(unit,goal);
        Check(path is { Length:4 } && routes.Route(unit,goal,1) is { Length:3 } &&
            routes.Route(unit with { Cell=new(1,1) },goal) is { Length:3 },"Geänderter Start, Reichweite oder Ausstieg");
        Check(PlanningRoutes.For(open,routes)==routes && PlanningRoutes.For(open with { Side=Side.Gold },routes)!=routes,
            "Wegspeicher der Sichtseite");
        var site=new Piece(1,Side.Gold,Kind.Barracks,new(2,1),100);
        var blocked=PlanningRoutes.For(open with { Contacts=[site] },routes);
        Check(blocked.Route(unit,goal) is { } detour && !detour.Contains(site.Cell) &&
            PlanningRoutes.For(open,blocked).Route(unit,goal)!.SequenceEqual(path!),"Sichtbarer Bau oder Sichtverlust");
        var replaced=PlanningRoutes.For(open with { Board=new Board(5,3,[site.Cell]) },routes);
        Check(!replaced.Route(unit,goal)!.Contains(site.Cell) && replaced.Route(unit with { Cell=site.Cell },goal)==null &&
            replaced.Route(unit with { Cell=site.Cell,Garrisoned=true },goal)!=null,"Andere Karte oder Hausausgang");

        // A nested path query must not clear its caller's queue or occupancy.
        var taken=new HashSet<Cell> { new(1,0) };
        var start=new Cell(0,0);
        var expected=board.Route(start,goal,taken,open.Breaches)!;
        var nested=board.Route(start,goal,taken,open.Breaches,allowed:_=>board.Route(goal,start)!=null);
        Check(nested!=null && nested.SequenceEqual(expected) && nested[0]==unit.Cell,"Verschachtelte Wegsuche");
        taken.Clear();
        Check(board.Route(start,goal,taken,open.Breaches)![0]!=unit.Cell,"Veraltete Belegung");
    }
}
