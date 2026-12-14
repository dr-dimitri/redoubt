using Redoubt;

internal static class InitiativeChecks
{
    private static void Check(bool ok,string detail)
    {
        if (!ok) throw new Exception("Eigenständigkeit · "+detail);
    }

    private static Scenario Course(Side side)
    {
        var grid = Enumerable.Range(0,20).Select(_=>new string('.',35).ToCharArray()).ToArray();
        for (int i=0;i<4;i++)
        {
            grid[0][i] = i==0 ? 'H' : 'A';
            grid[0][34-i] = i==0 ? 'Q' : 'D';
        }
        grid[18][11]=grid[18][23]='*';
        grid[7][13]='O';
        grid[10][5]='L';
        grid[9][24]='L';
        grid[10][24]=grid[11][25]=grid[10][23]=grid[10][22]='~';
        grid[15][23]='~';
        if (side==Side.Gold)
            foreach (var row in grid)
                for (int x=0;x<row.Length;x++)
                    row[x] = row[x] switch { 'A'=>'D', 'D'=>'A', 'H'=>'Q', 'Q'=>'H', _=>row[x] };
        return new("Test","1916","Übung","Blau","Gold",grid.Select(r=>new string(r)).ToArray());
    }

    private static int Place(Battle game, Side side, Kind kind, Cell at)
    {
        game.Add(side,kind,at,0);
        return game.Observe(side).Own.Single(p=>p.Cell==at).Id;
    }

    private static Piece Unit(Battle game,Side side,int id) => game.Observe(side).Own.Single(p=>p.Id==id);

    private static void Step(Battle game,int count)
    {
        for (int i=0;i<count;i++)
            game.Advance();
    }

    public static void Run()
    {
        foreach (var side in Enum.GetValues<Side>())
        {
            var map = Course(side);
            Priority(map,side);
            Assault(map,side);
            Paths(map,side);
            Bayonets(map,side);
            Grenades(map,side);
            Computer(map,side);
            foreach (var location in Somme.Maps)
                Column(location,side);
        }
        Console.WriteLine("Grabenangriff, Trommelfeuer, Deckung, Abstände und Handgranaten bestanden.");
    }

    private static void Priority(Scenario map,Side side)
    {
        var game = map.Create();
        var sniper = Place(game,side,Kind.Sniper,new(14,7));
        var rival = side.Other();
        int near = Place(game,rival,Kind.Pioneer,new(16,7));
        int flame = Place(game,rival,Kind.Flame,new(18,7));
        game.Order(rival,[near,flame],OrderKind.Hold);
        game.Advance();
        Check(Unit(game,rival,flame).Health==Kind.Flame.Info().Health-Kind.Sniper.Info().Power &&
            Unit(game,rival,near).Health==Kind.Pioneer.Info().Health,"Priorität");
        game.Advance();
        Check(Unit(game,side,sniper).Cell==new Cell(13,7),"Scharfschütze in entfernter Deckung");
        game.Order(side,[sniper],OrderKind.Attack);
        Check(Unit(game,side,sniper).Assignment?.ReferenceId==flame,"Priorität beim Angriff");

        game = map.Create();
        int resting = Place(game,side,Kind.Infantry,new(14,12));
        int friend = Place(game,side,Kind.Flame,new(13,12));
        game.Order(side,[friend],OrderKind.Hold);
        Step(game,8);
        var spot = Unit(game,side,resting).Cell;
        Check(spot.X>=15,"Abstand zum eigenen Flammenwerfer in Ruhe");
        Step(game,20);
        Check(Unit(game,side,resting).Cell==spot,"Unruhiger Trupp");

        foreach (var kind in new[]{Kind.Pioneer,Kind.Flame})
        {
            game = map.Create();
            int squad = Place(game,side,Kind.Infantry,new(14,12));
            int adjacent = Place(game,side,kind,new(13,12));
            int threat = Place(game,rival,Kind.Nest,new(14,14));
            game.Order(side,[adjacent],OrderKind.Hold);
            Step(game,2);
            var moved = Unit(game,side,squad);
            Check(!moved.Cell.Within(new(13,12),1) && moved.Cell.Within(new(14,14),3) &&
                Unit(game,rival,threat).Health<Kind.Nest.Info().Health,"Abstand und Gegenwehr");
            Check(Unit(game,side,adjacent).Cell==new Cell(13,12),"Stellung verlassen");
        }
    }

