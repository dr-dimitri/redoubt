using Redoubt;

internal static class BunkerChecks
{
    private static void Check(bool ok,string detail)
    {
        if (!ok) throw new InvalidOperationException(detail);
    }

    private static Scenario Field(Side side)
    {
        var grid = Enumerable.Range(0,20).Select(_=>new string('.',110).ToCharArray()).ToArray();
        grid[10][1] = side==Side.Blue ? 'H' : 'Q';
        grid[10][100] = side==Side.Blue ? 'Q' : 'H';
        for (int x=1;x<=3;x++)
        {
            grid[0][x] = side==Side.Blue ? 'A' : 'D';
            grid[0][109-x] = side==Side.Blue ? 'D' : 'A';
        }
        grid[18][40] = grid[18][60] = '*';
        for (int y=4;y<=16;y++)
            grid[y][8] = y is 4 or 16 ? 'L' : '~';
        return new("Bunker","1916","Test","Blau","Gold",grid.Select(r=>new string(r)).ToArray());
    }

    private static int Place(Battle game,Side side,Kind kind,Cell cell)
    {
        game.Add(side,kind,cell,0);
        return game.Observe(side).Own.Single(p=>p.Cell==cell).Id;
    }

    private static void Until(Battle game,int tick)
    {
        for (int i=game.Tick;i<tick;i++)
            game.Advance();
        Check(game.Tick==tick,"Spielzeit");
    }

    public static void Run()
    {
        foreach (var side in Enum.GetValues<Side>())
        {
            foreach (var map in Somme.Maps)
            {
                var view = new Battle(map,practiceSide:side).Observe(side);
                var bases = map.Board.Cells().Where(c=>c.Within(map.Base(side),Battle.BaseRadius) &&
                    Battle.PlacementError(view,Kind.Heavy,c)==null).ToArray();
                var trenches = map.Board.Trenches.Where(c=>Battle.EnemyTrench(map,side,c)).ToArray();
                Check(trenches.Length>0 &&
                    trenches.All(t=>bases.Any(c=>Kind.Heavy.Info().Reaches(c,t))),$"Reichweite {map.Name} {side}");
                Check(map.Bunkers.Count(t=>trenches.Contains(t))>=3 && !map.Bunkers.Any(map.Board.Ladders.Contains),
                    $"Bunkerverteilung {map.Name} {side}");
            }
            var field = Field(side);
            Check(field.Bunkers.SetEquals([new(8,5),new(8,11)]),"Abstand der Eingänge");
            Protection(field,side);
            Visit(field,side,false);
            Visit(field,side,true);
            Range(field,side);
        }
        Console.WriteLine("Bunker, Ausstieg, Reichweite, HQ-Sperre und Dauerfeuer bestanden.");
    }

    private static void Protection(Scenario map,Side side)
    {
        var game = map.Create();
        var door = new Cell(8,11);
        var post = Place(game,side.Other(),Kind.Field,new(15,11));
        BattleView View()=>game.Observe(side);
        Check(!game.Observe(side.Other()).Visible(door) &&
            game.Command(side.Other(),[post],new(9,11))==null,"Unbekanntes Gebiet");
        Until(game,1+Battle.WarningTicks);
        Check(!View().BunkerHits.ContainsKey(door),"Flächentreffer zählt als direkter Treffer");
        Check(game.Command(side.Other(),[post],door)==null,"Bunker als Ziel");
        for (int n=1;n<=5;n++)
        {
            Until(game,1+n*Kind.Field.Info().Cooldown+Battle.WarningTicks);
            Check(View().BunkerHits[door]==n && !View().Breaches.Contains(door),$"Schutz nach Treffer {n}");
        }
        var id = Place(game,side,Kind.Sniper,door);
        Until(game,61+Battle.WarningTicks-1);
        Check(View().Own.Single(p=>p.Id==id).Underground(game.Tick),"Unterschlupf vor Einsturz");
        game.Advance();
        Check(View().BunkerHits[door]==6 && View().Breaches.Contains(door) &&
            View().Own.Single(p=>p.Id==id).Response?.Visit==null,"Einsturz beim sechsten Treffer");
        Until(game,71);
        Check(game.Observe(side.Other()).Own.Single(p=>p.Id==post).LastAttack==71,"Dauerfeuer nach Einsturz");
        game.StopBarrage(side.Other());
        Check(!map.Create().Observe(side).BunkerHits.Any(),"Schäden nach Neustart");
    }

