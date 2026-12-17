using Redoubt;
using System.Numerics;

internal static class Airfields
{
    private static void Require(bool ok, string error)
    {
        if (!ok)
            throw new InvalidOperationException(error);
    }

    private static void Step(Battle battle, int ticks)
    {
        for (int i = 0; i < ticks; i++)
            battle.Advance();
    }

    public static void Check()
    {
        foreach (var side in Enum.GetValues<Side>())
        {
            foreach (var map in new[] { Somme.Beaumont, Somme.Pozieres })
                RoundTrip(map,side);
            Home(side);
            Barriers(side);
            Gap(side);
            ParallelCrews(side);
            MixedRepair(side);
            foreach (var kind in new[] { Kind.Nest,Kind.Light,Kind.Field,Kind.Heavy,Kind.Balloon })
            {
                Repairs(side,kind,false);
                Repairs(side,kind,true);
            }
        }
    }

    private static Battle Prepare(Scenario map, Side side, out Cell site)
    {
        var battle = map.Create();
        site = map.Board.Cells().Where(c => Battle.PlacementError(battle.Observe(side),Kind.Airfield,c) == null)
            .MinBy(c => c.Distance(map.Base(side)));
        Require(battle.Build(side,Kind.Airfield,site) == null, "Flugplatz fehlt");
        Step(battle,Kind.Airfield.Info().BuildTicks);
        Require(battle.Build(side,Kind.Biplane,site) == null,"Produktion fehlt");
        Step(battle,Kind.Biplane.Info().BuildTicks);
        return battle;
    }

    private static void RoundTrip(Scenario map, Side side)
    {
        var battle = Prepare(map,side,out var site);
        Piece Plane() => battle.Observe(side).Own.Single(p => p.Kind == Kind.Biplane);
        var previous = Plane().Flight!;
        var phases = new HashSet<FlightPhase>();
        Require(battle.Build(side,Kind.Biplane,site) != null,"Startbahn doppelt belegt");
        battle.Paused = true;
        Step(battle,20);
        Require(previous == Plane().Flight,"Bewegung in Pause");
        battle.Paused = false;
        Require(previous.Phase==FlightPhase.Taxi,"Hangarausfahrt fehlt");
        Step(battle,16);
        Require(Plane().Flight!.Phase==FlightPhase.Parked && Plane().Target==null &&
            battle.Build(side,Kind.Biplane,site)!=null,"Startbereitschaft");
        previous = Plane().Flight!;
        phases.Add(FlightPhase.Taxi);
        phases.Add(FlightPhase.Parked);
        Require(battle.Command(side,[Plane().Id],map.Zones.First().Cell)==null,"Startauftrag");
        battle.Advance();
        bool banked = false;
        for (int i = 0; i < 180; i++)
        {
            var plane = Plane();
            var pose = plane.Flight!;
            phases.Add(pose.Phase);
            Require(Vector2.Distance(previous.Position,pose.Position) < .82f &&
                Math.Abs(previous.Height-pose.Height) < .41f && pose.Height >= 0 &&
                map.Board.Contains(plane.Cell), $"Sprung im Flug {previous} {pose}");
            if (pose.OnGround)
                Require(plane.Cell == site && pose.Height == 0 && !plane.Sees(site,battle.Tick),
                    "Bodenposition oder Sicht falsch");
            if (Math.Abs(pose.Bank) > .3f)
                banked = true;
            if (pose.Phase == FlightPhase.Parked)
                break;
            previous = pose;
            battle.Advance();
        }
        Require(banked && Enum.GetValues<FlightPhase>().All(phases.Contains),
            $"Flugphasen fehlen {map.Name} {side} {string.Join(',',phases)}");
        var parked = Plane();
        Require(parked.Target == null && battle.Command(side,[parked.Id],map.Zones.Last().Cell) == null,
            "Erneuter Start fehlgeschlagen");
        Step(battle,18);
        Require(Plane().Flight!.OnMission && battle.Command(side,[parked.Id],null) == null,"Rückruf");
        Step(battle,90);
        Require(Plane().Flight!.Phase == FlightPhase.Parked,"Landung nach Rückruf");
    }

