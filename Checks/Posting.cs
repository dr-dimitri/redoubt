using Redoubt;

internal static class PostingChecks
{
    private static void Check(bool ok,string detail)
    {
        if (!ok) throw new Exception("Verteilung · "+detail);
    }

    private static void Step(Battle game,int count)
    {
        for (int i=0;i<count;i++) game.Advance();
    }

    private static int Place(Battle game,Side side,Kind kind,Cell at)
    {
        game.Add(side,kind,at,0);
        return game.Observe(side).Own.Single(p=>p.Cell==at).Id;
    }

    public static void Run()
    {
        var overlap = new Scenario("Kurze Front","1916","Übung","Blau","Gold",
            "AAA.....*.....DDD","H.L...........L.Q","........*........");
        foreach (var side in Enum.GetValues<Side>())
        {
            // Both sites lie beyond the trench. Only the first is in HQ range.
            int x = side==Side.Blue ? 5 : 11;
            Check(overlap.DefaultRally(side,new(x,1))==RallyMode.Trench &&
                overlap.DefaultRally(side,new(x,2))==RallyMode.Defend,"Vorrang des HQ-Bereichs "+side);
            foreach (var map in Somme.Maps)
                Spread(map,side);
            foreach (var map in Somme.Maps.Concat(Somme.TrenchMaps))
                ForwardBarracks(map,side);
            // Corners, trench bends and a narrow passage next to objective A.
            NarrowExit(Somme.Beaumont,side,side==Side.Blue ? new(13,1) : new(63,31));
            NarrowExit(Somme.Pozieres,side,side==Side.Blue ? new(9,9) : new(63,12));
            NarrowExit(Somme.TrenchMaps[1],side,new(35,6));
            RallyOrders(side);
            LongQueue(side);
            Capacity(side);
            Control(side);
            Access(side);
            Damage(side);
        }
        Console.WriteLine("Kasernenwahl, örtliche Verteidigung, Grabenverteilung, Abstand, Reserve, Nachrücken und Rückzug bestanden.");
    }

    private static void ForwardBarracks(Scenario map,Side side)
    {
        var home = map.Base(side);
        int forward = Math.Sign(map.Base(side.Other()).X-home.X);
        foreach (var front in map.Lines[(int)side].Front)
        {
            var before = front with { X=front.X-forward };
            var beyond = front with { X=front.X+forward };
            Check(map.DefaultRally(side,before)==RallyMode.Trench &&
                map.DefaultRally(side,beyond)==(beyond.Within(home,Battle.BaseRadius) ?
                    RallyMode.Trench : RallyMode.Defend),$"Linienverlauf {map.Name} {side} {front}");
        }

        var game = map.Drill(side);
        BattleView View()=>game.Observe(side);
        var site = new Cell(30,15);
        Place(game,side,Kind.Pioneer,site with { X=28 });
        Check(game.Build(side,Kind.Barracks,site)==null,$"Vorgeschobener Bau {map.Name}");
        int id = View().Own.Single(p=>p.Kind==Kind.Barracks).Id;
        Check(game.SetRally(side,id,RallyMode.Trench)!=null,"Umstellen auf der Baustelle");
        Step(game,Kind.Barracks.Info().BuildTicks);
        Check(View().Own.Single(p=>p.Id==id).Rally==RallyMode.Defend,"Vorgabe Niemandsland");
        foreach (var kind in new[]{Kind.Infantry,Kind.Sniper,Kind.Flame,Kind.Pioneer})
            Check(game.Train(side,id,kind,kind==Kind.Infantry ? 5 : 1)==null,"Gemischte Ausbildung");
        Piece[] Group()=>View().Own.Where(p=>p.Id>id).ToArray();
        Step(game,220);
        var recruits = Group();
        Check(recruits.Length==8 && recruits.All(p=>p.Target==null && !map.Board.Trenches.Contains(p.Cell)
            && p.Cell.Distance(site) is >=2 and <=6 && p.Automatic is { Trench:false } post
            && post.DefendAt==(p.Kind==Kind.Pioneer ? null : site)), $"Verteidigung {map.Name} {side} "+
            string.Join(" ",recruits.Select(p=>$"{p.Kind}{p.Cell}>{p.Target}")));
        var guards = recruits.Where(p=>p.Kind!=Kind.Pioneer).ToArray();
        Check(guards.Select(p=>p.Cell).Distinct().Count()==7 && guards.Any(p=>p.Cell.Y<site.Y) &&
            guards.Any(p=>p.Cell.Y>site.Y),"Keine Verteilung um die Kaserne");
        var flame = guards.Single(p=>p.Kind==Kind.Flame);
        Check(guards.All(p=>p.Id==flame.Id || !p.Cell.Within(flame.Cell,2)),"Abstand bei Verteidigung");
        Check(game.Dismantle(side,id)==null,"Vorgeschobene Kaserne räumen");
        Place(game,side,Kind.Barracks,home with { Y=home.Y+2 });
        Step(game,80);
        Check(guards.All(g=>View().Own.Single(p=>p.Id==g.Id).Cell==g.Cell),"Rückmarsch nach Verlust der Kaserne");
    }

