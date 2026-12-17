using Redoubt;

internal static class Garrison
{
    private static readonly Cell House = new(12,3);
    private static void Require(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }

    private static Scenario Course(int blue = 11, int gold = 22, int row = 3, bool neighbour = false)
    {
        var grid = Enumerable.Range(0,12).Select(_ => new string('.',25).ToCharArray()).ToArray();
        grid[row][blue] = 'A';
        grid[row][gold] = 'D';
        grid[row][12] = '#';
        if (neighbour) grid[row+1][12] = '#';
        grid[row][4] = 'H';
        grid[row][20] = 'Q';
        grid[9][0] = grid[10][0] = 'A';
        grid[9][24] = grid[10][24] = 'D';
        grid[11][6] = grid[11][18] = '*';
        return new("Hof","1916","Test","Blau","Gold",grid.Select(r => new string(r)).ToArray());
    }

    private static void Advance(Battle game, int ticks)
    {
        for (int i=0; i<ticks; i++) game.Advance();
    }

    private static Piece Soldier(Battle game, Side side) =>
        game.Observe(side).Own.Single(p => p.Kind == Kind.Infantry);

    public static void Check()
    {
        foreach (var side in Enum.GetValues<Side>())
        {
            Movement(side);
            BlockedAccess(side);
            Kinds(side);
            Fire(side,blocked:false);
            Fire(side,blocked:true);
            DamageStages(side);
            Collapse(side);
        }
        PatrolDuringCollapse();
        FatalCollapse();
        NearbyCollapse();
        Computer();
        Race();
        Access();
        Console.WriteLine("Gebäudebesetzung, Deckung und Einsturz bestanden.");
    }

    private static void Kinds(Side side)
    {
        foreach (var kind in Roster.Menu.Where(k=>k.GroundTroop()))
        {
            var game = Course(1,23).Create();
            var place = new Cell(side == Side.Blue ? 8 : 16,3);
            Require(game.Stage(side,kind,place)==null,"Ausbildung");
            Advance(game,kind.Info().BuildTicks);
            var unit = game.Observe(side).Own.Single(p=>p.Cell==place);
            Require(game.Command(side,[unit.Id],House,occupy:true)==null,"Kommando für "+kind);
            Advance(game,16);
            Require(game.Observe(side).Occupant(House)?.Id==unit.Id, "Besetzung durch "+kind);
        }
    }

    private static void Movement(Side side)
    {
        var map = Course(7,17,5);
        var site = new Cell(12,5);
        var session = new Session(map.Create,side,Difficulty.Normal);
        var game = session.Match;
        var troop = Soldier(game,side);
        int hp = session.View.Houses[site];
        Require(hp < Buildings.HouseHealth && hp > 0, "Test braucht beschädigtes Haus");
        session.Select(session.View.Own.Where(p=>p.Kind.GroundTroop()).Select(p=>p.Id),false);
        Require(session.View.PlanCommand(session.Selection,site).Action==TargetAction.Occupy &&
            session.View.PlanCommand(session.Selection,site,attackBuilding:true).Action==TargetAction.Attack &&
            session.View.Own.All(p=>!p.Entering),"Vorschau der Hausbefehle mit und ohne Alt");
        session.Command(site);
        Require(Soldier(game,side).Entering && session.View.Own.Count(p=>p.Entering) == 1, "Gruppeneinzug");
        game.Paused = true;
        game.Advance();
        Require(game.Tick == 0 && game.Command(side,[troop.Id],site,occupy:true) != null, "Pause");
        game.Paused = false;
        session.Command(null);
        Advance(game,6);
        Require(Soldier(game,side).Cell == troop.Cell && !Soldier(game,side).Entering, "Abbruch");
        session.Select([troop.Id],false);
        session.Command(site);
        Advance(game,21);
        var inside = session.View;
        var member = Soldier(game,side);
        Require(member.Garrisoned && !member.Entering && member.Target == null && member.Cell == site &&
            inside.Occupant(site) == member && inside.Stance(member) == Posture.Kneel &&
            inside.Cover(site) && inside.Houses[site] == hp, "Besetzung oder Haltung");
        Require(!inside.Board.Open(site) && inside.Board.Route(troop.Cell,site) == null &&
            game.Build(side,Kind.Sandbags,site) != null, "Haus wird zum Durchgang");
        Require(game.Command(side,[troop.Id],site) != null, "Eigenbeschuss");
        session.Command(null);
        game.Advance();
        Require(Soldier(game,side).Garrisoned, "Halt verlässt Haus");
        session.Command(troop.Cell);
        Advance(game,19);
        Require(session.View.Occupant(site) == null && !Soldier(game,side).Garrisoned &&
            Soldier(game,side).Cell == troop.Cell && inside.Occupant(site) == member, "Auszug");
        session.Command(site,attackBuilding:true);
        Advance(game,8);
        Require(!Soldier(game,side).Entering && session.View.Houses[site] < hp, "Angriffsbefehl fehlt");
        session.Restart();
        Require(session.View.Houses[site] == hp && session.View.Occupant(site) == null, "Neustart");
    }