    private static void Paths(Scenario map,Side side)
    {
        var game = map.Create();
        var start = new Cell(10,9);
        var nest = new Cell(17,6);
        var goal = new Cell(24,9);
        int squad = Place(game,side,Kind.Infantry,start);
        Place(game,side.Other(),Kind.Nest,nest);
        Cell[] Path() => Battle.AssaultPath(game.Observe(side),Unit(game,side,squad),goal,new HashSet<Cell> { nest })!;
        bool InRange(Cell cell) => Kind.Nest.Info().Reaches(nest,cell);
        Check(Path().Any(InRange),"Verdeckte Stellung beeinflusst Weg");
        Place(game,side,Kind.Balloon,new(12,5));
        Check(!Path().Any(InRange) && Path()[^1]==goal,"Sichtbare Stellung wird nicht umgangen");
        var corridor = new Board(9,1,[]);
        Check(corridor.WeightedRoute(new(0,0),new(8,0),new HashSet<Cell>(),new HashSet<Cell>(),
            c=>c.X==4 ? 100 : 1)?.Length==8,"Einziger Weg verworfen");
    }

    private static void Assault(Scenario map,Side side)
    {
        var game = map.Create();
        var focus = new Cell(24,9);
        var section = Battle.TrenchSection(map,side,focus);
        Check(section.Length==5 && section.Contains(new(25,11)) && !section.Contains(new(23,15)) &&
            Battle.TrenchSection(map,side,new(5,10)).IsEmpty,"Abzweigung, Diagonale und getrennte Linie");
        int a = Place(game,side,Kind.Infantry,new(16,12));
        int b = Place(game,side,Kind.Flame,new(16,15));
        int sniper = Place(game,side,Kind.Sniper,new(12,12));
        int post = Place(game,side,Kind.Field,new(17,9));
        int close = Place(game,side,Kind.Light,new(23,9));
        game.Order(side,[sniper,close],OrderKind.Hold);
        int[] group = [a,b,sniper,post,close];
        game.Order(side,group,OrderKind.Assault,point:focus);
        Piece Get(int id)=>Unit(game,side,id);
        Check(Get(sniper).Assignment?.Kind==OrderKind.Hold && Get(close).Assignment?.Kind==OrderKind.Hold,
            "Unbeteiligte Aufträge überschrieben");
        Check(Get(a).Target is Cell first && Get(b).Target is Cell second && section.Contains(first) &&
            section.Contains(second) && !first.Within(second,2),"Getrennte Sturmziele");
        game.Advance();
        int previous = Get(post).LastAttack;
        Check(Get(post).LastAim==focus && Get(post).Assignment?.Kind==OrderKind.Barrage,"Erstes Ziel");
        game.Paused = true;
        game.StopBarrage(side);
        Step(game,20);
        Check(game.Tick==1 && Get(post).Assignment!=null,"Pause");
        game.Paused = false;
        Step(game,Kind.Field.Info().Cooldown);
        Check(Get(post).LastAttack>previous && Get(post).LastAim!=focus &&
            game.Observe(side).Breaches.Contains(focus),"Folgeziel nach Einbruch");
        var secondAim = Get(post).LastAim!.Value;
        game.StopBarrage(side);
        Check(Get(post).Assignment==null && Get(post).Target==null && Get(a).Assignment is TrenchOrder,
            "Stopp wirkt auf Trupps");
        Step(game,65);
        Check(Get(post).LastAttack==11 && game.Observe(side).Breaches.Contains(secondAim),"Nachlauf");
        Check(section.Contains(Get(a).Cell) && section.Contains(Get(b).Cell),"Ankunft im Graben");
        game.Order(side,[post],OrderKind.Assault,point:focus);
        Step(game,61);
        Check(Get(post).Assignment?.Kind==OrderKind.Barrage && Get(post).LastAttack==game.Tick,
            "Trommelfeuer vorzeitig beendet");
        game.Order(side,[post],OrderKind.Stop);
        Check(Get(post).Assignment==null,"Einzelstopp");
    }