    private static void Home(Side side)
    {
        var game = Prepare(Somme.Beaumont,side,out var site);
        BattleView View() => game.Observe(side);
        Step(game,60);
        var other = game.Map.Board.Cells().First(c=>Battle.PlacementError(View(),Kind.Airfield,c)==null);
        Require(game.Build(side,Kind.Airfield,other)==null,"Zweiter Platz");
        Step(game,Kind.Airfield.Info().BuildTicks);
        int id = View().Aircraft(site)!.Id;
        Require(game.Command(side,[id],game.Map.Zones.First().Cell)==null,"Start");
        Step(game,16);
        Require(View().Aircraft(site)!.Flight!.OnMission && game.Build(side,Kind.Biplane,site)!=null &&
            game.Build(side,Kind.Biplane,other)==null,"Heimatplatz im Flug");
        Require(game.Command(side,[id],other)==null,"Rückruf");
        Step(game,90);
        Require(View().Aircraft(site) is { Flight.Phase:FlightPhase.Parked } plane && plane.Cell==site &&
            View().Aircraft(other)!.Cell==other,"Falscher Heimatplatz");
        game.Command(side,[id],game.Map.Zones.First().Cell);
        Step(game,18);
        Require(game.Dismantle(side,View().Own.Single(p=>p.Kind==Kind.Airfield && p.Cell==site).Id)==null &&
            View().Aircraft(site)==null && View().Aircraft(other)!=null,"Verlust des Heimatplatzes");
    }

    private static Battle Course(Side owner)
    {
        string[] field = [
            ".A..................D.",
            ".A..................D.",
            "......................",
            "..H............Q......",
            "......................",
            "......................",
            ".....*.....*..........",
            ".A..................D."
        ];
        if (owner == Side.Gold)
            field = field.Select(row => new string(row.Select(c => c switch
                { 'A' => 'D', 'D' => 'A', 'H' => 'Q', 'Q' => 'H', _ => c }).ToArray())).ToArray();
        return new Scenario("Dienst", "1916", "Testfeld", "Blau", "Gold", field).Create();
    }

    private static void Repairs(Side side, Kind kind, bool manual)
    {
        var game = Course(side);
        Cell site = new(7,3), crew = manual ? new(2,1) : new(4,3);
        BattleView View() => game.Observe(side);
        Piece Site() => View().Own.Single(p => p.Cell == site);
        Piece Pioneer() => View().Own.Single(p => p.Kind == Kind.Pioneer);
        if (kind==Kind.Heavy) Step(game,58*Battle.TicksPerSecond);
        Require(game.Stage(side,kind,site) == null && game.Stage(side,Kind.Pioneer,crew) == null,
            "Reparaturaufbau");
        Step(game,kind.Info().BuildTicks);
        Require(game.Build(side.Other(),Kind.Nest,new(11,3)) == null,"Testgegner");
        Step(game,Kind.Nest.Info().BuildTicks+5);
        var other = game.Observe(side.Other()).Own.Single(p => p.Kind == Kind.Nest);
        Require(game.Dismantle(side.Other(),other.Id) == null && Site().Damaged(game.Tick), "Schaden fehlt");
        var damaged = Site();
        int remaining = View().Supply;
        int time = game.Tick;
        if (manual)
        {
            Step(game,5);
            Require(Site().Health == damaged.Health && Pioneer().Cell == crew,"Automatik außerhalb Reichweite");
            var soldier = View().Own.First(p => p.Kind == Kind.Infantry);
            Require(game.Command(side,[soldier.Id,Pioneer().Id],site) == null &&
                Pioneer().RepairOrder == damaged.Id && View().Own.Single(p => p.Id == soldier.Id).Target == null,
                "Falscher Reparaturauftrag");
            game.Advance();
            Require(Pioneer().Cell != crew && Site().Health == damaged.Health,"Reparatur beim Gehen");
            Require(game.Command(side,[Pioneer().Id],null) == null && Pioneer().RepairOrder == null,"Abbruch");
            Require(game.Command(side,[Pioneer().Id],site) == null,"Neuer Auftrag");
        }
        else
        {
            Require(Pioneer().Repairing == damaged.Id,"Automatische Reparatur fehlt");
            game.Advance();
            Require(Site().Health == damaged.Health + Battle.RepairPerTick,"Falsches Reparaturtempo");
        }
        Step(game,48);
        Require(Site().Health == Site().Stats.Health && Pioneer().Cell.Within(site,Battle.PioneerRadius)
            && Pioneer().Repairing == null && Pioneer().RepairOrder == null && Pioneer().Target == null,
            $"Reparatur blieb unvollständig {kind} {manual}");
        Require(View().Supply == remaining + (game.Tick/4 - time/4) * Battle.BaseIncome,"Nachschub abgezogen");
    }

    private static void Gap(Side side)
    {
        foreach (var kind in new[] { Kind.Wire, Kind.Sandbags })
        {
            var game = Course(side);
            Cell center = new(6,3), end = new(6,2);
            Require(game.OrderLine(side,kind,end,new(6,4))==null,"Linienbau");
            Require(game.Build(side.Other(), Kind.Nest, new(10,3)) == null, "Teststellung");
            Step(game,3*kind.Info().BuildTicks);
            Require(game.Observe(side).Links(side,kind,end) == 2, "Linie unvollständig");
            Step(game,100);
            var view = game.Observe(side);
            Require(view.Own.Count(p => p.Kind == kind) == 2 && view.Links(side,kind,end) == 0 &&
                Battle.PlacementError(view,kind,center) == null, "Keine Lücke nach Zerstörung");
        }
    }