    private static void BlockedAccess(Side side)
    {
        var session = new Session(() => Course(10,14).Drill(side),side,Difficulty.Normal);
        var game = session.Match;
        game.SetAutonomy(side,Autonomy.Manual);
        int near = Soldier(game,side).Id;
        var start = Soldier(game,side).Cell;
        foreach (var cell in Board.Cardinal(start))
            game.Add(side,Kind.Sandbags,cell,0);
        var door = session.View.Own.Single(p=>p.Kind==Kind.Sandbags && p.Cell.Distance(House)==1);
        game.Add(side,Kind.Infantry,new(12,6),0);
        int far = session.View.Own.Single(p=>p.Cell==new Cell(12,6)).Id;
        Piece Nearest() => session.View.Own.Single(p=>p.Id==near);
        session.Select([near],false);
        session.Order([near],OrderKind.Hold);
        var held = Nearest();
        var goal = new Cell(12,4);
        Require(session.Command(goal)=="Ziel unerreichbar" && Nearest()==held,
            $"Rechtsklick durch eigene Bauten hebt die Stellung auf · {side}");
        Require(session.Command(House)=="Gebäude unerreichbar" && Nearest()==held,
            $"Versperrter Einzug ersetzt den Auftrag · {side}");
        session.Select([near,far],false);
        session.Command(House);
        Require(Nearest()==held && session.View.Own.Single(p=>p.Entering).Id==far,
            $"Gruppeneinzug ignoriert den freien Weg · {side}");
        Advance(game,20);
        Require(session.View.Occupant(House)?.Id==far,"Freier Trupp erreicht das Haus nicht");
        session.Select([near],false);
        Require(game.Dismantle(side,door.Id)==null && session.Command(goal)=="Auftrag bestätigt",
            "Weg nach Rückbau weiterhin gesperrt");
        Advance(game,20);
        Require(Nearest().Cell==goal,$"Freigewordener Weg ungenutzt · {side}");
    }

    private static void Fire(Side side, bool blocked)
    {
        var game = (side == Side.Blue ? Course(11,15) : Course(9,13)).Create();
        int id = Soldier(game,side).Id;
        Require(game.Command(side,[id],House,occupy:true) == null, "Fensterplatz");
        game.Advance();
        var view = game.Observe(side);
        var troop = Soldier(game,side);
        var rival = Soldier(game,side.Other());
        Require(troop.Garrisoned && troop.Firing(view.Tick) && view.Stance(troop) == Posture.Stand &&
            view.Impacts.Any(i=>i.From == House && i.At == rival.Cell) &&
            rival.Health == rival.Stats.Health-troop.Stats.Power, "Angriff aus dem Haus");
        Require(troop.Health == troop.Stats.Health-6 && view.Houses[House] == Buildings.HouseHealth-4,
            "Deckung oder Fassadenschaden");
        Require(game.Observe(side.Other()).Occupant(House)?.Id == id, "Sichtbare Besatzung");
        if (blocked)
            foreach (var cell in Board.Cardinal(House))
                game.Add(side,Kind.Sandbags,cell,0);
        Require(game.Command(side,[id],rival.Cell)==null && Soldier(game,side).WindowOrder,
            "Zielvorgabe am Fenster verlangt einen freien Ausgang");
        Advance(game,4);
        Require(Soldier(game,side).Garrisoned && Soldier(game,side.Other()).Health < rival.Health, "Haus verlassen");
        Advance(game,49);
        Require(game.Observe(side.Other()).Own.All(p => p.Id != rival.Id) &&
            Soldier(game,side) is { Garrisoned:true, Target:null }, "Besatzung verfolgt verschwundenes Ziel");
    }