    public static void CheckExits()
    {
        int tested = 0;
        foreach (var map in Somme.Maps.Concat(Somme.TrenchMaps))
        foreach (var side in Enum.GetValues<Side>())
        {
            int step = Math.Sign(map.Base(side.Other()).X-map.Base(side).X);
            var front = map.Lines[(int)side].Front;
            foreach (var site in map.Board.Cells())
            {
                if (map.Terrain(site) is not ('.' or '=') || map.Zones.Any(z=>z.Cell==site))
                    continue;
                bool nearFront = front.Contains(site with { X=site.X-step }) || front.Contains(site with { X=site.X-2*step });
                if (!nearFront && !map.Zones.Any(z=>site.Within(z.Cell,Battle.ZoneRadius)))
                    continue;
                if (map.Headquarters(side).Within(site,Battle.BaseRadius))
                    continue;
                NarrowExit(map,side,site,5);
                NarrowExit(map,side,site,10);
                tested++;
            }
        }
        Check(tested>0,"Keine Standorte geprüft");
        Console.WriteLine($"Ausgänge an {tested} Standorten mit je 5 und 10 Trupps bestanden.");
    }

    private static void NarrowExit(Scenario map,Side side,Cell site,int count = 10)
    {
        var game = map.Drill(side);
        var line = map.Lines[(int)side];
        int id = Place(game,side,Kind.Barracks,site);
        string location = $"{map.Name} Grabenherrschaft={map.TrenchVictory} {side} {site} ×{count}";
        Check(game.Train(side,id,Kind.Infantry,count)==null,"Bestellung "+location);
        Piece[] Group()=>game.Observe(side).Own.Where(p=>p.Id>id).ToArray();
        int deadline = count*Kind.Infantry.Info().BuildTicks+17*Battle.TicksPerSecond;
        for (int tick=0;tick<deadline;tick++)
        {
            game.Advance();
            Check(Group().All(p=>p.Cell.Distance(site)<=6 && line.BeyondFront(p.Cell) &&
                !map.Board.Trenches.Contains(p.Cell)),"Umweg aus der Stellung "+location);
        }
        var guards = Group();
        Check(guards.Length==count && guards.All(p=>p.Target==null && p.Cell.Distance(site)>=2 &&
            p.Automatic?.DefendAt==site) && guards.Select(p=>p.Cell).Distinct().Count()==count,
            "Ausgang blockiert "+location);
    }

