using Redoubt;

internal static class PositionOrders
{
    private static void Require(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException(detail);
    }

    private static Battle Field(Side side, Action<char[][]>? terrain = null, int rival = 26)
    {
        var grid = Enumerable.Range(0,13).Select(_ => new string('.',32).ToCharArray()).ToArray();
        grid[4][3]='H';
        grid[5][28]='Q';
        grid[4][10]=grid[6][10]=grid[8][10]='A';
        grid[4][rival]=grid[8][27]=grid[10][27]='D';
        grid[3][14]=grid[9][20]='*';
        terrain?.Invoke(grid);
        if (side==Side.Gold)
            foreach (var row in grid)
                for (int i=0; i<row.Length; i++)
                    row[i] = row[i] switch { 'A'=>'D', 'D'=>'A', 'H'=>'Q', 'Q'=>'H', _=>row[i] };
        return new Scenario("Aufträge","1916","Übung","Blau","Gold",grid.Select(r=>new string(r)).ToArray()).Aligned();
    }

    private static Piece Soldier(Battle game, Side side) =>
        game.Observe(side).Own.Single(p=>p.Kind==Kind.Infantry);

    private static void Advance(Battle game, int ticks)
    {
        for (int i=0; i<ticks; i++) game.Advance();
    }

    public static void Check()
    {
        foreach (var side in Enum.GetValues<Side>())
        {
            Hold(side);
            PioneerGuard(side);
            Shelters(side);
            OccupiedHouse(side);
            LostShelter(side);
            Zones(side);
            BlockedZone(side);
        }
        Console.WriteLine("Stellung halten, Deckung und Kontrollzonen bestanden.");
    }

    private static void Hold(Side side)
    {
        var game = Field(side,rival:13);
        var troop = Soldier(game,side);
        var rival = Soldier(game,side.Other());
        game.Order(side,[troop.Id],OrderKind.Attack);
        game.Order(side,[troop.Id],OrderKind.Hold);
        game.Advance();
        Require(Soldier(game,side.Other()).Health<rival.Health && Soldier(game,side).Firing(game.Tick),
            "Keine selbstständige Verteidigung");
        game.Order(side.Other(),[rival.Id],OrderKind.Retreat);
        Advance(game,18);
        var guard = Soldier(game,side);
        Require(guard.Assignment?.Kind==OrderKind.Hold && guard.Target==null && guard.Cell==troop.Cell &&
            game.Observe(side).Stance(guard)==Posture.Kneel,"Gegner verfolgt");
        game.Paused=true;
        game.Order(side,[troop.Id],OrderKind.Capture);
        Require(Soldier(game,side)==guard,"Auftrag in Pause geändert");
        game.Paused=false;
        game.Order(side,[troop.Id],OrderKind.Stop);
        Require(Soldier(game,side).Assignment==null,"Halt beendet Stellung halten nicht");
        game.Order(side,[troop.Id],OrderKind.Hold);
        game.Command(side,[troop.Id],new(9,4));
        game.Advance();
        Require(Soldier(game,side).Cell==new Cell(9,4),"Neue Bewegung gesperrt");
    }

    private static void PioneerGuard(Side side)
    {
        var game = Field(side);
        var site = new Cell(6,2);
        var post = new Cell(6,1);
        Piece Crew() => game.Observe(side).Own.Single(p=>p.Kind==Kind.Pioneer);
        Require(game.Build(side,Kind.Balloon,site)==null && game.Stage(side,Kind.Pioneer,post)==null,
            "Testaufbau Pionier");
        Advance(game,Kind.Balloon.Info().BuildTicks);
        // Start within reach of both the balloon and the defending pioneer.
        game.Add(side.Other(),Kind.Infantry,new(7,1),0);
        int enemy = game.Observe(side.Other()).Own.Single(p=>p.Cell==new Cell(7,1)).Id;
        game.Command(side.Other(),[enemy],site);
        Advance(game,6);
        Require(Crew().Repairing!=null,"Reparatur vor Stellungsbefehl fehlt");
        game.Order(side,[Crew().Id],OrderKind.Hold);
        int start = game.Tick;
        Advance(game,6);
        Require(Crew().Cell==post && Crew().LastAttack>start,"Pionier verteidigt sich nicht");
    }

    private static void OccupiedHouse(Side side)
    {
        var game = Field(side,g=>{g[4][13]='#'; g[0][10]='O';},rival:14);
        var house = new Cell(13,4);
        int id = Soldier(game,side).Id;
        game.Order(side,[id],OrderKind.Cover);
        Require(Soldier(game,side).Target==house,"Freies Haus übergangen");
        game.Command(side.Other(),[Soldier(game,side.Other()).Id],house,occupy:true);
        game.Advance();
        Require(Soldier(game,side.Other()).Garrisoned && !Soldier(game,side).Entering &&
            Soldier(game,side).Target==new Cell(10,0),"Kein Ersatz nach fremdem Einzug");
        game.Order(side,[id],OrderKind.Cover);
        Require(Soldier(game,side).Target==new Cell(10,0),"Besetztes Haus erneut gewählt");
    }