    private static void DamageStages(Side side)
    {
        foreach (var (row, hp, lost) in new[] { (3,150,6), (2,120,7), (1,82,8), (4,41,9) })
        {
            var game = (side == Side.Blue ? Course(11,15,row) : Course(9,13,row)).Create();
            var site = House with { Y = row };
            var unit = Soldier(game,side);
            Require(game.Observe(side).Houses[site] == hp &&
                game.Command(side,[unit.Id],site,occupy:true) == null, "Einzug bei " + hp);
            game.Advance();
            var view = game.Observe(side);
            Require(view.Occupant(site)?.Health == unit.Health-lost && view.Houses[site] == hp-4 &&
                view.Impacts.Any(i => i.From == site && i.At != site), "Deckung bei " + hp);
        }
    }

    private static void Collapse(Side side)
    {
        var game = (side == Side.Blue ? Course() : Course(2,13)).Aligned();
        var unit = Soldier(game,side);
        var enemy = side.Other();
        Require(game.Command(side,[unit.Id],House,occupy:true)==null, "Auftrag");
        var site = new Cell(side == Side.Blue ? 24 : 0,3);
        game.Add(enemy,Kind.Heavy,site,Kind.Heavy.Info().BuildTicks);
        Advance(game,Kind.Heavy.Info().BuildTicks);
        var unseen = game.Observe(enemy);
        Require(!unseen.Visible(House) && unseen.Occupant(House) == null, "Verdeckte Besatzung verraten");
        var post = unseen.Own.Single(p=>p.Kind == Kind.Heavy);
        Require(game.Command(enemy,[post.Id],House)==null, "Hausziel fehlt");
        Advance(game,1+Battle.WarningTicks);
        var first = game.Observe(side);
        Require(first.Houses[House] == 40 && first.Occupant(House)?.Health == unit.Health-14, "Vorzeitiger Einsturz");
        Advance(game,post.Stats.Cooldown);
        var view = game.Observe(side);
        // Two area hits before collapse, at 50% and 30% protection.
        int remaining = unit.Health-14-19-Buildings.CollapseDamage(unit.Stats.Health);
        Require(view.Ruin(House) && view.Board.Open(House) && view.Occupant(House)==null &&
            Soldier(game,side).Health == remaining && Soldier(game,side).Cell == House &&
            !Soldier(game,side).Garrisoned && view.Cover(House), "Einsturz oder Deckung");
        Advance(game,10);
        Require(Soldier(game,side).Health == remaining, "Doppelter Einsturzschaden");
        Require(game.Command(side,[unit.Id],unit.Cell)==null, "Weg aus der Ruine");
        Advance(game,4);
        Require(Soldier(game,side).Cell == unit.Cell, "In Ruine gefangen");
    }

    private static void PatrolDuringCollapse()
    {
        // The squad has just entered the house, and its movement cooldown
        // is still running when the newly ordered patrol loses its shelter.
        var game = Course(row:4).Aligned();
        var site = new Cell(12,4);
        var squad = Soldier(game,Side.Blue);
        game.Add(Side.Gold,Kind.Heavy,new(24,4),0);
        var post = game.Observe(Side.Gold).Own.Single(p=>p.Kind==Kind.Heavy);
        Require(game.Command(Side.Gold,[post.Id],site)==null,"Haus als Ziel");
        Advance(game,Battle.WarningTicks-1);
        Require(game.Command(Side.Blue,[squad.Id],site,occupy:true)==null,"Einzug");
        game.Advance();
        Require(Soldier(game,Side.Blue).Garrisoned,"Haus nicht besetzt");
        var turn = new Cell(10,4);
        game.Order(Side.Blue,[squad.Id],OrderKind.Patrol,point:squad.Cell,end:turn);
        game.Advance();
        var survivor = Soldier(game,Side.Blue);
        Require(!survivor.Garrisoned && survivor.Assignment is MarchOrder march &&
            march.First==squad.Cell && march.Second==turn && survivor.Target==squad.Cell,
            "Einsturz löscht bestätigte Patrouille");
        Advance(game,2);
        Require(Soldier(game,Side.Blue).Target==turn,"Patrouille nach Einsturz nicht fortgesetzt");
    }

