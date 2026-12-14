using Redoubt;

internal static class AutonomyChecks
{
    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException("Autonomie · " + message);
    }

    private static void Step(Battle game, int count)
    {
        for (int i = 0; i < count; i++) game.Advance();
    }

    private static int Place(Battle game, Side side, Cell at, Kind kind)
    {
        game.Add(side, kind, at, 0);
        return game.Observe(side).Own.Single(p => p.Cell==at).Id;
    }

    public static void Run()
    {
        foreach (var side in Enum.GetValues<Side>())
        {
            foreach (var map in Somme.Maps.Concat(Somme.TrenchMaps))
            {
                Commands(map,side);
                Automatic(map,side);
            }
            Protection(side);
            Priority(side);
            Defence(side);
        }
        Console.WriteLine("Vier Autonomiestufen, Auswahl, Freigabe, Vorrang, Zielwahl und HQ-Verteidigung bestanden.");
    }

    private static void Commands(Scenario map,Side side)
    {
        var match = new Session(() => new Battle(map,practiceSide:side),side,Difficulty.Leicht);
        var game = match.Match;
        BattleView View() => game.Observe(side);
        var group = View().Own.Where(p=>p.Kind.GroundTroop()).Select(p=>p.Id).ToArray();
        int id = group[0];
        Piece Soldier() => View().Own.Single(p=>p.Id==id);
        Check(View().DefaultAutonomy == Autonomy.Support && Soldier().Override == null,"Vorgabe");
        Check(game.SetAutonomy(side,Autonomy.Manual,[id]) == null &&
            game.SetAutonomy(side,Autonomy.Independent) == null, "Stufe ändern");
        Check(game.SetAutonomy(side,Autonomy.Support,[id,-1]) != null &&
            game.SetAutonomy(side,(Autonomy)77) != null && Soldier().Override == Autonomy.Manual,
            "Ein ungültiger Wechsel verändert die Auswahl");
        var origin = Soldier().Cell;
        Step(game,10);
        Check(Soldier().Cell == origin && Soldier().Duty == null &&
            View().Own.Count(p=>p.Duty?.Kind==DutyKind.Zone)==2, "Ausnahme oder Mannschaft");
        Check(game.SetAutonomy(side,null,[id])==null,"Zurücksetzen");
        Step(game,4);
        var planned = Soldier();
        Check(planned.Duty?.Kind==DutyKind.Zone && planned.Override==null && planned.Target!=null &&
            game.Command(side,[id],new(-1,0))!=null && Soldier()==planned, "Ungültiger Befehl");
        Check(game.SetAutonomy(side,Autonomy.Manual,[id])==null &&
            Soldier().Duty==null && Soldier().Target==null, "Freie Aufgabe nach Abstufung");
        game.SetAutonomy(side,null,[id]);
        game.Order(side,[group[1]],OrderKind.Hold);
        game.Order(side,[group[2]],OrderKind.Stop);
        var fixedAt = View().Own.ToDictionary(p=>p.Id,p=>p.Cell);
        var goal = map.Board.Cells().Where(c=>c.Distance(origin)==4 && map.Board.Open(c) &&
            !fixedAt.ContainsValue(c) && map.Board.Route(Soldier().Cell,c)!=null).MinBy(c=>c.X);
        Check(game.Command(side,[id],goal)==null, "Marsch");
        foreach (var level in Enum.GetValues<Autonomy>())
        {
            game.SetAutonomy(side,level);
            Check(Soldier().Target==goal && Soldier().Directed, "Stufenwechsel löscht Befehl");
        }
        for (int tick=0; tick<80 && Soldier().Cell!=goal; tick++)
        {
            Check(Soldier().Duty==null && Soldier().Target==goal,"Marsch unterbrochen");
            game.Advance();
        }
        Check(Soldier().Cell==goal,"Marschziel verfehlt");
        Step(game,12);
        Check(Soldier().Duty?.Kind==DutyKind.Zone,"Keine Übernahme nach Abschluss");
        Check(View().Own.Where(p=>p.Id==group[1] || p.Id==group[2]).All(p=>p.Cell==fixedAt[p.Id] &&
            p.CanRelease && p.Duty==null && p.Target==null),"Halt oder Stellung verlassen");
        var back = Soldier().Cell;
        var turn = Board.Cardinal(back).First(c=>map.Board.Open(c) && !map.Board.Trenches.Contains(c) &&
            !fixedAt.ContainsValue(c) && Battle.PatrolPath(View(),back,c)!=null);
        game.Order(side,[id],OrderKind.Patrol,point:back,end:turn);
        game.Paused = true;
        Check(game.Release(side,group)==0 && game.SetAutonomy(side,Autonomy.Manual)!=null,
            "Einstellungen trotz Pause verändert");
        game.Paused = false;
        Check(game.Release(side,group)==2,"Freigabe");
        Step(game,24);
        Check(Soldier().Assignment?.Kind==OrderKind.Patrol &&
            View().Own.Count(p=>p.Duty?.Kind==DutyKind.Zone)==2, "Freigabe überschreibt Patrouille");
        game.Order(side,[id],OrderKind.Retreat);
        Step(game,180);
        Check(Soldier().Automatic!=null && Soldier().Duty==null,"Rückzug sofort umgeleitet");
        game.SetAutonomy(side,Autonomy.Manual);
        game.SetAutonomy(side,Autonomy.Independent);
        Step(game,8);
        Check(Soldier().Automatic is { AfterRetreat:true } && Soldier().Duty==null,
            "Stufenwechsel beendet Rückzug");
        Check(game.Release(side,[id])==1,"Verteilung nach Rückzug freigeben");
        game.SetAutonomy(side,Autonomy.Manual,[id]);
        match.Restart();
        Check(match.View.DefaultAutonomy==Autonomy.Independent &&
            match.View.Own.All(p=>p.Override==null && !p.Halted && p.Duty==null), "Neustart");
    }

    private static void Automatic(Scenario map,Side side)
    {
        var game = new Battle(map,practiceSide:side);
        game.SetAutonomy(side,Autonomy.Independent);
        Step(game,300);
        var result = game.Observe(side);
        Check(result.Control.All(owner=>owner==side) && result.Own.Length==4 &&
            result.Training.Count==0 && result.Supply==Battle.StartingSupply &&
            result.Own.All(p=>p.Target!=map.Base(side.Other())), $"Zonen statt Bau oder Angriff {map.Name} {side}");
        foreach (var level in Enum.GetValues<Autonomy>())
        foreach (var mode in Enum.GetValues<RallyMode>())
        {
            var training = new Battle(map,practiceSide:side);
            var view = training.Observe(side);
            var spot = map.Board.Cells().First(c=>Battle.PlacementError(view,Kind.Barracks,c)==null);
            int school = Place(training,side,spot,Kind.Barracks);
            Check(training.SetRally(side,school,mode)==null,"Kasernenwahl "+mode);
            training.SetAutonomy(side,level);
            training.Train(side,school,Kind.Infantry);
            Step(training,Kind.Infantry.Info().BuildTicks);
            var recruit = training.Observe(side).Own.MaxBy(p=>p.Id)!;
            Check((recruit.Automatic != null)==(level>=Autonomy.Support) &&
                (recruit.Automatic?.DefendAt!=null)==(level>=Autonomy.Support && mode==RallyMode.Defend),
                $"Verteilung ab Unterstützung {level} {mode}");
        }
        var secured = new Battle(map,practiceSide:side);
        int leader = Place(secured,side,map.Zones[0].Cell,Kind.Pioneer);
        secured.Order(side,[leader],OrderKind.Capture,0);
        Step(secured,Battle.CaptureTicks+1);
        Check(secured.Observe(side).Own.Single(p=>p.Id==leader).CanRelease,"Sicherung fehlt");
        secured.SetAutonomy(side,Autonomy.Independent,[leader]);
        Step(secured,Battle.TicksPerSecond);
        Check(secured.Observe(side).Own.Single(p=>p.Id==leader).Duty?.Kind==DutyKind.Zone,
            "Abgeschlossener Auftrag blockiert Delegation");
    }

    private static void Protection(Side side)
    {
        var map = Somme.Beaumont;
        var crater = new Cell(32,8);
        var here = crater with { Y=crater.Y-1 };
        foreach (var level in new[] { Autonomy.Manual, Autonomy.Protection, Autonomy.Support })
        {
            var game = map.Create();
            int id = Place(game,side,here,Kind.Infantry);
            int gun = Place(game,side.Other(),here with { X=here.X-5 },Kind.Field);
            Piece Unit() => game.Observe(side).Own.Single(p=>p.Id==id);
            game.SetAutonomy(side,level);
            game.Command(side.Other(),[gun],here);
            game.Advance();
            Check(Unit().WarningUntil>game.Tick && (Unit().Response!=null)==(level!=Autonomy.Manual),
                "Schutzstufe oder Warnung");
            if (level==Autonomy.Support)
            {
                var goal = here with { Y=here.Y-4 };
                Check(game.Command(side,[id],goal)==null && Unit().Response==null,"Neuer Auftrag während Warnung");
                game.Advance();
                Check(Unit().Target==goal && Unit().Cell==here with { Y=here.Y-1 } && Unit().Response==null,
                    "Ausweichen trotz neuem Befehl");
                continue;
            }
            Step(game,3);
            Check(Unit().Cell==(level==Autonomy.Manual ? here : crater),"Manuell oder Schutz");
        }
    }

    private static void Priority(Side side)
    {
        var game = Somme.Beaumont.Create();
        var at = new Cell(31,12);
        int sniper = Place(game,side,at,Kind.Sniper);
        var target = new Cell(34,12);
        int chosen = Place(game,side.Other(),target,Kind.Pioneer);
        int automatic = Place(game,side.Other(),new(34,13),Kind.Flame);
        game.Order(side.Other(),[chosen,automatic],OrderKind.Hold);
        game.SetAutonomy(side,Autonomy.Independent,[sniper]);
        game.Command(side,[sniper],target);
        game.Advance();
        var rival = game.Observe(side.Other());
        Check(rival.Own.Single(p=>p.Id==chosen).Health < Kind.Pioneer.Info().Health &&
            rival.Own.Single(p=>p.Id==automatic).Health == Kind.Flame.Info().Health,
            "Automatische Zielwahl überschreibt Rechtsklick");
        Check(rival.Contacts.Single(p=>p.Id==sniper) is { Override:null, Duty:null, Target:null, Halted:false },
            "Gegner sieht Einstellungen");
    }

    private static void Defence(Side side)
    {
        var game = Somme.Beaumont.Create();
        var home = game.Map.Base(side);
        Place(game,side.Other(),home with { Y=home.Y+2 },Kind.Infantry);
        var view = game.Observe(side);
        var troops = view.Own.Where(p=>p.Kind.GroundTroop()).ToArray();
        game.SetAutonomy(side,Autonomy.Independent);
        game.Order(side,[troops[0].Id],OrderKind.Hold);
        game.Advance();
        var next = game.Observe(side);
        Check(next.Own.Any(p=>p.Duty?.Kind==DutyKind.Defence) &&
            next.Own.Single(p=>p.Id==troops[0].Id).CanRelease,"HQ-Verteidigung trotz gebundener Trupps");
        var hidden = view with { Contacts = view.Contacts.Where(p=>p.Kind==Kind.HQ).ToArray() };
        Check(new Strategy(view,Difficulty.Schwer,false).Plan().Any(p=>p.Duty.Kind==DutyKind.Defence) &&
            !new Strategy(hidden,Difficulty.Schwer,false).Plan().Any(p=>p.Duty.Kind==DutyKind.Defence),
            "Gegner ignoriert Sicht oder Gefahr");
    }
}