    private static void RallyOrders(Side side)
    {
        var game = Field(side);
        BattleView View()=>game.Observe(side);
        var rear = new Cell(3,5);
        var site = new Cell(14,7);
        int a = Place(game,side,Kind.Barracks,rear);
        int b = Place(game,side,Kind.Barracks,site);
        var snapshot = View();
        Check(snapshot.Own.Single(p=>p.Id==a).Rally==RallyMode.Trench &&
            snapshot.Own.Single(p=>p.Id==b).Rally==RallyMode.Defend,"Unabhängige Vorgaben");
        Check(game.SetRally(side.Other(),b,RallyMode.Trench)!=null &&
            game.SetRally(side,View().Own.First().Id,RallyMode.Defend)!=null &&
            game.SetRally(side,b,(RallyMode)99)!=null,"Ungültige Kasernenwahl");
        game.Paused = true;
        Check(game.SetRally(side,b,RallyMode.Trench)!=null,"Wechsel in Pause");
        game.Paused = false;
        game.Train(side,b,Kind.Infantry,2);
        int duration = Kind.Infantry.Info().BuildTicks;
        Step(game,duration-1);
        var queue = View().Training[b];
        Check(game.SetRally(side,b,RallyMode.Trench)==null && View().Training[b]==queue &&
            snapshot.Own.Single(p=>p.Id==b).Rally==RallyMode.Defend,"Laufende Ausbildung oder alte Ansicht verändert");
        game.Advance();
        Piece First()=>View().Own.Single(p=>p.Id==b+1);
        Check(First().Automatic is { Trench:true, DefendAt:null },"Wahl beim Ausrücken");
        Check(game.SetRally(side,b,RallyMode.Defend)==null && View().Own.Single(p=>p.Id==a).Rally==RallyMode.Trench,
            "Andere Kaserne umgestellt");
        Step(game,duration);
        Piece Second()=>View().Own.Single(p=>p.Id==b+2);
        Check(First().Automatic?.Trench==true && Second().Automatic?.DefendAt==site,
            "Wechsel wirkt rückwirkend oder wird in laufender Serie ignoriert");
        var saved = Second();
        Check(game.Command(side,[saved.Id],new(-1,5))!=null && Second()==saved,"Ungültiger Gegenbefehl");
        game.Order(side,[saved.Id],OrderKind.Stop);
        Check(Second() is { Automatic:null,Halted:true,Target:null },"Halt beendet Verteidigung nicht");
        game.SetRally(side,a,RallyMode.Defend);
        game.Train(side,a,Kind.Infantry);
        Step(game,duration);
        int id = View().Own.Max(p=>p.Id);
        Piece Third()=>View().Own.Single(p=>p.Id==id);
        Check(Third().Automatic?.DefendAt==rear,"Manuelle Wahl am HQ");
        game.SetAutonomy(side,Autonomy.Independent,[id]);
        Step(game,Battle.TicksPerSecond);
        Check(Third() is { Automatic:null,Duty.Kind:DutyKind.Zone },"Stufe 4 darf neue Ziele wählen");
        Place(game,side.Other(),Kind.Balloon,new(16,7));
        Check(game.Observe(side.Other()).Contacts.Single(p=>p.Id==b).Rally==null,"Fremde Kasernenwahl sichtbar");
    }