    private static void Bayonets(Scenario map,Side side)
    {
        var rival = side.Other();
        var game = map.Create();
        var field = new Cell(15,10);
        var trench = new Cell(24,9);
        int id = Place(game,side,Kind.Infantry,field);
        int sniper = Place(game,side,Kind.Sniper,new(15,11));
        int foreign = Place(game,rival,Kind.Pioneer,new(19,10));
        Piece Soldier() => Unit(game,side,id);
        bool Active() => game.Observe(side).BayonetActive(Soldier());
        game.Order(side,[id],OrderKind.Hold);
        Check(!Active() && game.SetBayonet(side,[id,foreign],true)!=null && !Active() &&
            game.SetBayonet(side,[sniper],true)!=null,"Ungültige Bajonettauswahl");
        game.Paused = true;
        Check(game.SetBayonet(side,[id],true)!=null && !Active(),"Bajonett während der Pause");
        game.Paused = false;
        var before = game.Observe(side);
        Check(game.SetBayonet(side,[id,sniper],true)==null && Active() && Soldier().ManualBayonet &&
            Soldier().Assignment?.Kind==OrderKind.Hold && !Unit(game,side,sniper).ManualBayonet &&
            !before.BayonetActive(before.Own.Single(p=>p.Id==id)) &&
            !game.Observe(rival).Contacts.Single(p=>p.Id==id).ManualBayonet,"Bajonett, Auftrag und Sicht");
        bool VisibleProp()
        {
            var observer = game.Observe(rival);
            var contact = observer.Contacts.Single(p=>p.Id==id);
            Check(contact.Assignment==null && !contact.ManualBayonet,"Bajonett verrät Auftrag");
            return observer.BayonetActive(contact);
        }
        Check(VisibleProp(),"Manuelles Bajonett am sichtbaren Kontakt");
        game.SetBayonet(side,[id],false);
        Check(!VisibleProp(),"Bajonett am Kontakt bleibt sichtbar");
        game.Order(side,[id],OrderKind.Assault,point:trench);
        Check(Active() && VisibleProp() && !Soldier().ManualBayonet,"Bajonett beim Grabenangriff");
        game.Order(side,[id],OrderKind.Stop);
        Check(!Active() && !VisibleProp(),"Abgebrochener Grabenangriff");

        foreach (bool manual in new[] {false,true})
        {
            game = map.Create();
            game.SetAutonomy(side,Autonomy.Manual);
            var outside = new Cell(24,8);
            id = Place(game,side,Kind.Infantry,outside);
            game.SetBayonet(side,[id],manual);
            game.Command(side,[id],trench);
            game.Advance();
            Check(Soldier().Cell==trench && Active() && Soldier().ManualBayonet==manual,"Grabeneintritt");
            game.Command(side,[id],outside);
            Step(game,5);
            Check(Soldier().Cell==outside && Active()==manual,"Automatik nach Grabenausstieg");

            game = map.Create();
            id = Place(game,side,Kind.Infantry,field);
            int enemy = Place(game,rival,Kind.Infantry,new(16,10));
            Place(game,rival,Kind.Sandbags,new(16,11));
            game.SetBayonet(side,[id],manual);
            game.Advance();
            var view = game.Observe(side);
            Check(view.Impacts.Any(i=>i.Melee)==manual &&
                game.Observe(rival).Own.All(p=>p.Id!=enemy)==manual &&
                (!manual || view.Throws.All(t=>t.From!=field) && Soldier().FireAt>view.Tick),
                "Nahkampf mit und ohne Bajonett");
        }

        game = map.Create();
        id = Place(game,side,Kind.Infantry,new(24,10));
        int defender = Place(game,rival,Kind.Infantry,new(25,11));
        Place(game,side,Kind.Balloon,new(22,8)); // Keep both impacts in view after losses.
        game.Advance();
        Check(game.Observe(side).Impacts.Count(i=>i.Melee)==2 &&
            game.Observe(side).Own.All(p=>p.Id!=id) && game.Observe(rival).Own.All(p=>p.Id!=defender),
            "Gleichzeitiger Nahkampf an der Grabenbiegung");

        game = map.Create();
        id = Place(game,side,Kind.Infantry,new(22,9));
        defender = Place(game,rival,Kind.Pioneer,trench);
        game.Order(side,[id],OrderKind.Assault,point:trench);
        game.Advance();
        Check(Soldier().Cell==new Cell(23,9) && game.Observe(rival).Own.All(p=>p.Id!=defender),
            "Angriff auf besetztes Grabenfeld bleibt auf Schussdistanz");

        int misses = 0;
        for (int seed=0;seed<500;seed++)
        {
            game = new Battle(map,seed);
            id = Place(game,side,Kind.Infantry,field);
            int target = Place(game,rival,Kind.Pioneer,new(18,10));
            game.SetBayonet(side,[id],true);
            game.Advance();
            var hit = game.Observe(side).Impacts.Single(i=>i.From==field);
            int loss = Kind.Pioneer.Info().Health-Unit(game,rival,target).Health;
            Check(!hit.Melee && loss==(hit.Victim==null ? 0 : Soldier().Stats.Power),"Distanzschaden");
            if (loss==0) misses++;
        }
        Check(misses is >=40 and <=60,$"Bajonett · Fehlschüsse {misses}/500");
        Console.WriteLine($"Bajonett {side} · Nahkampf und Automatik bestanden · {misses}/500 Fehlschüsse");
    }