    private static void FatalCollapse()
    {
        // Keep the preliminary exchange outside grenade range.
        var game = Course(11,14).Aligned();
        int id = Soldier(game,Side.Blue).Id;
        game.Add(Side.Gold,Kind.Heavy,new(24,3),Kind.Heavy.Info().BuildTicks);
        game.Order(Side.Blue,[id],OrderKind.Hold);
        game.Order(Side.Gold,[Soldier(game,Side.Gold).Id],OrderKind.Hold);
        Advance(game,29);
        Require(Soldier(game,Side.Blue).Health == 44 &&
            game.Command(Side.Blue,[id],House,occupy:true)==null, "Verwundete Besatzung");
        Advance(game,20);
        var post = game.Observe(Side.Gold).Own.Single(p=>p.Kind == Kind.Heavy);
        Require(game.Command(Side.Gold,[post.Id],House)==null, "Hausziel fehlt");
        Advance(game,post.Stats.Cooldown+1+Battle.WarningTicks);
        var end = game.Observe(Side.Blue);
        Require(end.Ruin(House) && end.Own.All(p=>p.Id!=id) && end.Occupant(House)==null,
            "Tödlicher Einsturz lässt die Besatzung zurück");
    }

    private static void NearbyCollapse()
    {
        var game = Course(neighbour:true).Create();
        var site = new Cell(12,4);
        var unit = Soldier(game,Side.Blue);
        Require(game.Command(Side.Blue,[unit.Id],site,occupy:true)==null &&
            game.Stage(Side.Gold,Kind.Light,new(18,3))==null, "Benachbartes Haus");
        Advance(game,Kind.Light.Info().BuildTicks);
        var post = game.Observe(Side.Gold).Own.Single(p=>p.Kind == Kind.Light);
        Require(game.Command(Side.Gold,[post.Id],House)==null, "Nachbarziel fehlt");
        Advance(game,31+Battle.WarningTicks);
        var end = game.Observe(Side.Blue);
        Require(end.Ruin(site) && !end.Ruin(House) &&
            Soldier(game,Side.Blue).Health == 33 && !Soldier(game,Side.Blue).Garrisoned,
            "Einsturz durch benachbarten Einschlag");
    }

    private static void Computer()
    {
        var game = Course(11,15).Create();
        Advance(game,7);
        BattlePlanner.Play(game,Side.Blue,Difficulty.Normal);
        game.Advance();
        Require(Soldier(game,Side.Blue).Garrisoned,"Computer nutzt Gebäude nicht");
    }

    private static void Race()
    {
        // Armed squads would stop to fight each other before entering.
        var map = Course(11,13);
        var game = new Battle(map,1916,false,map.Starts.Select(p=>p.Kind==Kind.Infantry ? p with { Kind=Kind.Medic } : p));
        Piece Runner(Side side) => game.Observe(side).Own.Single(p=>p.Kind==Kind.Medic);
        foreach (var side in Enum.GetValues<Side>())
            Require(game.Command(side,[Runner(side).Id],House,occupy:true)==null, "Wettlauf");
        game.Advance();
        var all = Enum.GetValues<Side>().Select(Runner).ToArray();
        Require(all.Count(p=>p.Garrisoned) == 1 && all.All(p=>!p.Entering) && all[0].Cell != all[1].Cell,
            "Doppelte Besetzung");
        var outside = all.Single(p=>!p.Garrisoned);
        Require(game.Command(outside.Side,[outside.Id],House,occupy:true)!=null, "Besetztes Haus");
    }

    private static void Access()
    {
        Cell trench = new(1,1), site = new(2,1), ladder = new(1,2);
        var board = new Board(5,5,[site],[trench,ladder],[ladder]);
        var route = board.Route(trench,site,enterHouse:true);
        Require(route is { Length: > 1 } && route[0] == ladder && route[^1] == site &&
            board.Route(trench,site,breaches:new HashSet<Cell>{trench},enterHouse:true) is { Length:1 },
            "Einstieg umgeht Grabenregeln");
    }
}
