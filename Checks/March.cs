using Redoubt;

internal static partial class Orders
{
    private static void Diagonals()
    {
        Cell start = new(1,1), goal = new(4,4);
        Cell[] direct = [new(2,2),new(3,3),goal];
        var board = new Board(6,6,[]);
        var empty = new HashSet<Cell>();
        Check(board.Route(start,goal)!.SequenceEqual(direct), "Diagonale fehlt");
        Check(board.WeightedRoute(start,goal,empty,empty,_=>0)!.SequenceEqual(direct), "Gewichtete Diagonale");
        foreach (var corner in new Cell[] { new(1,2), new(2,1) })
        {
            var wall = new Board(6,6,[corner]);
            Check(wall.Route(start,goal) is {Length:>3} &&
                board.Route(start,goal,new HashSet<Cell>{corner}) is {Length:>3}, "Ecke geschnitten");
            Check(board.WeightedRoute(start,goal,new HashSet<Cell>{corner},empty,_=>0) is {Length:>3},
                "Gewichteter Weg durch belegte Ecke");
        }
        var closed = new Board(3,3,[new(0,1),new(1,0)]);
        Check(closed.Route(new(0,0),start)==null,"Zwischen gesperrten Feldern hindurchgelaufen");
        var trench = new Board(6,6,[],[new(1,2)]);
        Check(trench.Route(start,goal) is {Length:>3}, "Grabenkante übersprungen");
        var house = new Board(6,6,[goal]);
        Check(house.Route(start,goal,enterHouse:true) is {Length:4} path && path[^2].Distance(goal)==1,
            "Haus diagonal betreten");
        Check(house.Route(goal,start,leaveHouse:true) is {Length:4} back && back[0].Distance(goal)==1,
            "Haus diagonal verlassen");
        foreach (var kind in Roster.Menu.Where(k=>k.GroundTroop()))
        {
            var game = Field(Side.Blue).Create();
            game.Add(Side.Blue,kind,start,0);
            var unit = game.Observe(Side.Blue).Own.Single(p=>p.Cell==start);
            Piece Current()=>game.Observe(Side.Blue).Own.Single(p=>p.Id==unit.Id);
            Check(game.Command(Side.Blue,[unit.Id],goal)==null,"Diagonaler Befehl");
            game.Advance();
            Check(Current().Cell==direct[0] && Current().MoveAt==game.Tick+4,$"Diagonales Tempo {kind}");
            Advance(game,8);
            Check(Current().Cell==goal,$"Diagonales Ziel {kind}");
        }
    }

    private static void AdvanceThroughContact(Side side)
    {
        var game = Field(side,15).Create();
        Piece Troop() => game.Observe(side).Own.Single(p => p.Kind == Kind.Infantry);
        var goal = new Cell(19,3);
        int id = Troop().Id;
        game.Order(side,[id],OrderKind.Advance,point:goal);
        Advance(game,12);
        var halted = Troop();
        Check(halted.Cell == new Cell(12,3) && halted.Firing(game.Tick) && halted.Target == goal &&
            halted.Assignment?.Kind == OrderKind.Advance,"Marschziel oder Zwischenhalt fehlt");
        var seen = game.Observe(side.Other()).Contacts.Single(p=>p.Id==id);
        Check(seen.Target == null && seen.Assignment == null,"Marschroute verraten");
        Advance(game,80);
        Check(Troop().Cell==goal && Troop().Target==null && Troop().Assignment==null,
            "Marsch nach Kontakt nicht beendet");

        game = Field(side,13).Create();
        int other = game.Observe(side.Other()).Own.Single(p=>p.Kind==Kind.Infantry).Id;
        var start = Troop().Cell;
        var away = new Cell(6,3);
        game.Order(side,[id],OrderKind.Advance,point:away);
        game.Advance();
        Check(Troop().Cell==start && Troop().Firing(game.Tick),"Erster Schritt trotz Kontakt");
        game.Order(side.Other(),[other],OrderKind.Retreat);
        Advance(game,20);
        Check(Troop().Cell==away,"Gegner abseits des Marschziels verfolgt");
    }

