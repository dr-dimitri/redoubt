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
        foreach (var side in Enum.GetValues<Side>())
        {
            foreach (var map in Somme.Maps)
                Spread(map,side);
            LongQueue(side);
            Capacity(side);
            Control(side);
            Access(side);
            Damage(side);
        }
        Console.WriteLine("Grabenverteilung, Abstand, Reserve, Nachrücken und Rückzug bestanden.");
    }

    private static void Spread(Scenario map,Side side)
    {
        var game = new Battle(map,practiceSide:side);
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
        return new Battle(new Scenario("Verteilung","1916","Übung","Blau","Gold",
            grid.Select(row=>new string(row)).ToArray()),practiceSide:side);
    }

    private static void LongQueue(Side side)
    {
        var map = Somme.Beaumont;
        var game = new Battle(map,practiceSide:side);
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
                Check(own.Select(p=>p.Cell).Distinct().Count()==own.Length,"Doppelbelegung am Ausstieg");
                if (map.Board.Trenches.Contains(cell) && !map.Board.Trenches.Contains(Squad().Cell))
                    Check(map.Board.Ladders.Contains(cell),"Graben ohne Leiter verlassen");
            }
            Check(Squad().Cell==new Cell(map.Board.Width-8,11) && Squad().Automatic==null,"Befehl im vollen Graben");
            var returning = game.Observe(side).Own.Single(p=>p.Cell.Y==22 && map.Board.Trenches.Contains(p.Cell));
            Piece Returning()=>game.Observe(side).Own.Single(p=>p.Id==returning.Id);
            var message = game.Order(side,[returning.Id],OrderKind.Retreat);
            Check(Returning().Assignment?.Kind==OrderKind.Retreat,$"Rückzug im vollen Graben {message} {returning}");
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
        Check(Pioneer().Automatic is {Trench:false} && Pioneer().Cell.Distance(new(3,5)) is 3 or 4,
            "Pionier nach Rückzug");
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
        Check(destination?.Distance(anchor) is 1 or 2 && Squad().Automatic==null,"Erst zur Befestigung");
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