    private static void MixedRepair(Side side)
    {
        var game = Course(side);
        var site = new Cell(7,3);
        var blocked = new Cell(10,4);
        game.Add(side,Kind.Balloon,site,0,health:50);
        game.Add(side,Kind.Pioneer,new(4,3),0);
        game.Add(side,Kind.Infantry,blocked,0);
        foreach (var cell in Board.Cardinal(blocked))
            game.Add(side,Kind.Sandbags,cell,0);
        var own = game.Observe(side).Own;
        var soldier = own.Single(p=>p.Cell==blocked);
        int crew = own.Single(p=>p.Kind==Kind.Pioneer).Id;
        int building = own.Single(p=>p.Cell==site).Id;
        Require(game.Command(side,[soldier.Id,crew],site)==null, "Unbeteiligter Trupp verhindert Reparatur");
        own = game.Observe(side).Own;
        Require(own.Single(p=>p.Id==soldier.Id)==soldier && own.Single(p=>p.Id==crew).RepairOrder==building,
            "Gemischter Reparaturauftrag");
        var session=new Session(()=>game,side,Difficulty.Normal);
        session.Select([soldier.Id,crew],false);
        Require(session.View.PlanCommand(session.Selection,site).Action==TargetAction.Repair &&
            session.Assist(Kind.Pioneer,blocked)!=null && session.View.Own.SequenceEqual(own),
            "Ungültiges Reparaturziel lässt laufende Aufträge bestehen");
        Require(session.Assist(Kind.Pioneer,site)==null && session.Selection.SetEquals([soldier.Id,crew]) &&
            session.View.Own.Contains(soldier),"Gezielte Reparatur verändert die übrige Auswahl");
    }

    private static void ParallelCrews(Side side)
    {
        var game = Course(side);
        var site = new Cell(7,3);
        Require(game.Build(side,Kind.Balloon,site) == null &&
            game.Stage(side,Kind.Pioneer,new(4,3)) == null && game.Stage(side,Kind.Pioneer,new(5,2)) == null,
            "Zweiter Pionier fehlt");
        Step(game,Kind.Balloon.Info().BuildTicks);
        Require(game.Build(side.Other(),Kind.Nest,new(11,3)) == null,"Testgegner");
        Step(game,Kind.Nest.Info().BuildTicks + 3);
        var view = game.Observe(side);
        var balloon = view.Own.Single(p => p.Kind == Kind.Balloon);
        Require(view.Own.Count(p => p.Repairing == balloon.Id) == 1, "Doppelte Reparatur");
        int id = view.Own.First(p => p.Kind == Kind.Pioneer && p.Repairing == null).Id;
        Require(game.Command(side,[id],site) == null, "Priorität");
        game.Advance();
        Require(game.Observe(side).Own.Single(p => p.Id == id).Repairing == balloon.Id, "Auftrag nicht priorisiert");
        Require(game.Dismantle(side,balloon.Id) == null, "Rückbau");
        game.Advance();
        Require(game.Observe(side).Own.All(p => p.Repairing == null && p.RepairOrder == null),
            "Reparatur läuft nach Rückbau");
    }

    private static void Barriers(Side side)
    {
        foreach (var kind in new[] {Kind.Wire,Kind.Sandbags})
        {
            var game = Course(side);
            BattleView View() => game.Observe(side);
            Cell center = new(4,3);
            int Mask() => View().Links(side,kind,center);
            foreach (var cell in new Cell[] { center,new(5,3),new(4,4),new(3,3),new(4,2) })
                Require(game.Stage(side,kind,cell) == null,"Abschnitt fehlt");
            Require(Mask() == 0,"Unfertige Verbindung");
            Step(game,kind.Info().BuildTicks);
            Require(Mask() == 15 && View().Links(side,kind,new(4,2)) == 2,"Kreuzung fehlerhaft");
            foreach (var cell in new Cell[] { new(4,2),new(3,3),center })
            {
                var part = View().Own.Single(p => p.Cell == cell);
                Require(game.Dismantle(side,part.Id) == null,"Abschnitt nicht einzeln entfernbar");
                if (cell.X == 3)
                    Require(Mask() == 3,"Bogen fehlt");
            }
            Require(View().Links(side,kind,new(5,3)) == 0,"Lücke fehlt");
            var different = kind == Kind.Wire ? Kind.Sandbags : Kind.Wire;
            Require(game.OrderLine(side,different,center,new(3,3)) == null,"Ersatz");
            Step(game,different.Info().BuildTicks);
            Require(View().Links(side,kind,new(5,3)) == 0,"Verschiedene Bauarten verbunden");
        }
    }
}