    private static void Patrol(Side side)
    {
        var game = Field(side,isolated:true).Create();
        Piece Troop() => game.Observe(side).Own.Single(p=>p.Kind==Kind.Infantry);
        int id = Troop().Id;
        Cell a = new(9,3), b = new(14,3);
        game.Order(side,[id],OrderKind.Patrol,point:a,end:b);
        var before = Troop();
        Check(before.Target==a && before.Assignment is MarchOrder {Kind: OrderKind.Patrol},"Anmarsch fehlt");
        Cell pit = game.Map.Board.Trenches.Single();
        Check(game.Map.Board.Route(a,pit)!=null && Battle.PatrolPath(game.Observe(side),a,pit)==null,
            "Einbahnweg in der Vorschau");
        foreach (var invalid in new[] {a, new Cell(6,4), new(7,5), new(-1,4), new(3,5), pit})
        {
            game.Order(side,[id],OrderKind.Patrol,point:a,end:invalid);
            Check(Troop()==before,"Ungültige Route hat Auftrag ersetzt");
        }
        game.Paused = true;
        game.Order(side,[id],OrderKind.Advance,point:b);
        game.Advance();
        Check(Troop()==before && game.Tick==0,"Patrouille während Pause");
        game.Paused = false;
        int visits = 0;
        for (int tick=0; tick<92; tick++)
        {
            var old = Troop().Cell;
            game.Advance();
            var unit = Troop();
            if (unit.Cell == old || unit.Cell != a && unit.Cell != b)
                continue;
            Check(unit.Cell==(visits%2==0 ? a : b) && unit.Target==(unit.Cell==a ? b : a),
                "Patrouille in falscher Richtung");
            visits++;
        }
        Check(visits>=6,"Patrouille nicht wiederholt");
        var cell = Troop().Cell;
        game.Order(side,[id],OrderKind.Stop);
        Advance(game,18);
        Check(Troop().Cell==cell && Troop().Assignment==null && Troop().Target==null,"Halt übergangen");
        game.Order(side,[id],OrderKind.Patrol,point:cell,end:new(12,1));
        Check(Troop().Target==new Cell(12,1),"Start am Standort");
        game.Command(side,[id],new(10,2));
        Advance(game,32);
        Check(Troop().Assignment==null && Troop().Cell==new Cell(10,2),"Neuer Auftrag ignoriert");
    }

    private static void GroupRoutes(Side side)
    {
        var game = Field(side).Create();
        Check(game.Build(side,Kind.Nest,new(4,4))==null,"Aufbau Gruppenprüfung");
        Advance(game,Kind.Nest.Info().BuildTicks);
        Piece[] Group() => game.Observe(side).Own.Where(p=>p.Kind.GroundTroop()).ToArray();
        int[] ids = game.Observe(side).Own.Where(p=>p.Commandable(game.Tick)).Select(p=>p.Id).ToArray();
        Cell a = new(9,5), b = new(16,5);
        game.Order(side,ids,OrderKind.Patrol,point:a,end:b);
        Check(Group().Select(p=>p.Target).Distinct().Count()==3 &&
            game.Observe(side).Own.Single(p=>p.Kind==Kind.Nest).Assignment==null,"Gemischte Patrouille");
        // The first two squads approach each other's destinations. Both
        // must be able to leave the crossing without ever sharing a cell.
        var visits = ids.ToDictionary(id=>id,_=>0);
        for (int i=0; i<150; i++)
        {
            var previous = Group().ToDictionary(p=>p.Id,p=>p.Target);
            game.Advance();
            Check(Group().Select(p=>p.Cell).Distinct().Count()==3,"Patrouille gestapelt");
            foreach (var member in Group())
                if (previous[member.Id]!=member.Target)
                    visits[member.Id]++;
        }
        Check(Group().All(p=>visits[p.Id]>=5),"Gruppe auf Patrouille blockiert");
        game.Order(side,ids,OrderKind.Advance,point:new(17,4));
        Advance(game,75);
        Check(Group().All(p=>p.Cell.Distance(new(17,4))<=2 && p.Assignment==null),"Gruppe verfehlt Marschziel");
    }
}