    private static void Spread(Scenario map,Side side)
    {
        var game = map.Drill(side);
        BattleView View()=>game.Observe(side);
        var home = map.Base(side);
        var start = View();
        var school = map.Board.Cells().Where(c=>Battle.PlacementError(start,Kind.Barracks,c)==null)
            .MinBy(c=>c.Distance(home with {Y=home.Y+2}));
        Check(game.Build(side,Kind.Barracks,school)==null,"Bau "+map.Name);
        Step(game,Kind.Barracks.Info().BuildTicks);
        int id = View().Own.Single(p=>p.Kind==Kind.Barracks).Id;
        Piece[] Group()=>View().Own.Where(p=>p.Id>id).ToArray();
        foreach (var (kind,count) in new[]{ (Kind.Infantry,5),(Kind.Sniper,3),(Kind.Flame,3),(Kind.Pioneer,2) })
            Check(game.Train(side,id,kind,count)==null,"Ausbildung");
        Step(game,Kind.Infantry.Info().BuildTicks);
        var first = Group().Single();
        Check(first.Cell.Distance(school)==1 && first.Automatic is {Trench:true} &&
            first.Target?.Y==home.Y,"Erster Platz vom HQ "+map.Name+" "+side);
        var join = first.Target;
        Step(game,550);
        var group = Group();
        var posted = group.Where(p=>p.Kind!=Kind.Pioneer).ToArray();
        var description = $"{map.Name} {side} " + string.Join(" ",group.Select(p=>$"{p.Kind}{p.Cell}>{p.Target}"));
        Check(posted.Length==11 && posted.All(p=>p.Automatic is {Trench:true} &&
            p.Target==null && map.Board.Trenches.Contains(p.Cell) &&
            (side==Side.Blue ? p.Cell.X>=(map.IsVillage ? 8 : 11) && p.Cell.X<map.Board.Width/2 : p.Cell.X>map.Board.Width/2)),"Vorderste Linie "+description);
        Check(posted[0].Cell==join && posted.Min(p=>p.Cell.Y)<6 && posted.Max(p=>p.Cell.Y)>25 &&
            posted.Select(p=>p.Cell.Y/8).Distinct().Count()==4,"Verteilung "+description);
        Check(group.Length==13 && group.Where(p=>p.Kind==Kind.Pioneer).All(p=>p.Automatic is {Trench:false} &&
            p.Target==null && p.Cell.Distance(school) is >=3 and <=4 &&
            !map.Board.Trenches.Contains(p.Cell)),"Pionierwarteplatz "+description);
        foreach (var flame in group.Where(p=>p.Kind==Kind.Flame))
            Check(View().Own.All(p=>p.Id==flame.Id || Math.Abs(p.Cell.X-flame.Cell.X)>1 ||
                Math.Abs(p.Cell.Y-flame.Cell.Y)>1),"Abstand "+description);
        Check(View().Own.Where(p=>p.Id<id).All(p=>p.Automatic==null),"Starttrupps");
        Step(game,80);
        Check(Group().Select(p=>p.Cell).SequenceEqual(group.Select(p=>p.Cell)),"Unruhe "+description);
    }

    // Three front positions, one support position and an opposing line.
    private static Battle Field(Side side)
    {
        var grid = Enumerable.Range(0,15).Select(_=>new string('.',31).ToCharArray()).ToArray();
        grid[7][2]='H';
        grid[7][28]='Q';
        grid[0][1]=grid[1][1]=grid[2][1]='A';
        grid[0][29]=grid[1][29]=grid[2][29]='D';
        grid[2][15]=grid[12][15]='*';
        grid[7][6]=grid[3][10]=grid[7][10]=grid[11][10]=grid[7][20]='L';
        grid[5][7]='#';
        if (side==Side.Gold)
            foreach (var row in grid)
                for (int x=0;x<row.Length;x++)
                    row[x]=row[x] switch {'A'=>'D','D'=>'A','H'=>'Q','Q'=>'H',_=>row[x]};
        return new Scenario("Verteilung","1916","Übung","Blau","Gold",
            grid.Select(row=>new string(row)).ToArray()).Drill(side);
    }

    private static void LongQueue(Side side)
    {
        var map = Somme.Beaumont;
        var game = map.Drill(side);
        var home = map.Base(side);
        var barracks = Place(game,side,Kind.Barracks,home with {Y=home.Y+2});
        game.Train(side,barracks,Kind.Infantry,38);
        Step(game,900);
        var group = game.Observe(side).Own.Where(p=>p.Id>barracks).ToArray();
        int front = group.Count(p=>map.Lines[(int)side].Front.Contains(p.Cell));
        int rear = group.Count(p=>map.Lines[(int)side].Rear.Contains(p.Cell));
        Check(group.Length==38 && front==32 && rear==(side==Side.Blue ? 6 : 0) &&
            group.All(p=>p.Target==null),$"Lange Reihe {side} {front} / {rear} "+string.Join(" ",group.Select(p=>$"{p.Cell}>{p.Target}")));
        if (side==Side.Gold)
        {
            // The whole line is occupied. A commanded squad still needs to
            // reach a ladder to leave and may only pass automatic guards.
            int id = group.Single(p=>p.Cell.Y==11 && p.Automatic is {Trench:true}).Id;
            Piece Squad()=>game.Observe(side).Own.Single(p=>p.Id==id);
            Check(!map.Board.Ladders.Contains(Squad().Cell),"Leitertest");
            game.Command(side,[id],new(map.Board.Width-8,11));
            for (int i=0;i<100;i++)
            {
                var cell = Squad().Cell;
                game.Advance();
                var own = game.Observe(side).Own;
                Check(TrafficChecks.SeparateStops(own,game.Tick),"Doppelbelegung am Ausstieg");
                if (map.Board.Trenches.Contains(cell) && !map.Board.Trenches.Contains(Squad().Cell))
                    Check(map.Board.Ladders.Contains(cell),"Graben ohne Leiter verlassen");
            }
            Check(Squad().Cell==new Cell(map.Board.Width-8,11) && Squad().Automatic==null,"Befehl im vollen Graben");
            var returning = game.Observe(side).Own.Single(p=>p.Cell.Y==22 && map.Board.Trenches.Contains(p.Cell));
            Piece Returning()=>game.Observe(side).Own.Single(p=>p.Id==returning.Id);
            var message = game.Order(side,[returning.Id],OrderKind.Retreat);
            Check(Returning().Withdrawing && map.Lines[(int)side].Front.Contains(Returning().Target ?? Returning().Cell),
                $"Rückzug im vollen Graben {message} {returning}");
            Step(game,210);
            Check(Returning().Automatic!=null && Returning().Assignment==null,"Rückzug abgeschlossen");
        }
    }

