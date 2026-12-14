using Redoubt;

internal static class ProductionChecks
{
    private const Side Owner = Side.Blue;

    private static void Check(bool success, string detail)
    {
        if (!success) throw new Exception("Produktion · "+detail);
    }

    private static Battle Course(bool unlimited = true)
    {
        var grid = Enumerable.Range(0,17).Select(_=>new string('.',35).ToCharArray()).ToArray();
        for (int i=0;i<3;i++)
        {
            grid[i][1]='A';
            grid[i][33]='D';
        }
        foreach (var row in grid) row[12]=row[22]='~';
        grid[7][12]=grid[7][22]='L';
        grid[7][8]=grid[8][8]='O';
        grid[3][16]=grid[13][18]='*';
        grid[8][2]='H';
        grid[8][32]='Q';
        var map = new Scenario("Test","1916","Übung","Blau","Gold",grid.Select(r=>new string(r)).ToArray());
        return new Battle(map,1916,unlimited,map.Starts.Where(s=>s.Kind==Kind.HQ));
    }

    private static void Step(Battle game, int ticks)
    {
        for (int i=0;i<ticks;i++) game.Advance();
    }

    internal static void Run()
    {
        Check(Kind.Infantry.Info().Cost==28 && Kind.Factory.Info() is {Cost:180,Seconds:12},"Kosten");
        foreach (var map in Somme.Maps.Concat(Somme.TrenchMaps))
        foreach (var side in Enum.GetValues<Side>())
        {
            var match = new Battle(map,1916,true,map.Starts);
            BattleView View()=>match.Observe(side);
            var view = View();
            var site = map.Board.Cells().Where(c=>Battle.PlacementError(view,Kind.Factory,c)==null &&
                Battle.Exits(Footprint.Site(Kind.Factory,c)).All(n=>Battle.PlacementError(view,Kind.Nest,n)==null))
                .MinBy(c=>c.Distance(map.Base(side)));
            Check(match.Build(side,Kind.Factory,site)==null,"Bau auf "+map.Name);
            var factory = View().Own.Single(p=>p.Kind==Kind.Factory);
            Check(factory.Area.Cells().Count()==4 && factory.Area.Cells().All(c=>
                Battle.PlacementError(View(),Kind.Nest,c)==Battle.OccupiedSite),"Vier Baufelder");
            Step(match,47);
            Check(match.Train(side,factory.Id,Kind.Light)!=null,"Produktion vor Fertigstellung");
            match.Advance();
            Check(match.Train(side,factory.Id,Kind.Infantry)!=null && match.Build(side,Kind.Light,new(0,0))!=null &&
                match.Build(side,Kind.Light,factory.Area.Opposite)==null && match.Train(side,factory.Id,Kind.Field)==null &&
                match.Train(side,factory.Id,Kind.Heavy)==null,"Zuordnung");
            Step(match,Kind.Light.Info().BuildTicks);
            var light = View().Own.Single(p=>p.Kind.Artillery());
            Check(light.Kind==Kind.Light && light.RollFrom==site && Battle.Exits(factory.Area).Contains(light.Cell) &&
                light.InTransit(match.Tick) && View().Training[factory.Id].Current==Kind.Field,"Ausfahrt und Reihenfolge");
            Step(match,440);
            var guns = View().Own.Where(p=>p.Kind.Artillery()).ToArray();
            var line = map.Lines[(int)side];
            Check(guns.Length==3 && guns.All(g=>!g.InTransit(match.Tick) && g.Assignment==null &&
                line.Front.Concat(line.Rear).Any(t=>Enumerable.Range(1,3).Any(d=>line.Behind(t,d)==g.Cell))) &&
                guns.Max(p=>line.Lane(p.Cell))-guns.Min(p=>line.Lane(p.Cell))>=10,
                $"Aufstellung {map.Name} {side} {string.Join(' ',guns.Select(g=>g.Cell))}");
        }
        Factory();
        Orders();
        Lines();
        Aircraft();
        Console.WriteLine("Fabriken, Ausfahrt, Fahrwege, Baulinien und Ersatzflugzeug bestanden.");
    }