    private static void Shelters(Side side)
    {
        var game = Field(side,g=>{
            g[4][12]='#'; g[6][12]='O'; g[8][12]='~'; g[8][13]='L';
        });
        Piece[] Group() => game.Observe(side).Own.Where(p=>p.Kind.GroundTroop()).ToArray();
        var ids = Group().Select(p=>p.Id).ToArray();
        var house = new Cell(12,4);
        int hp = game.Observe(side).Houses[house];
        game.Order(side,ids,OrderKind.Cover);
        Require(Group().All(p=>p.Target==new Cell(12,p.Cell.Y)) && Soldier(game,side).Entering,"Deckungswahl");
        Advance(game,14);
        Require(Soldier(game,side).Garrisoned && game.Observe(side).Houses[house]==hp &&
            Group().All(p=>p.Cell.X==12 && p.Assignment?.Kind==OrderKind.Hold && p.Target==null),
            "Gebäude oder Deckung verfehlt");
        game.Order(side,ids,OrderKind.Cover);
        Advance(game,7);
        Require(Group().All(p=>p.Cell.X==12),"Deckung verlassen");

        game = Field(side,g=>{ g[4][11]='T'; g[4][12]='O'; g[1][10]='L'; });
        game.Order(side,[ids[0]],OrderKind.Cover);
        Require(Soldier(game,side).Target==new Cell(10,1),"Luftlinie statt begehbarem Weg");

        game = Field(side,g=>{ g[5][10]='#'; g[7][10]='O'; g[9][10]='L'; });
        game.Order(side,ids,OrderKind.Cover);
        Require(Group().Select(p=>p.Target).Distinct().Count()==3 && Group().Count(p=>p.Entering)==1,
            "Doppelte Reservierung");
        Advance(game,8);
        Require(Group().All(p=>game.Observe(side).Cover(p.Cell)),"Gemeinsames Ziel blockiert");
        game = Field(side);
        game.Command(side,[ids[0]],new(8,4));
        game.Order(side,[ids[0]],OrderKind.Cover);
        Require(Soldier(game,side).Target==new Cell(8,4),"Fehlende Deckung löscht laufenden Auftrag");
    }

    private static void LostShelter(Side side)
    {
        foreach (var terrain in new[] {'#','~'})
        {
            var game = Field(side,g=>{ g[4][12]=terrain; g[1][10]='O'; });
            var target = new Cell(12,4);
            var kind = terrain=='#' ? Kind.Heavy : Kind.Light;
            game.Add(side,kind,new(kind==Kind.Heavy ? 2 : 7,4),kind.Info().BuildTicks);
            Advance(game,kind.Info().BuildTicks);
            var post = game.Observe(side).Own.Single(p=>p.Kind==kind);
            var id = Soldier(game,side).Id;
            game.Command(side,[post.Id],target);
            Advance(game,Battle.WarningTicks);
            game.Order(side,[id],OrderKind.Cover);
            Require(Soldier(game,side).Target==target,"Erstes Deckungsziel");
            game.Advance();
            var view = game.Observe(side);
            Require((terrain=='#' ? view.Ruin(target) : view.Breaches.Contains(target)) &&
                Soldier(game,side).Target==new Cell(10,1),$"Deckungsverlust ohne Ersatz {terrain} {Soldier(game,side)}");
            Advance(game,25);
            Require(Soldier(game,side).Cell==new Cell(10,1),"Ersatzplatz verfehlt");
        }
    }

    private static void Zones(Side side)
    {
        var game = Field(side);
        Piece[] Group() => game.Observe(side).Own.Where(p=>p.Kind.GroundTroop()).ToArray();
        var ids = Group().Select(p=>p.Id).ToArray();
        game.Order(side,ids,OrderKind.Capture);
        Require(Group().All(p=>p.Assignment is {Kind:OrderKind.Capture,ReferenceId:0}) &&
            Group().Select(p=>p.Target).Distinct().Count()==3,"Gemeinsame automatische Zielwahl");
        Advance(game,60);
        Require(game.Observe(side).Control[0]==side && Group().All(p=>p.Assignment?.Kind==OrderKind.Hold),
            "Zone A nicht gesichert");
        game.Order(side,[ids[0]],OrderKind.Capture);
        Require(Soldier(game,side).Assignment?.ReferenceId==1,"Eigene Zone gewählt");
        Advance(game,70);
        Require(game.Observe(side).Control.All(owner=>owner==side),"Zone B nicht gesichert");
        var before = Soldier(game,side);
        game.Order(side,[ids[0]],OrderKind.Capture);
        game.Order(side,[ids[0]],OrderKind.Capture,5);
        Require(Soldier(game,side)==before,"Ungültiges Ziel überschreibt Auftrag");
        game.Order(side,[ids[0]],OrderKind.Capture,0);
        Require(Soldier(game,side).Assignment?.ReferenceId==0,"Gezieltes Verstärken");

        game = Field(side,rival:14);
        Require(game.Observe(side).Control[0]==side.Other(),"Gegnerische Zone fehlt");
        game.Order(side,ids,OrderKind.Capture);
        Require(Group().All(p=>p.Assignment?.ReferenceId==0),"Gegnerische Zone übersprungen");
        Advance(game,85);
        Require(game.Observe(side).Control[0]==side,"Umkämpfte Zone nicht übernommen");
    }

    private static void BlockedZone(Side side)
    {
        var game = Field(side,g=>{g[3][14]='.'; g[4][6]='*';});
        foreach (var site in new Cell[] {new(5,4),new(7,4),new(6,3),new(6,5)})
            Require(game.Stage(side,Kind.Wire,site)==null,"Absperrung");
        Advance(game,Kind.Wire.Info().BuildTicks);
        game.Order(side,[Soldier(game,side).Id],OrderKind.Capture);
        Require(Soldier(game,side).Assignment?.ReferenceId==1,"Unerreichbare Zone gewählt");
    }
}