    private static void Access(Side side)
    {
        var game = Field(side);
        var school = Place(game,side,Kind.Barracks,new(3,5));
        int gap = -1;
        for (int y=0;y<game.Map.Board.Height;y++)
        {
            int id = Place(game,side,Kind.Wire,new(8,y));
            if (y==7) gap=id;
        }
        game.Train(side,school,Kind.Infantry);
        Step(game,70);
        Piece Guard()=>game.Observe(side).Own.Single(p=>p.Automatic!=null);
        Check(Guard().Cell==new Cell(6,7),"Hintere Linie bei gesperrtem Weg");
        Check(game.Dismantle(side,gap)==null,"Öffnung der Sperre");
        Step(game,70);
        Check(Guard().Cell==new Cell(10,7),"Vordere Linie nach Öffnung");
        int observer = Place(game,side.Other(),Kind.Balloon,new(14,7));
        Check(game.Observe(side.Other()).Contacts.Single(p=>p.Id==Guard().Id) is
            {Automatic:null,Target:null},"Fremde Reservierung sichtbar");
        game.Dismantle(side.Other(),observer);
        int guard = Guard().Id;
        game.Order(side,[guard],OrderKind.Advance,point:new(13,9));
        Step(game,100);
        Check(game.Observe(side).Own.Single(p=>p.Id==guard) is {Automatic:null,Target:null,
            Assignment:null,Cell.X:13,Cell.Y:9},"Kein Nachrücken nach beendetem Befehl");
    }

    private static void Damage(Side side)
    {
        var game = Field(side);
        var school = Place(game,side,Kind.Barracks,new(3,5));
        var post = Place(game,side,Kind.Field,new(5,7));
        game.Train(side,school,Kind.Infantry);
        game.Train(side,school,Kind.Pioneer);
        Step(game,80);
        Piece Guard()=>game.Observe(side).Own.Single(p=>p.Id>post && p.Kind==Kind.Infantry);
        Piece Pioneer()=>game.Observe(side).Own.Single(p=>p.Kind==Kind.Pioneer);
        Cell site = Guard().Cell;
        Check(site==new Cell(10,7) && game.Command(side,[post],site)==null,"Grabenbruch vorbereiten");
        Step(game,80);
        Check(game.Observe(side).Breaches.Contains(site) && Guard().Cell!=site &&
            Guard().Cell.X==10 && Guard().Automatic is {Trench:true},"Zerstörter Abschnitt");
        game.Command(side,[Pioneer().Id],new(13,9));
        Step(game,100);
        Check(Pioneer().Automatic==null && Pioneer().Cell==new Cell(13,9),"Pionierauftrag");
        game.Order(side,[Pioneer().Id],OrderKind.Retreat);
        Step(game,120);
        Check(Pioneer().Automatic is {AfterRetreat:true,Trench:true} && Pioneer().Target==null &&
            Pioneer().Cell.X==10 && !game.Observe(side).Breaches.Contains(Pioneer().Cell),
            "Pionier zieht sich trotz Kaserne in den intakten Frontgraben zurück");
    }