    private static void Factory()
    {
        var match = Course(false);
        BattleView View()=>match.Observe(Owner);
        match.Add(Owner,Kind.Nest,new(5,8),0);
        Check(match.Build(Owner,Kind.Factory,new(4,7))!=null && View().Supply==Battle.StartingSupply,"Überlappung");
        Cell site = new(3,5);
        Check(match.Build(Owner,Kind.Factory,site)==null && View().Supply==160,"Fabrikpreis");
        Step(match,48);
        var works = View().Own.Single(p=>p.Kind==Kind.Factory);
        foreach (var exit in Battle.Exits(works.Area)) match.Add(Owner,Kind.Nest,exit,0);
        Check(match.Train(Owner,works.Id,Kind.Field)==null && View().Supply==65,"Stückpreis");
        Step(match,Kind.Field.Info().BuildTicks);
        Check(View().Training[works.Id].ReadyAt==match.Tick && !View().Own.Any(p=>p.Kind.Artillery()),"Blockiertes Tor");
        var gate = View().Own.Single(p=>p.Cell==new Cell(4,7));
        match.Dismantle(Owner,gate.Id);
        match.Advance();
        Check(View().Own.Single(p=>p.Kind==Kind.Field).Cell==gate.Cell && View().Supply==110,"Freie Ausfahrt");
        match.Train(Owner,works.Id,Kind.Heavy);
        Check(View().Training[works.Id].ReadyAt==null && match.Dismantle(Owner,works.Id)==null &&
            View().Training.Count==0 && View().Own.Any(p=>p.Kind==Kind.Field),"Rückbau");

        var damaged = Course();
        damaged.Add(Owner,Kind.Factory,site,0,1);
        damaged.Add(Owner.Other(),Kind.Nest,new(6,6),0);
        damaged.Build(Owner,Kind.Light,site);
        damaged.Advance();
        var lost = damaged.Observe(Owner);
        Check(lost.Training.Count==0 && works.Area.Cells().All(c=>lost.WreckAt(c)?.Kind==Kind.Factory) &&
            damaged.Build(Owner,Kind.Nest,works.Area.Opposite)==null && damaged.Observe(Owner).WreckAt(site)==null,
            "Fabrikruine oder Überbau auf einem Teilfeld");
    }

    private static void Orders()
    {
        var match = Course();
        var session = new Session(()=>match,Owner,Difficulty.Normal);
        Cell start = new(6,7), end = new(10,7), edge = new(9,7);
        match.Add(Owner,Kind.Field,start,0);
        Piece Gun()=>session.View.Own.Single(p=>p.Kind==Kind.Field);
        session.Select([Gun().Id],false);
        Check(session.View.InTerritory(edge),"Baubereich im Stand");
        foreach (var blocked in new Cell[]{new(12,7),new(8,7),new(13,7)})
        {
            session.Command(blocked);
            Check(Gun().Assignment==null && Gun().Target==null,"Graben oder Trichter überfahren");
        }
        session.Command(end);
        Check(Gun().Assignment is GunMove && !session.View.InTerritory(edge),"Rechtsklick oder Baubereich");
        var previous = start;
        for (int i=0;i<100 && Gun().InTransit(match.Tick);i++)
        {
            match.Advance();
            var gun = Gun();
            if (previous==gun.Cell) continue;
            Check(!match.Map.RoughGround.Contains(gun.Cell) && gun.MoveAt-match.Tick==2*match.Map.TravelTicks(previous,gun.Cell)
                && gun.LastAim==null,"Fahrt und Tempo");
            previous=gun.Cell;
        }
        Check(Gun().Cell==end && session.View.InTerritory(new(11,7)),"Ankunft");
        session.Command(new(10,8));
        match.Advance();
        int arrival = Gun().MoveAt;
        match.Order(Owner,[Gun().Id],OrderKind.Barrage,point:new(15,8));
        Step(match,arrival-match.Tick-1);
        Check(Gun().LastAim==null && Gun().InTransit(match.Tick),"Feuer während der Fahrt");
        match.Advance();
        Check(Gun().LastAttack==arrival && Gun().Cell==new Cell(10,8),"Feuer nach Ankunft");
    }

