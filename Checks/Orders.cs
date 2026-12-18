using Redoubt;

internal static partial class Orders
{
    private static void Check(bool ok,string detail)
    {
        if (!ok) throw new InvalidOperationException(detail);
    }

    private static Scenario Field(Side side,int rival = 24,bool isolated = false)
    {
        var grid = Enumerable.Range(0,12).Select(_ => new string('.',31).ToCharArray()).ToArray();
        grid[5][3] = 'H';
        grid[5][27] = 'Q';
        grid[3][10] = grid[5][11] = grid[7][10] = 'A';
        grid[3][rival] = grid[8][28] = grid[10][29] = 'D';
        for (int x = rival+1; x<30; x++)
            grid[3][x] = '=';
        if (isolated)
        {
            // Only an enemy trench is present. The isolated sandbags must
            // still fall back to the HQ, never the opposing line.
            grid[1][17] = '~';
            for (int x=6; x<=8; x++)
            for (int y=4; y<=6; y++)
                if (x != 7 || y != 5)
                    grid[y][x] = 'T';
        }
        grid[9][12] = grid[9][20] = '*';
        if (side == Side.Gold)
            foreach (var row in grid)
                for (int x=0; x<row.Length; x++)
                    row[x] = row[x] switch { 'A'=>'D', 'D'=>'A', 'H'=>'Q', 'Q'=>'H', _=>row[x] };
        return new("Aufträge","1916","Test","Blau","Gold",grid.Select(r=>new string(r)).ToArray());
    }

    private static void Advance(Battle game,int ticks)
    {
        for (int i=0; i<ticks; i++)
            game.Advance();
    }

    public static void Check()
    {
        Diagonals();
        foreach (var side in Enum.GetValues<Side>())
        {
            Groups(side);
            Pursuit(side);
            AdvanceThroughContact(side);
            Patrol(side);
            GroupRoutes(side);
            Retreat(side);
            Loss(side);
            LargeGroup(side);
            Aircraft(side);
        }
        Console.WriteLine("Gruppen, Vorrücken, Patrouillen, Zielverfolgung, Rückzug und Halt bestanden.");
    }

    private static void Groups(Side side)
    {
        var session = new Session(Field(side).Create,side,Difficulty.Leicht);
        var match = session.Match;
        var ids = session.View.Own.Where(p=>p.Kind.Mobile()).Select(p=>p.Id).ToArray();
        int other = match.Observe(side.Other()).Own.First(p=>p.Kind.Mobile()).Id;
        session.Select([ids[0],ids[1],other],false);
        Check(session.StoreGroup(0) && session.Group(0).SetEquals(ids[..2]),"Fremde Einheit in Gruppe");
        session.Select([ids[1],ids[2]],false);
        Check(session.StoreGroup(1) && session.RecallGroup(0,true) && session.Selection.SetEquals(ids),
            "Überlappende Gruppen");
        session.Select([],false);
        Check(!session.StoreGroup(0) && session.RecallGroup(0) && session.Selection.SetEquals(ids[..2]),
            "Leere Gruppe überschreibt Auswahl");
        Check(!session.RecallGroup(5) && session.Selection.SetEquals(ids[..2]),"Leerer Platz löscht Auswahl");
        session.Select([ids[0]],false);
        Check(session.StoreGroup(1) && session.Group(1).SetEquals([ids[0]]),"Ersetzen");
        session.ClearGroup(1);
        Check(session.Selection.SetEquals([ids[0]]) && session.Group(1).Count==0,"Auflösen");
        Check(match.Build(side,Kind.Nest,new(4,4)) == null,"Testaufbau");
        int post = session.View.Own.Single(p=>p.Kind==Kind.Nest).Id;
        session.Select([post],false);
        Check(!session.StoreGroup(1),"Baustelle zugeordnet");
        Advance(match,Kind.Nest.Info().BuildTicks);
        session.Select([post,ids[0]],false);
        Check(session.StoreGroup(1) && session.Group(1).Count==2,"Stellung und Infanterie");
        session.Command(new(15,3));
        Check(session.View.Own.Single(p=>p.Id==ids[0]).Target==new Cell(15,3),"Stellung blockiert Marsch");
        session.Select([post],false);
        Check(session.DismantleSelected()==null && session.Group(1).SetEquals([ids[0]]),"Rückbau");
        match.Paused = true;
        session.ClearGroup(0);
        Check(!session.RecallGroup(0) && session.Group(0).Count==2,"Pause");
        session.Restart();
        Check(session.Selection.Count==0 && !session.RecallGroup(0) && !session.RecallGroup(1),"Neustart");
    }

    private static void Pursuit(Side side)
    {
        var game = Field(side,14).Create();
        Piece Troop() => game.Observe(side).Own.Single(p=>p.Kind==Kind.Infantry);
        Piece Rival() => game.Observe(side.Other()).Own.Single(p=>p.Kind==Kind.Infantry);
        int id = Troop().Id;
        game.Order(side,[id],OrderKind.Attack);
        Check(Troop().Assignment?.ReferenceId==Rival().Id && Troop().Target==Rival().Cell,"Feindwahl");
        Check(game.Observe(side.Other()).Contacts.Single(p=>p.Id==id).Assignment==null,"Auftrag verraten");
        game.Order(side.Other(),[Rival().Id],OrderKind.Retreat);
        game.Advance();
        Check(Troop().Target==Rival().Cell && Rival().Cell.X==15,"Ziel hat sich bewegt");
        Advance(game,44);
        Check(Troop().Target==null && Troop().Assignment==null && Troop().Cell.X<23,"Verdeckten Gegner verfolgt");
        var last = Troop().Cell;
        Advance(game,5);
        Check(Troop().Cell==last,"Kein Halt bei Sichtverlust");

        game = Field(side).Create();
        id = Troop().Id;
        var waypoint = new Cell(9,3);
        game.Command(side,[id],waypoint);
        game.Order(side,[id],OrderKind.Attack);
        Check(Troop().Target==waypoint && Troop().Assignment==null,"Verdecktes HQ angegriffen");
        game.Paused = true;
        game.Order(side,[id],OrderKind.Stop);
        Check(Troop().Target==waypoint,"Halt während Pause");
        game.Paused = false;
        game.Order(side,[id],OrderKind.Stop);
        Check(Troop().Target==null,"Halt");
    }