    private static void Capacity(Side side)
    {
        var game = Field(side);
        var a = Place(game,side,Kind.Barracks,new(3,5));
        var b = Place(game,side,Kind.Barracks,new(3,9));
        Piece[] Group()=>game.Observe(side).Own.Where(p=>p.Id>b).ToArray();
        game.Train(side,a,Kind.Infantry,3);
        game.Train(side,b,Kind.Infantry,3);
        Step(game,16);
        Check(Group().Length==2 && Group().All(p=>p.Target?.X==10) &&
            Group().Select(p=>p.Target).Distinct().Count()==2,"Gleichzeitige Reservierung");
        Step(game,135);
        Check(Group().Count(p=>p.Cell.X==10)==3 && Group().Count(p=>p.Cell==new Cell(6,7))==1 &&
            Group().Count(p=>p.Automatic is {Trench:false} && p.Cell.X<9 && p.Target==null)==2,"Volle Gräben");
        var freed = Group().First(p=>p.Cell.X==10);
        game.Command(side,[freed.Id],new(12,7));
        Step(game,100);
        Check(Group().Any(p=>p.Cell==freed.Cell && p.Id!=freed.Id) &&
            Group().Count(p=>p.Automatic is {Trench:true})==4 &&
            Group().Single(p=>p.Id==freed.Id) is {Automatic:null,Cell.X:12},"Lücke und manueller Befehl");
        Check(Group().All(p=>p.Cell.X!=20),"Fremden Graben besetzt");
        int left = Group().Single(p=>p.Automatic is {Trench:false}).Automatic!.BarracksId!.Value;
        game.Dismantle(side,left);
        Step(game,80);
        Check(Group().Single(p=>p.Automatic is {Trench:false}).Automatic!.BarracksId==(left==a ? b : a),
            "Ersatzkaserne");
    }

    private static void Control(Side side)
    {
        var game = Field(side);
        var anchor = new Cell(6,10);
        Place(game,side,Kind.Sandbags,anchor);
        var b = Place(game,side,Kind.Barracks,new(3,5));
        game.Train(side,b,Kind.Sniper);
        Step(game,24);
        int id = game.Observe(side).Own.Max(p=>p.Id);
        Piece Squad()=>game.Observe(side).Own.Single(p=>p.Id==id);
        var original = Squad();
        game.Paused=true;
        game.Order(side,[id],OrderKind.Stop);
        Step(game,12);
        game.Paused=false;
        Check(Squad()==original && game.Command(side,[id],new(-1,5))!=null && Squad()==original,"Abgelehnter Befehl");
        game.Order(side,[id],OrderKind.Stop);
        Step(game,50);
        Check(Squad() is {Automatic:null,Target:null} && Squad().Cell==original.Cell,"Halt bleibt aktiv");
        game.Order(side,[id],OrderKind.Retreat);
        var destination = Squad().Target;
        Check(destination==new Cell(10,7) && Squad().Automatic==null && Squad().Assignment?.Kind==OrderKind.Retreat,
            "Direkt zur vorderen Linie trotz näherer Sandsäcke");
        for (int i=0;i<80 && Squad().Automatic==null;i++) game.Advance();
        Check(Squad().Cell==destination && Squad().Automatic is {Trench:true},"Verteilung nach Rückzug");
        Step(game,100);
        Check(Squad().Cell==new Cell(10,7),"Rückkehr");
        game.Order(side,[id],OrderKind.Hold);
        Check(Squad().Automatic==null && Squad().Assignment?.Kind==OrderKind.Hold,"Halten");
        game.Order(side,[id],OrderKind.Retreat);
        game.Command(side,[id],new(7,5),occupy:true);
        Step(game,80);
        Check(Squad() is {Garrisoned:true,Automatic:null},"Abgebrochener Rückzug");
        game.Order(side,[id],OrderKind.Retreat);
        Step(game,100);
        Check(Squad().Automatic is {Trench:true} && !Squad().Garrisoned,"Rückzug aus dem Haus");
        game.SetPosture(side,[id],Posture.Prone);
        Check(Squad().Automatic==null,"Manuelle Haltung");
    }
}