    private static void Visit(Scenario map,Side side,bool approach)
    {
        var game = map.Create();
        var door = new Cell(8,11);
        int[] group = Enumerable.Range(10,4).Select(y=>Place(game,side,Kind.Infantry,new(8,y))).ToArray();
        // Isolate bunkers from the higher level's automatic spacing.
        Check(game.SetAutonomy(side,Autonomy.Protection,group)==null,"Schutz aktivieren");
        var enemy = side.Other();
        var gun = Place(game,enemy,Kind.Field,new(15,11));
        var second = Place(game,enemy,Kind.Field,new(15,12));
        Place(game,enemy,Kind.Balloon,new(15,10));
        Check(game.Command(enemy,[gun],door)==null && game.Command(enemy,[second],new(9,12))==null,
            "Bunkerwarnung");
        Piece[] Group()=>game.Observe(side).Own.Where(p=>group.Contains(p.Id)).ToArray();
        game.Advance();
        game.StopBarrage(enemy);
        Until(game,4);
        Check(Group().Count(p=>p.Underground(game.Tick))==3 && Group().Count(p=>p.Response?.Visit==null)==1 &&
            !game.Observe(enemy).Contacts.Any(p=>group.Take(3).Contains(p.Id)),"Kapazität oder Sicht unter Tage");
        Until(game,8);
        Check(Group().Take(3).All(p=>p.Health==p.Stats.Health),"Schaden im Bunker");
        if (approach)
        {
            Place(game,enemy,Kind.Infantry,new(19,5));
            game.Advance();
            Check(Group().Count(p=>p.Underground(game.Tick))==3,"Ausstieg vor Annäherung");
            Place(game,enemy,Kind.Infantry,new(18,5));
            game.Advance();
        }
        else
        {
            Until(game,41);
            Check(Group().Count(p=>p.Underground(game.Tick))==3,"Unter zehn Sekunden");
            Until(game,42);
            Check(Group().Count(p=>p.Underground(game.Tick))==2,"Ausstieg ab tatsächlichem Eintritt");
            Until(game,43);
        }
        Check(Group().All(p=>p.Response?.Visit==null && p.Assignment==null) &&
            Group().Select(p=>p.Cell).SequenceEqual(Enumerable.Range(10,4).Select(y=>new Cell(8,y))),
            "Ausstieg und Rückkehr");
    }

    private static void Range(Scenario map,Side side)
    {
        var game = map.Aligned();
        int id = Place(game,side,Kind.Heavy,new(16,10));
        var hq = map.Base(side.Other());
        var near = hq with { X=hq.X-1 };
        Piece Gun()=>game.Observe(side).Own.Single(p=>p.Id==id);
        Piece Base()=>game.Observe(side.Other()).Own.Single(p=>p.Kind==Kind.HQ);
        Check(Gun().Stats.Cost==630 && Gun().Stats.Reaches(Gun().Cell,hq) &&
            game.Command(side,[id],hq)!=null && !Battle.CanBombard(Gun(),map,hq),"Direkte HQ-Sperre");
        game.Order(side,[id],OrderKind.Barrage,point:hq);
        Check(Gun().Assignment==null && !game.Observe(side).Visible(near),"Unerlaubtes HQ-Ziel");
        Check(game.Command(side,[id],near)==null,"Fläche neben HQ");
        Until(game,120);
        Check(Gun().LastAttack==1 && Base().Health==Base().Stats.Health-Gun().Stats.Power/2,"Zeit und Flächenschaden");
        game.Advance();
        Check(Gun().LastAttack==121 && Gun().LastAim==near,"30 Sekunden Dauerfeuer");
        game.Order(side,[id],OrderKind.Stop);
        Place(game,side,Kind.Balloon,new(94,10));
        game.Order(side,[id],OrderKind.Attack);
        Until(game,245);
        Check(Gun().LastAttack==121 && Gun().Assignment==null,"Automatischer Angriff auf sichtbares HQ");

        // Select a deterministic scatter roll that moves the impact one tile right.
        int seed = Enumerable.Range(0,1000).First(s=>
        {
            var random = new Random(s ^ 0x564f);
            return random.Next(5)==3 && random.Next(5)==2;
        });
        game = new Battle(map,seed);
        id = Place(game,side,Kind.Heavy,new(24,10));
        game.Order(side,[id],OrderKind.Barrage,point:near);
        Check(game.Command(side,[id],hq)!=null && Gun().Target==near,"Abgelehntes Ziel ersetzt Auftrag");
        Until(game,1+Battle.WarningTicks);
        Check(Base().Health==Base().Stats.Health-2*Gun().Stats.Power,"Zufälliger HQ-Treffer durch Streuung");
    }
}