    private static void Grenades(Scenario map,Side side)
    {
        var source = new Cell(15,10);
        var aim = new Cell(17,10);
        var other = new Cell(18,11);
        int hits = 0;
        for (int seed=0;seed<500;seed++)
        {
            var game = new Battle(map,seed);
            int actor = Place(game,side,Kind.Infantry,source);
            int enemy = Place(game,side.Other(),Kind.Pioneer,aim);
            int neighbor = Place(game,side.Other(),Kind.Pioneer,other);
            game.Order(side.Other(),[enemy,neighbor],OrderKind.Hold);
            game.Advance();
            var toss = game.Observe(side).Throws.Single();
            Check(toss.Impact.Width==2 && !toss.Impact.Contains(source) &&
                Unit(game,side.Other(),enemy).Health==Kind.Pioneer.Info().Health &&
                !game.Observe(side.Other()).Contacts.Any(p=>p.GrenadeAt>0),"Wurf und Sicht");
            Step(game,Toss.FlightTicks);
            if (toss.Impact.At==aim)
                hits++;
            Check(toss.Impact.Contains(aim)==(toss.Impact.At==aim),"Fehlwurf trifft Zielfeld");
            foreach (int id in new[]{enemy,neighbor})
            {
                var victim = Unit(game,side.Other(),id);
                int loss = toss.Impact.Contains(victim.Cell) ? Battle.GrenadePower : 0;
                Check(victim.Health==victim.Stats.Health-loss,"Schadensfläche");
            }
            Check(Unit(game,side,actor).GrenadeAt==1+Battle.GrenadeCooldown,"Abklingzeit");
            if (seed==0)
            {
                Step(game,Battle.GrenadeCooldown-Toss.FlightTicks-1);
                Check(game.Observe(side).Throws.Count==0 && !game.Observe(side).Explosions.Any(e=>e.Kind==Kind.Infantry),
                    "Erneuter Wurf zu früh");
                // Regular attacks may already have defeated the first opponent.
                if (game.Observe(side.Other()).Own.All(p=>p.Id!=enemy))
                    Place(game,side.Other(),Kind.Pioneer,aim);
                game.Advance();
                Check(game.Observe(side).Throws.Count==1,"Kein zweiter Wurf");
            }
        }
        Check(hits is >=320 and <=380,$"Trefferquote {hits}/500");
        var blocked = map.Create();
        Place(blocked,side,Kind.Infantry,source);
        Place(blocked,side,Kind.Pioneer,other);
        Place(blocked,side.Other(),Kind.Pioneer,aim);
        blocked.Advance();
        Check(blocked.Observe(side).Throws.Count==0 && blocked.Observe(side).Impacts.Any(i=>i.From==source),
            "Eigener Trupp im Wirkungsbereich");
        Console.WriteLine($"Handgranaten {side} · {hits}/500 Treffer");
    }

    private static void Column(Scenario map,Side side)
    {
        var game = map.Drill(side);
        var home = map.Base(side);
        var initial = game.Observe(side).Own.Select(p=>p.Cell).ToHashSet();
        var group = new List<int>();
        foreach (var at in map.Board.Cells().Where(c=>map.Board.Open(c) && !map.Board.Trenches.Contains(c)
            && !initial.Contains(c)).OrderBy(c=>c.Distance(home)).Take(8))
            group.Add(Place(game,side,group.Count%4==0 ? Kind.Flame : Kind.Infantry,at));
        var front = map.Board.Trenches.Where(c=>Battle.EnemyTrench(map,side,c)).MinBy(c=>c.Distance(home));
        var line = Battle.TrenchSection(map,side,front);
        game.Order(side,group,OrderKind.Assault,point:front);
        var chosen = game.Observe(side).Own.Where(p=>group.Contains(p.Id)).ToArray();
        Check(chosen.All(p=>p.Assignment is TrenchOrder) && chosen.Select(p=>p.Target).Distinct().Count()==group.Count,
            $"Angriffsziele {map.Name} {side}");
        Step(game,400);
        var arrived = game.Observe(side).Own.Where(p=>group.Contains(p.Id)).ToArray();
        Check(arrived.All(p=>line.Contains(p.Cell)) && arrived.Select(p=>p.Cell).Distinct().Count()==group.Count,
            $"Stau auf {map.Name} {side} · "+string.Join(" ",arrived.Select(p=>$"{p.Cell}>{p.Target}")));
    }

    private static void Computer(Scenario map,Side side)
    {
        var game = map.Create();
        int post = Place(game,side,Kind.Field,new(17,9));
        int assault = Place(game,side,Kind.Flame,new(20,9));
        int target = Place(game,side.Other(),Kind.Pioneer,new(24,9));
        game.Order(side.Other(),[target],OrderKind.Hold);
        Step(game,3);
        BattlePlanner.Play(game,side,Difficulty.Schwer);
        Check(Unit(game,side,assault).Assignment?.Kind==OrderKind.Assault &&
            Unit(game,side,post).Assignment?.Kind==OrderKind.Barrage,"Computerauftrag");
    }
}
