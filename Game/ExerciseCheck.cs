using Godot;
using Redoubt;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class Lobby
{
    private async Task CheckAssault(Main active)
    {
        var match = active.Current;
        var side = match.Player;
        var works = new Cell(1,6);
        Press(Key.N,shift:true);
        Click(active.Screen(works));
        active._Process(Kind.Factory.Info().Seconds);
        Click(active.Screen(works));
        for (int i=0;i<3;i++) Press(Key.Key8);
        await Frame();
        await Capture("Waffenfabrik");
        Press(Key.Escape);
        active._Process(Kind.Heavy.Info().Seconds+1);
        await Capture("Ausfahrt");
        active._Process(2*Kind.Heavy.Info().Seconds+59);
        await Drawn();
        if (match.View.Own.Count(p=>p.Kind==Kind.Heavy && !p.InTransit(match.View.Tick))!=3)
            throw new Exception("Drei Geschütze nicht aufgestellt");
        var members = match.View.Own.Where(p=>p.Kind==Kind.Heavy).Concat(
            match.View.Members(1).Where(p=>Battle.CanAssault(p.Kind)).DistinctBy(p=>p.Kind)).ToArray();
        foreach (var unit in members)
            Click(active.Marker(unit),shift:true);
        if (!match.Selection.SetEquals(members.Select(p=>p.Id)))
            throw new Exception("Gemischte Auswahl für Grabenangriff");
        // Check every combination of troop types in the first platoon, with
        // and without artillery. The final combination is the entire group.
        var groups=match.View.Members(1).Concat(members.Where(p=>p.Kind.Artillery()))
            .GroupBy(p=>p.Kind).ToArray();
        for (int mask=1;mask<(1<<groups.Length);mask++)
        {
            match.Select(groups.Where((_,i)=>(mask & (1<<i))!=0).SelectMany(g=>g).Select(p=>p.Id),false);
            active.CheckOrderLayout();
        }
        GD.Print($"BEFEHLSLEISTE OK · {(1<<groups.Length)-1} Auswahlen");
        active.CheckSection(Main.OrderMenu.Platoon,"Position");
        active.CheckSection(Main.OrderMenu.Skills,"Dauerfeuer","Trommelfeuer","Sperrfeuer","Feuer einstellen");
        Click(active.ListButton(Main.OrderMenu.Platoon).GetCenter());
        Require(active.MenuFits(Main.OrderMenu.Platoon),"Zugaufträge bei zusätzlicher Artillerie");
        Press(Key.Escape);
        match.Select(members.Select(p=>p.Id),false);
        active.CheckSection(Main.OrderMenu.Skills,"Dauerfeuer","Trommelfeuer","Sperrfeuer","Feuer einstellen");
        Require(active.AttackOptions==3,"Gemeinsamer Angriff und Teilangriffe für Bodentrupps und Artillerie");
        var before=match.View.Own;
        Click(active.Special("Feuer einstellen").GetCenter());
        Require(before.SequenceEqual(match.View.Own),"Inaktiver Teilstopp verändert Aufträge");
        await Frame();
        await Capture("Artilleriebefehle");
        Click(active.OrderRect(OrderKind.Barrage).GetCenter());
        var unseen = new Cell(match.View.Board.Width - 28,16);
        Click(active.Screen(unseen));
        active._Process(.25);
        if (match.View.Visible(unseen) ||
            match.View.Own.Count(p=>p.Assignment is FireOrder {Mode:OrderKind.Barrage} && p.Target==unseen)!=3 ||
            match.View.Own.Count(p=>p.LastAim==unseen)!=1 ||
            match.View.Own.Any(p=>p.Kind.GroundTroop() && p.Assignment!=null))
            throw new Exception("Dauerfeuer über die Befehlsleiste");
        var guns = match.View.Own.Where(p=>p.Kind==Kind.Heavy).ToArray();
        var fired=guns.Single(p=>p.LastAim==unseen);
        Require(active.PlayingAt(Sound.Distance,fired.Cell),"Abschuss bei nicht aufgeklärtem Ziel");
        int next=guns.Min(p=>p.NextShot);
        if (next-match.View.Tick!=10*Battle.TicksPerSecond)
            throw new Exception("Dauerfeuer nicht gestaffelt");
        var last=unseen with { X=unseen.X+7, Y=11 };
        Press(Key.I);
        Click(active.Screen(unseen));
        Press(Key.Escape);
        if (match.View.Own.Any(p=>p.Kind==Kind.Heavy && !guns.Contains(p)))
            throw new Exception("Abbruch hat den Feuerauftrag verändert");
        Click(active.OrderRect(OrderKind.FireLine).GetCenter());
        var from=active.Screen(unseen);
        var to=active.Screen(last);
        using var down=new InputEventMouseButton { ButtonIndex=MouseButton.Left, Pressed=true, Position=from, GlobalPosition=from };
        GetViewport().PushInput(down,true);
        using var move=new InputEventMouseMotion { Position=to, GlobalPosition=to,
            Relative=to-from, ButtonMask=MouseButtonMask.Left };
        GetViewport().PushInput(move,true);
        await Frame();
        await Capture("Sperrfeuer");
        using var up=new InputEventMouseButton { ButtonIndex=MouseButton.Left, Position=to, GlobalPosition=to };
        GetViewport().PushInput(up,true);
        var line=Battle.FireLine(unseen,last);
        if (match.View.Own.Count(p=>p.Assignment is FireOrder {Mode:OrderKind.FireLine} fire &&
            fire.Section.SequenceEqual(line))!=3 || match.View.Own.Any(p=>p.Kind.GroundTroop() && p.Assignment!=null))
            throw new Exception("Sperrfeuer durch Ziehen mit gemischter Auswahl");
        Vector2 Mini(Cell c) => active.MiniMap.Position+active.MiniMap.Size*
            new Vector2((c.X+.5f)/match.View.Board.Width,(c.Y+.5f)/match.View.Board.Height);
        Press(Key.I);
        Click(Mini(last));
        Click(Mini(unseen));
        active._Process((Battle.WarningTicks-1)*Session.StepSeconds);
        var landing=match.View.Shots(1).Single().Position;
        var landingCell=new Cell((int)landing.X,(int)landing.Z);
        active._Process(Session.StepSeconds);
        Require(!match.View.Visible(landingCell) && active.PlayingAt(Sound.Blast,landingCell),"Einschlag außerhalb der Sicht");
        active._Process(10-Battle.WarningTicks*Session.StepSeconds);
        if (match.View.Own.Count(p=>p.Assignment is FireOrder fire && fire.Section.SequenceEqual(line.Reverse()))!=3 ||
            !match.View.Own.Any(p=>p.Kind==Kind.Heavy && p.LastAttack==next && p.LastAim is Cell at && line.Contains(at)))
            throw new Exception("Sperrfeuer auf der Minikarte oder Folgetermin nach Zielwechsel");
        active._Process(10);
        if (!match.View.Own.Where(p=>p.Kind==Kind.Heavy).Select(p=>p.LastAttack).Order()
            .SequenceEqual([next-40,next,next+40]))
            throw new Exception("Abstände bei drei schweren Geschützen");
        await Frame();
        await Capture("Sperrfeuer-Aktiv");
        GD.Print("SPERRFEUER UND STAFFELUNG OK");
        var fireButton=active.Special("Feuer einstellen");
        var releaseButton=active.DirectButton(Key.J);
        Click(active.DirectButton(Key.V).GetCenter());
        Require(releaseButton==active.DirectButton(Key.J) && fireButton==active.Special("Feuer einstellen"),
            "Stellung verschiebt die Befehle der gemischten Auswahl");
        if (match.View.Own.Count(p=>p.Assignment?.Kind==OrderKind.Hold)!=2 ||
            match.View.Own.Count(p=>p.Assignment?.Kind==OrderKind.Barrage)!=3)
            throw new Exception("Stellung bei gemischter Auswahl");
        var unchanged=match.View.Own.Where(p=>p.Kind.Artillery()).ToArray();
        Click(active.DirectButton(Key.D).GetCenter());
        Require(unchanged.All(match.View.Own.Contains),"Gemischte Auswahl · Artillerie bei Deckung");
        Click(active.DirectButton(Key.V).GetCenter());
        Require(unchanged.All(match.View.Own.Contains),"Gemischte Auswahl · Artillerie bei Stellung");
        Click(active.Special("Feuer einstellen").GetCenter());
        await Drawn();
        Require(active.DeckText=="Feuer eingestellt   ·   3 Stellungen","Rückmeldung zum Teilstopp");
        if (match.View.Own.Count(p=>p.Assignment?.Kind==OrderKind.Hold)!=2 ||
            match.View.Own.Any(p=>p.Assignment?.Kind==OrderKind.Barrage))
            throw new Exception("Feuer einstellen betrifft falsche Einheiten");
        Press(Key.S);
        foreach (var unit in members.Where(p=>p.Kind.GroundTroop()))
            Click(active.Marker(unit),shift:true);
        Click(active.OrderRect(OrderKind.Barrage).GetCenter());
        active._Process(1);
        Click(active.Screen(unseen));
        if (match.Selection.Count!=3 || match.View.Own.Count(p=>p.Assignment?.Kind==OrderKind.Barrage)!=3)
            throw new Exception("Artillerie ohne Infanterie verliert die Zielwahl");
        Press(Key.V);
        Require(match.View.Own.Count(p=>p.Assignment is FireOrder)==3,"Stellung V beendet Artilleriefeuer");
        var medic=match.View.Members(1).First(p=>p.Kind==Kind.Medic);
        match.Select([medic.Id],true);
        Require(match.Selection.Contains(medic.Id) && active.AttackOptions==1,
            "Doppelter Angriff bei Geschützen mit Sanitäter");
        match.Select([medic.Id],true);
        Press(Key.S);
        foreach (var unit in members.Where(p=>p.Kind.GroundTroop()))
            Click(active.Marker(unit),shift:true);
        active._Process(30);
        var point = active.Screen(match.View.Board.Trenches.Single(c =>
            c.Y == 11 && Battle.EnemyTrench(active.Location, side, c)));
        using var motion = new InputEventMouseMotion { Position = point, GlobalPosition = point };
        GetViewport().PushInput(motion,true);
        await Frame();
        if (match.View.Own.Any(p=>p.Assignment is TrenchOrder or FireOrder))
            throw new Exception("Grabenangriff ohne Klick");
        await Capture("Grabenangriff");
        Click(point);
        if (match.View.Own.Any(p=>p.Assignment is FireOrder))
            throw new Exception("Artillerie ohne Feuerbefehl");
        Click(active.OrderRect(OrderKind.Assault).GetCenter());
        Click(point);
        if (match.View.Own.Count(p=>p.Assignment?.Kind==OrderKind.Assault)!=2 ||
            match.View.Own.Count(p=>p.Assignment?.Kind==OrderKind.Barrage)!=3)
            throw new Exception("Grabenangriff oder Trommelfeuer fehlt");
        var attacker = match.View.Own.Single(p=>p.Kind==Kind.Infantry && p.Assignment?.Kind==OrderKind.Assault);
        if (!match.View.BayonetActive(attacker) || attacker.ManualBayonet)
            throw new Exception("Automatisches Bajonett beim Grabenangriff fehlt");
        active._Process(5);
        await Frame();
        await Capture("Trommelfeuer");
        Click(active.Marker(match.View.Own.First(p=>p.Kind==Kind.Sniper)));
        active.CheckSection(Main.OrderMenu.General,"Vorrücken","Deckung","Stellung","Freigeben","Halt","Angreifen","Patrouille","Einnehmen","Rückzug");
        Click(active.BarrageStop.GetCenter());
        await Drawn();
        Require(active.DeckText=="Feuer eingestellt   ·   3 Stellungen","Rückmeldung zum Gesamtstopp");
        if (match.View.Own.Any(p=>p.Assignment?.Kind==OrderKind.Barrage) ||
            match.View.Own.Count(p=>p.Assignment?.Kind==OrderKind.Assault)!=2)
            throw new Exception("Trommelfeuer Stop nach Auswahlwechsel");

        match.Select(members.Select(p=>p.Id),false);
        var goal=match.View.Board.Cells().Where(c=>Battle.PointError(match.View,c)==null)
            .MinBy(c=>c.Distance(new Cell(14,12)));
        Click(active.Special("Trommelfeuer").GetCenter());
        Click(point);
        Click(active.DirectButton(Key.M).GetCenter());
        Click(Mini(goal));
        Require(match.View.Own.Count(p=>p.Assignment is FireOrder {Mode:OrderKind.Assault})==3 &&
            match.View.Own.Count(p=>p.Assignment is MarchOrder)==2,"Gleichzeitiges Trommelfeuer und Vorrücken");
        Click(active.Special("Feuer einstellen").GetCenter());
        Require(match.Selection.SetEquals(members.Select(p=>p.Id)) && match.View.Own.All(p=>p.Assignment is not FireOrder)
            && match.View.Own.Count(p=>p.Assignment is MarchOrder)==2,"Fünf Klicks ohne Auswahlwechsel");
        GD.Print("GRABENANGRIFF OK");
    }

    private void ProduceField(Main active, Cell post)
    {
        var match = active.Current;
        var site = post with { Y=post.Y-2 };
        Press(Key.N,shift:true);
        Click(active.Screen(site));
        active._Process(Kind.Factory.Info().Seconds);
        Click(active.Screen(site));
        Press(Key.Key7);
        Press(Key.Escape);
        active._Process(Kind.Field.Info().Seconds);
        var gun = match.View.Own.Single(p=>p.Kind==Kind.Field);
        if (gun.Cell!=post) throw new Exception($"Falsche Ausfahrt {gun.Cell}");
        match.Match.Command(match.Player,[gun.Id],null);
        active._Process(2);
    }

    private async Task CheckBunker(Main active)
    {
        var match = active.Current;
        var side = match.Player;
        var post = new Cell(2,8);
        var door = match.View.Map.Bunkers.Where(c=>active.Location.Info(Kind.Field).Reaches(post,c))
            .MinBy(c=>c.Distance(post));
        var soldier = match.View.Own.Where(p=>p.Kind==Kind.Infantry).MinBy(p=>p.Cell.Distance(door))!;
        match.Match.Detach(side,soldier.PlatoonNumber!.Value,[soldier.Id]);
        match.Match.Command(side,[soldier.Id],door);
        ProduceField(active,post);
        active._Process(4);
        var gun = match.View.Own.Single(p=>p.Kind==Kind.Field);
        var unit = match.View.Own.Single(p=>p.Id==soldier.Id);
        if (unit.Cell!=door || match.Match.Command(side,[gun.Id],door)!=null)
            throw new Exception($"Bunkereingang {door} nicht erreicht · {unit.Cell}");
        Click(active.Screen(door));
        Press(Key.C);
        active._Process(1);
        ScrollMap(active,door,MouseButton.WheelUp,10);
        active._Process(1);
        if (!match.View.Own.Single(p=>p.Id==soldier.Id).Underground(match.View.Tick) ||
            match.View.BunkerHits[door]!=1)
            throw new Exception("Bunker ohne Schutz");
        await Frame();
        await Capture("Bunker");
        GD.Print("BUNKER OK");
    }

    private void PickByNumber(Key digit,bool shift=false)
    {
        using var z=new InputEventKey { Keycode=Key.Z, Pressed=true, ShiftPressed=shift };
        GetViewport().PushInput(z,true);
        Press(digit,shift:shift);
        z.Pressed=false;
        GetViewport().PushInput(z,true);
    }

    private async Task CheckSideSwitch(Main active)
    {
        var match = active.Current;
        var initial = match.Player;
        for (int i=0;i<2;i++)
        {
            var side = match.Player;
            if (match.View.Platoons.Length!=3 || !match.View.UnlimitedSupply || match.Selection.Count!=0)
                throw new Exception($"Übungsaufstellung {side}");
            for (int step=0;step<32;step++)
            {
                Click(active.FieldArea.GetCenter(),MouseButton.WheelDown);
                active.AdvanceCamera(.1f);
            }
            await Drawn();
            await Capture("Übersicht-"+active.Location.Name+"-"+side);
            Require(active.Markers.Count==3 && active.Markers.All(m=>m.Selected==0),
                $"Eigene Züge nach F3 {side} · {active.Markers.Count} · {active.CameraState}");
            var before=match.View;
            PickByNumber(Key.Key1);
            Require(match.Selection.SetEquals(before.Members(1).Select(p=>p.Id)),"Z + 1");
            PickByNumber(Key.Key2,shift:true);
            Require(match.Selection.SetEquals(before.Members(1).Concat(before.Members(2)).Select(p=>p.Id)),
                "Umschalt + Z + 2");
            PickByNumber(Key.Key1,shift:true);
            PickByNumber(Key.Key0);
            Require(match.Selection.SetEquals(before.Members(2).Select(p=>p.Id)) &&
                before.Platoons.SequenceEqual(match.View.Platoons) && before.Own.SequenceEqual(match.View.Own) &&
                match.View.Training.Count==0,"Umschalt + Z + 1 und freie Zugnummer ohne Folgebefehl");
            Click(active.SidebarRow(i).GetCenter(),twice:true);
            active._Process(.25);
            if (match.Selection.Count!=13)
                throw new Exception($"Zugauswahl {side}");
            Click(active.DirectButton(Key.X).GetCenter());
            var selected = match.View.Members(i+1).Where(p=>p.ManualBayonet).ToArray();
            if (selected.Length!=6 || selected.Any(p=>p.Kind!=Kind.Infantry))
                throw new Exception($"Bajonett per Klick {side}");
            await Frame();
            await Capture($"Übung-{active.Location.Name}-{side}");
            Press(Key.X);
            Press(Key.G);
            Require(match.View.Platoons[i].Order is { Task:Mission.Assault } attack &&
                Battle.EnemyTrench(active.Location,side,attack.Goal) &&
                match.View.Members(i+1).Count(match.View.BayonetActive)==6,
                $"Grabenangriff per G · {side}");
            ScrollMap(active,selected[0].Cell,MouseButton.WheelDown,36);
            var trench=match.View.Board.Trenches.First(c=>Battle.EnemyTrench(active.Location,side,c) &&
                c.Y==12 && active.FieldArea.HasPoint(active.Screen(c)));
            Click(active.Screen(trench));
            Require(match.View.Platoons[i].Order is { Task:Mission.Assault } chosen && chosen.Goal==trench,
                $"Grabenangriff per Linksklick · {side}");
            Press(Key.Z);
            if (match.View.Own.Any(p=>p.ManualBayonet) || match.View.Platoons[i].Order?.Task!=Mission.Capture)
                throw new Exception($"Bajonett per X oder Zugbefehl {side}");
            if (i==0) Press(Key.F3);
            else Click(active.SideButton.GetCenter());
            if (match.Player==side || active.Player!=match.Player || match.Selection.Count!=0)
                throw new Exception($"Seitenwechsel {side}");
        }
        if (match.Player!=initial || match.View.Platoons[0].Order?.Task!=Mission.Capture)
            throw new Exception("Seitenwechsel hat einen Auftrag gelöscht");
        Press(Key.F3);
        RestartGame();
        if (match.Player!=initial || match.View.Platoons.Any(g=>g.Order!=null))
            throw new Exception("Startseite nach Neustart");
        Click(active.SidebarRow(0).GetCenter(),twice:true);
        var members=match.View.Members(1).ToArray();
        var medic=members.Single(p=>p.Kind==Kind.Medic);
        var infantry=members.First(p=>p.Kind==Kind.Infantry);
        active.CheckMissionButtons(members.Length);
        active.CheckSection(Main.OrderMenu.General,"Deckung","Stellung","Freigeben","Halt","Angreifen");
        active.CheckSection(Main.OrderMenu.Skills,"Bajonett","Versorgen");
        Click(active.ListButton(Main.OrderMenu.Skills).GetCenter());
        Require(active.MenuFits(Main.OrderMenu.Skills),"Spezialfähigkeiten des Zugs");
        await Drawn();
        await Capture("Spezialfähigkeiten-"+active.Location.Name);
        Click(active.OrderRect(OrderKind.Ambush).GetCenter());
        Require(!active.CommandsOpen && active.PlottingAmbush,"Hinterhalt aus den Spezialfähigkeiten");
        Press(Key.Escape);
        Click(active.Marker(infantry));
        Press(Key.V);
        Click(active.Marker(members.Single(p=>p.Kind==Kind.Officer)));
        active.CheckSection(Main.OrderMenu.Platoon,"Position","Verteidigen","Patrouille","Einnehmen","Rückzug");
        active.CheckMissionButtons(members.Length-1);
        Press(Key.G);
        Require(match.View.Platoons[0].Order?.Task==Mission.Assault &&
            match.View.Platoons.Skip(1).All(g=>g.Order==null) && active.ActiveOrder(Key.G),
            "G beim Offizier");
        Press(Key.G,shift:true);
        Require(match.Selection.SetEquals([members.Single(p=>p.Kind==Kind.Officer).Id]) &&
            match.View.Platoons.All(g=>g.Order?.Task==Mission.Assault) &&
            match.View.Members(1).Single(p=>p.Id==infantry.Id).CanRelease,
            "Umschalt + G verändert Auswahl oder persönlichen Auftrag");
        Click(active.ListButton(Main.OrderMenu.Platoon).GetCenter());
        Require(active.MenuFits(Main.OrderMenu.Platoon),"Zielwahl im Offiziersmenü");
        Click(active.ZoneButton(1).GetCenter());
        Require(match.View.Platoons[0].Order is { Task:Mission.Capture,Zone:1 },"Ziel B für den Zug");
        Press(Key.Z);
        Require(active.ActiveOrder(Key.Z),"Zugauftrag nicht markiert");
        var releaseButton=active.DirectButton(Key.J);
        Press(Key.S);
        Require(!active.ActiveOrder(Key.Z) && active.ActiveOrder(Key.S),"Halt und Zugmarsch zugleich aktiv");
        Require(releaseButton==active.DirectButton(Key.J),"Halt verschiebt die Freigabe des Offiziers");
        Click(releaseButton.GetCenter());
        Require(active.ActiveOrder(Key.Z) && match.View.Members(1).Single(p=>p.Id==infantry.Id).CanRelease,
            "Freigabe beim Offizier löst persönlichen Befehl");
        Press(Key.T);
        Require(active.ActiveOrder(Key.T),"Rückzug des Zugs nicht markiert");
        Press(Key.S);
        Require(!active.ActiveOrder(Key.T) && match.View.Platoons[0].Status(match.View)=="Hält · J",
            "Rückzug bleibt nach Halt markiert");
        Press(Key.T,shift:true);
        Require(match.Selection.SetEquals([members.Single(p=>p.Kind==Kind.Officer).Id]) &&
            match.View.Platoons.All(g=>g.Order?.Task==Mission.Retreat) &&
            match.View.Own.Count(p=>p.Withdrawing)==39,"Umschalt + T bei Offiziersauswahl");
        RestartGame();
        Press(Key.G,shift:true);
        Require(match.Selection.Count==0 && match.View.Platoons.All(g=>g.Order?.Task==Mission.Assault),
            "Umschalt + G ohne Auswahl");
        active._Process(5);
        Require(match.View.Platoons.All(g=>match.View.Members(g.Number).Any(p=>p.Station!=null)),
            "Keine Sturmziele nach Umschalt + G");
        Press(Key.T,shift:true);
        Require(match.Selection.Count==0 && match.View.Own.Count(p=>p.Withdrawing)==39 &&
            match.View.Platoons.All(g=>g.Order?.Task==Mission.Retreat && g.Screen==null),
            "Umschalt + T nach Grabenangriff ohne Auswahl");
        bool OwnTrench(Cell c)=>Battle.EnemyTrench(match.View.Map,match.Player.Other(),c);
        int seats=Math.Min(39,match.View.Board.Trenches.Count(OwnTrench));
        var goals=match.View.Own.Where(p=>p.Kind.GroundTroop())
            .Select(p=>p.Target ?? p.Cell).ToArray();
        Require(goals.Distinct().Count()==39 && goals.Count(OwnTrench)==seats,
            "Grabenplätze sofort nach Umschalt + T");
        active._Process(90);
        var troops=match.View.Own.Where(p=>p.Kind.GroundTroop()).ToArray();
        Require(troops.Select(p=>p.Cell).Distinct().Count()==39 && troops.All(p=>p.Target==null) &&
            troops.Count(p=>p.Automatic?.Trench==true && OwnTrench(p.Cell))==seats &&
            troops.Count(p=>p.Underground(match.View.Tick))==39-seats,
            "Graben- und Bunkerbesetzung mit drei Zügen");
        Press(Key.Q);
        Press(Key.C);
        active._Process(1);
        await Drawn();
        await Capture("Gesamtrückzug-"+active.Location.Name);
        RestartGame();
        Click(active.SidebarRow(0).GetCenter(),twice:true);
        Click(active.Marker(members.First(p=>p.Kind==Kind.Flame)));
        active.CheckSection(Main.OrderMenu.Skills,"Graben stürmen");
        Click(active.Marker(medic));
        active.CheckSection(Main.OrderMenu.Skills,"Versorgen");
        Require(!active.OrderRect(OrderKind.Attack).HasArea() && !active.OrderRect(OrderKind.Capture).HasArea(),
            "Sanitäter mit unpassenden Befehlen");
        Click(active.ZoneBadge(0),ctrl:true);
        await Drawn();
        Require(active.DeckText.Contains("zuerst einen Trupp"),"Ungeeignete Auswahl");
        Click(active.Marker(infantry),shift:true);
        Click(active.ZoneBadge(0),MouseButton.Right);
        await Drawn();
        Require(active.DeckText.Contains("1 von 2 bestätigt") &&
            match.View.Own.Single(p=>p.Id==medic.Id).Assignment==null &&
            match.View.Own.Single(p=>p.Id==infantry.Id).Assignment?.Kind==OrderKind.Capture,"Teilannahme "+active.DeckText);
        await Capture("Teilannahme");
        RestartGame();
        GD.Print($"SEITENWECHSEL UND BAJONETT OK {active.Location.Name}");
    }

    private async Task CheckAmbush(Main active)
    {
        var match = active.Current;
        var map = active.Location;
        Click(active.Marker(match.View.Members(1).First(p=>p.Kind==Kind.Infantry)));
        Piece Squad() => match.View.Own.Single(p=>match.Selection.Contains(p.Id));
        if (Squad().Kind!=Kind.Infantry) throw new Exception("Infanterie für Hinterhalt fehlt");
        active.CheckSection(Main.OrderMenu.Skills,"Hinterhalt","Graben stürmen","Bajonett");
        var sites = Battle.AmbushSites(match.View,match.Selection);
        var centre = new Cell(map.Board.Width/2,10);
        var site = sites.Keys.Where(c=>map.IsVillage ? match.View.StandingHouse(c) : map.Crater(c))
            .MinBy(c=>c.Distance(centre));
        Press(Key.V);
        var button = InfantryOrder(active,OrderKind.Ambush);
        active._Process(0);
        await Capture($"Hinterhalt-{map.Name}-Menü");
        Click(button);
        Click(active.Screen(map.Base(match.Player)));
        Press(Key.Escape);
        if (match.Match.Paused || !Squad().CanRelease)
            throw new Exception("Ungültiges Ziel oder Esc beendet Stellung");
        Press(Key.H,shift:true);
        active._Process(0);
        await Capture($"Hinterhalt-{map.Name}-Ziel");
        Click(active.Screen(site));
        if (Squad().Assignment is not AmbushOrder || Squad().Target!=site)
            throw new Exception($"Hinterhalt über Umschalt + H fehlt · {site} · {Squad().Target}");
        for (int i=0;i<320 && Squad().Target!=null;i++)
            active._Process(Session.StepSeconds);
        Press(Key.C);
        active._Process(1);
        if (Squad().Cell!=site || Squad().Assignment is not AmbushOrder { Hidden:false, ReadyAt:not null })
            throw new Exception($"Hinterhalt Vorbereitung {map.Name} · {Squad().Cell} statt {site}");
        await Capture($"Hinterhalt-{map.Name}-Vorbereitung");
        Press(Key.F2);
        active._Process(4);
        Press(Key.F2);
        if (Squad().Concealed) throw new Exception("Vorbereitung in F2 weitergelaufen");
        active._Process(2);
        if (!Squad().Concealed || !match.View.BayonetActive(Squad()) || Squad().Garrisoned!=map.IsVillage)
            throw new Exception($"Hinterhalt Tarnung fehlt · {map.Name}");
        await Capture($"Hinterhalt-{map.Name}-Verborgen");
        int id = Squad().Id;
        Press(Key.F3);
        // Walk up to the site from the other side. The preview, map and
        // minimap must still look empty while the tile is already in sight.
        var opposite = Battle.AmbushSites(match.View,match.View.Own.Select(p=>p.Id))[site];
        match.Select([opposite],false);
        Click(active.Screen(site),MouseButton.Right);
        for (int i=0;i<320 && !Squad().Cell.Within(site,3);i++)
            active._Process(Session.StepSeconds);
        if (!match.View.Visible(site) || match.View.Contacts.Any(p=>p.Id==id) ||
            !Battle.AmbushSites(match.View,[opposite]).ContainsKey(site))
            throw new Exception("Gegner sieht den Hinterhalt oder erreicht das Ziel nicht");
        await Capture($"Hinterhalt-{map.Name}-Gegensicht");
        Press(Key.F3);
        Click(active.Marker(match.View.Own.Single(p=>p.Id==id)));
        for (int i=0;i<64 && Squad().Concealed;i++)
            active._Process(Session.StepSeconds);
        if (Squad().Id!=id || Squad().Assignment is not AfterAmbush || !Squad().CanRelease)
            throw new Exception("Hinterhalt nicht ausgelöst");
        await Capture($"Hinterhalt-{map.Name}-Ausgelöst");
        Click(InfantryOrder(active,OrderKind.Ambush));
        Click(active.Screen(site));
        if (Squad().Assignment is not AmbushOrder) throw new Exception("Erneuter Hinterhalt über Menü");
        Press(Key.S);
        if (Squad().Id!=id || !Squad().Halted || Squad().Concealed)
            throw new Exception("Halt im Hinterhalt");
        RestartGame();
        GD.Print($"HINTERHALT OK {map.Name}");
    }

    private void CheckInfantrySwitch(Main active)
    {
        var match = active.Current;
        var side = match.Player;
        var soldier = match.View.Own.Single(p=>p.Kind==Kind.Infantry);
        Click(active.Screen(soldier.Cell));
        Press(Key.F3);
        Press(Key.X);
        if (match.Player!=side || !match.View.Own.Single(p=>p.Id==soldier.Id).ManualBayonet)
            throw new Exception("Bajonett oder Spielerseite im Gefecht");
        Click(active.Special("Bajonett").GetCenter());
        if (match.View.Own.Any(p=>p.ManualBayonet))
            throw new Exception("Bajonett im Gefecht abnehmen");
        RestartGame();
    }

    private async Task CheckExercise()
    {
        Press(Key.F1);
        await Frame();
        if (!reference.Visible || reference.Size.X<1240)
            throw new Exception($"Tastenübersicht fehlt {reference.Size}");
        await Capture("Erste-Handgriffe");
        Press(Key.Tab);
        if (!allKeys) throw new Exception("Tastenliste fehlt");
        await Capture("Tasten");
        Press(Key.Escape);
        Click(exercise.GetGlobalRect().GetCenter());
        await Frame();
        await Capture("Übung-Menü");
        Click(start.GetGlobalRect().GetCenter());
        await Frame();
        var active = game ?? throw new Exception("Übung nicht gestartet");
        active.SetProcess(false);
        var match = active.Current;
        Press(Key.F1);
        Click(CloseKeys.GetCenter());
        if (reference.Visible || !match.Match.Paused)
            throw new Exception("Tastenübersicht hat die Einweisung beendet");
        Press(Key.Enter);
        await CheckSideSwitch(active);
        await CheckAmbush(active);
        await CheckAirfieldKey(active,false);
        Press(Key.H);
        Press(Key.N);
        var site = match.View.Map.Base(match.Player) with { Y=13 };
        Click(active.Screen(site));
        active._Process(3);
        Click(active.KeyButton.GetCenter());
        active._Process(30);
        if (!reference.Visible || !match.Match.Paused || match.View.Tick!=12)
            throw new Exception("Tastenübersicht pausiert nicht");
        Press(Key.F1);
        active._Process(5);
        Click(active.Screen(site));
        Press(Key.Key2);
        active._Process(6);
        if (!active.Practice || match.View.Own.Count(p=>p.Kind==Kind.Sniper)!=7 ||
            !match.View.UnlimitedSupply || match.View.Finished || match.View.Contacts is not [{ Kind:Kind.HQ }])
            throw new Exception("Übung oder Scharfschützen fehlen");
        Press(Key.Escape);
        active._Process(1);
        await Capture("Übung");
        var post = new Cell(2,8);
        var target = new Cell(6,8);
        var soldier = match.View.Own.Single(p=>p.Kind==Kind.Sniper && p.PlatoonNumber==null);
        Click(active.Marker(soldier));
        if (!match.Selection.SetEquals([soldier.Id]))
            throw new Exception($"Neue Einheit für die Vorwarnung fehlt · {soldier.Cell}");
        Click(active.Screen(new(5,8)),MouseButton.Right);
        ProduceField(active,post);
        Click(active.Screen(post));
        Press(Key.F,shift:true);
        Click(active.Screen(target));
        active._Process(.25);
        if (!match.View.Own.Any(p=>p.Id==soldier.Id && p.Response is {Shell:true}) ||
            !active.WarningPlaying || match.View.Breaches.Contains(target))
            throw new Exception($"Artilleriewarnung vor dem Einschlag fehlt · {match.View.Own.Single(p=>p.Id==soldier.Id).Cell}");
        await Capture("Vorwarnung");
        active._Process(Battle.WarningTicks*Session.StepSeconds);
        if (!match.View.Breaches.Contains(target))
            throw new Exception("Einschlag nach Vorwarnung fehlt");
        RestartGame();
        Press(Key.H);
        Press(Key.N);
        Click(active.Screen(site));
        active._Process(8);
        Click(active.Screen(site));
        Press(Key.Key1);
        Click(active.RecruitButton(0,1).GetCenter());
        Press(Key.Key2);
        Press(Key.Key3);
        Press(Key.P);
        Press(Key.Escape);
        active._Process(86);
        var recruits = match.View.Own.Where(p=>p.Automatic!=null).ToArray();
        bool InPosition(Piece p)
        {
            bool trench = p.Kind!=Kind.Pioneer;
            return p.Target==null && p.Automatic?.Trench==trench &&
                match.View.Board.Trenches.Contains(p.Cell)==trench;
        }
        if (recruits.Length!=9 || !recruits.All(InPosition))
            throw new Exception("Verteilung nach gemischter Ausbildung");
        Press(Key.Q);
        for (int i=0;i<3;i++)
            Click(active.SidebarRow(i).GetCenter(),shift:true);
        if (!match.Selection.SetEquals(recruits.Select(p=>p.Id)))
            throw new Exception("Auswahl der neuen Trupps fehlgeschlagen");
        Press(Key.C);
        active._Process(1);
        var trained = recruits.First(p=>p.Kind==Kind.Infantry);
        await Frame();
        await Capture("Grabenverteilung");
        Click(active.Marker(trained));
        Press(Key.S);
        active._Process(2);
        Piece Squad()=>match.View.Own.Single(p=>p.Id==trained.Id);
        if (Squad().Automatic!=null || Squad().Cell!=trained.Cell)
            throw new Exception("Halt beendet Automatik nicht");
        Press(Key.T);
        if (!Squad().Withdrawing || (Squad().Target ?? Squad().Cell)!=trained.Cell)
            throw new Exception("Rückzug räumt den bisherigen Grabenplatz");
        active._Process(65);
        if (Squad().Automatic is not {Trench:true} || !match.View.Board.Trenches.Contains(Squad().Cell))
            throw new Exception("Automatische Verteilung nach Rückzug fehlt");
        GD.Print("GRABENVERTEILUNG OK");
        RestartGame();
        await CheckPlatoon(active,site);
        RestartGame();
        await CheckForwardBarracks(active);
        RestartGame();
        await CheckBunker(active);
        RestartGame();
        await CheckAssault(active);
        RestartGame();
        if (!match.View.UnlimitedSupply || match.View.Own.Length!=40)
            throw new Exception("Übungsneustart");
        await LeaveExercise();

        Click(places[1].GetGlobalRect().GetCenter());
        Click(sides[1].GetGlobalRect().GetCenter());
        Click(start.GetGlobalRect().GetCenter());
        await Frame();
        active = game ?? throw new Exception("Übung in Pozières fehlt");
        active.SetProcess(false);
        Press(Key.Enter);
        await CheckSideSwitch(active);
        await CheckAmbush(active);
        await LeaveExercise();
        Click(levels[(int)Difficulty.Normal].GetGlobalRect().GetCenter());
        GD.Print("ÜBUNG UND TASTEN OK");
    }

    private async Task LeaveExercise()
    {
        Press(Key.Escape);
        await Frame();
        Press(Key.Tab);
        Press(Key.Tab);
        Press(Key.Enter);
        await Frame();
        if (game!=null || !practice)
            throw new Exception("Übung nicht verlassen");
    }
}