    private static void Retreat(Side side)
    {
        var game = Field(side).Create();
        Piece[] Group() => game.Observe(side).Own.Where(p=>p.Kind.GroundTroop()).ToArray();
        var ids = Group().Select(p=>p.Id).ToArray();
        Cell near = new(7,5), far = new(3,8);
        Check(game.Stage(side,Kind.Sandbags,near)==null && game.Build(side,Kind.Nest,far)==null,"Bau");
        int hq = game.Observe(side).Own.Single(p=>p.Kind==Kind.HQ).Id;
        game.Order(side,ids,OrderKind.Retreat);
        Check(Group().All(p=>p.Assignment?.ReferenceId==hq) && Group().Select(p=>p.Target).Distinct().Count()==3,
            "Unfertige Stellung oder gemeinsames Rückzugsziel");
        game.Order(side,ids,OrderKind.Stop);
        Advance(game,Kind.Nest.Info().BuildTicks);
        int post = game.Observe(side).Own.Single(p=>p.Cell==near).Id;
        game.Order(side,ids,OrderKind.Retreat);
        Check(Group().All(p=>p.Assignment?.ReferenceId==post) &&
            Group().Select(p=>p.Target).Distinct().Count()==3,"Nächste Stellung");
        Check(game.Dismantle(side,post)==null,"Stellungsverlust");
        game.Advance();
        int fallback = game.Observe(side).Own.Single(p=>p.Cell==far).Id;
        Check(Group().All(p=>p.Assignment?.ReferenceId==fallback),"Ersatzstellung");
        Advance(game,100);
        Check(Group().All(p=>p.Cell.Within(far,2) && p.Cell!=far && p.Target==null && p.Assignment==null) &&
            Group().Select(p=>p.Cell).Distinct().Count()==3,"Rückzug blockiert");
        game = Field(side,isolated:true).Create();
        Check(game.Stage(side,Kind.Sandbags,near)==null,"Blockierte Stellung");
        Advance(game,Kind.Sandbags.Info().BuildTicks);
        game.Order(side,ids,OrderKind.Retreat);
        Check(Group().All(p=>p.Assignment?.ReferenceId==hq),"Unerreichbare Stellung");
        game.Command(side,ids,new(16,3));
        Check(Group().All(p=>p.Assignment==null && p.Target==new Cell(16,3)),"Rückzug nicht ablösbar");
    }

    private static void Loss(Side side)
    {
        var session = new Session(Field(side.Other(),12).Create,side,Difficulty.Leicht);
        var game = session.Match;
        int id = session.View.Own.Single(p=>p.Kind==Kind.Infantry).Id;
        session.Select([id],false);
        Check(session.StoreGroup(0) && session.StoreGroup(5),"Doppelte Zuordnung");
        Advance(game,60);
        session.Step();
        Check(session.Group(0).Count==0 && session.Group(5).Count==0 && session.Selection.Count==0,"Verluste");
    }

    private static void LargeGroup(Side side)
    {
        var game = Field(side).Create();
        Advance(game,50);
        for (int y=2; y<=8; y++)
            Check(game.Stage(side,Kind.Infantry,new(7,y))==null,"Verstärkung");
        Advance(game,Kind.Infantry.Info().BuildTicks);
        Piece[] Group() => game.Observe(side).Own.Where(p=>p.Kind.GroundTroop()).ToArray();
        game.Order(side,Group().Select(p=>p.Id),OrderKind.Retreat);
        Check(Group().All(p=>p.Target!=null) && Group().Select(p=>p.Target).Distinct().Count()==10,
            "Zweite Reihe fehlt");
        Advance(game,120);
        var home = game.Map.Base(side);
        Check(Group().All(p=>p.Target==null && p.Cell.Within(home,4)),"Große Gruppe bleibt stecken");
    }

    private static void Aircraft(Side side)
    {
        var game = Field(side).Create();
        var site = new Cell(5,5);
        Check(game.Build(side,Kind.Airfield,site)==null,"Flugplatz");
        Advance(game,Kind.Airfield.Info().BuildTicks);
        Check(game.Build(side,Kind.Biplane,site)==null,"Ausbildung");
        Advance(game,Kind.Biplane.Info().BuildTicks+18);
        Piece Plane() => game.Observe(side).Own.Single(p=>p.Kind==Kind.Biplane);
        Check(Plane().Target==null && Plane().Flight?.Phase==FlightPhase.Parked,"Startbereitschaft");
        Check(game.Command(side,[Plane().Id],game.Map.Zones.First().Cell)==null,"Kein Flugziel");
        Advance(game,18);
        game.Order(side,[Plane().Id],OrderKind.Retreat);
        Advance(game,80);
        Check(Plane().Flight?.Phase==FlightPhase.Parked,"Rückflug");
    }
}