    private static void Lines()
    {
        var match = Course(false);
        BattleView View()=>match.Observe(Owner);
        Cell start = new(0,5), end = new(4,10);
        var path = Battle.ConstructionPath(start,end);
        Check(path.SequenceEqual(Battle.ConstructionPath(end,start).Reverse()) &&
            path.Zip(path.Skip(1)).All(pair=>pair.First.Distance(pair.Second)==1),"Lückenlose Diagonale");
        Check(match.Build(Owner,Kind.Wire,start)!=null && match.OrderLine(Owner,Kind.Wire,start,start)!=null &&
            match.OrderLine(Owner,Kind.Wire,start,end)!=null && View().Supply==340,"Ungültige Linie");
        match.Build(Owner,Kind.Airfield,new(5,8));
        match.Build(Owner,Kind.Factory,new(2,5));
        Cell first = new(0,6), last = new(0,10);
        Check(match.OrderLine(Owner,Kind.Sandbags,first,last)==null && View().Supply==10 &&
            View().Lines.Single().Next==0 && match.Observe(Owner.Other()).Lines.Count==0,"Wartende Linie");
        match.Add(Owner,Kind.Infantry,new(0,7),0);
        Step(match,20);
        Check(View().Supply==0 && View().Own.Single(p=>p.Kind==Kind.Sandbags).Cell==first,"Baubeginn");
        Step(match,12);
        Check(View().Lines.Single().Next==2 && View().Supply==15,"Belegung überspringen");
        Step(match,16);
        Check(View().Supply==0 && View().Own.Any(p=>p.Kind==Kind.Sandbags && p.Cell==new Cell(0,8)),"Weiterbau");
        var game = Course();
        game.Add(Owner,Kind.Nest,new(8,4),0);
        game.OrderLine(Owner,Kind.Wire,new(10,5),new(4,5));
        game.Dismantle(Owner,game.Observe(Owner).Own.Single(p=>p.Kind==Kind.Nest).Id);
        Step(game,40);
        var wire = game.Observe(Owner).Own.Where(p=>p.Kind==Kind.Wire).ToArray();
        Check(wire.Length==4 && wire.All(p=>p.Cell.X<=6 || p.Cell.X==10),"Gebietsverlust");
    }

    private static void Aircraft()
    {
        var match = Course();
        Cell field = new(4,8);
        match.Add(Owner,Kind.Airfield,field,0);
        match.Add(Owner,Kind.Biplane,field,0,1);
        match.Add(Owner.Other(),Kind.Nest,new(10,8),0);
        var plane = match.Observe(Owner).Aircraft(field)!;
        match.Command(Owner,[plane.Id],new(16,8));
        Step(match,35);
        Check(match.Observe(Owner).Aircraft(field)==null && match.Build(Owner,Kind.Biplane,field)==null &&
            match.Build(Owner,Kind.Biplane,field)!=null,"Ersatz nach Abschuss");

        var damaged = Course();
        damaged.Add(Owner,Kind.Airfield,field,0,1);
        damaged.Add(Owner,Kind.Biplane,field,0);
        int id = damaged.Observe(Owner).Aircraft(field)!.Id;
        damaged.Command(Owner,[id],new(16,8));
        Step(damaged,22);
        Check(damaged.Observe(Owner).Aircraft(field)?.Flight?.OnMission==true,"Flug vor Platzverlust");
        damaged.Add(Owner.Other(),Kind.Nest,new(4,5),0);
        var opponent = damaged.Observe(Owner.Other()).Own.Single(p=>p.Kind==Kind.Nest);
        Check(damaged.Command(opponent.Side,[opponent.Id],field)==null,"Heimatplatz im Test nicht erreichbar");
        Step(damaged,5);
        var lost = damaged.Observe(Owner);
        Check(lost.WreckAt(field)?.Kind==Kind.Airfield && lost.Aircraft(field)==null,
            "Flugzeug nach Zerstörung des Heimatplatzes");
    }
}
