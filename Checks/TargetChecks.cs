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
        // ImmutableArray equality compares storage, not the ordered cells.
        foreach (var (x,y) in a.Zip(b))
        {
            if (x==y) continue;
            if (x with { Assignment=y.Assignment }!=y ||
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
