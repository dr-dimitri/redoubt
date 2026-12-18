using Redoubt;

internal static partial class PlatoonChecks
{
    private static void Withdrawal(Side side)
    {
        Cell At(int x,int y) => new(side==Blue ? x : 31-x,y);
        Battle Start(MarchTactic tactic,Kind enemy=Kind.Nest)
        {
            var game=Field();
            int leader=Add(game,Kind.Officer,At(15,8),side);
            int[] ids=[leader,Add(game,Kind.Medic,At(14,9),side),Add(game,Kind.Flame,At(16,6),side),
                Add(game,Kind.Infantry,At(17,8),side,60)];
            var team=ids.Concat(new[]{6,7,9,10}.Select(y=>Add(game,Kind.Sniper,At(17,y),side))).ToArray();
            Add(game,Kind.Sandbags,At(5,8),side);
            Add(game,enemy,At(19,8),side.Other());
            Require(game.Enlist(side,team)==null && game.SetTactic(side,1,tactic)==null &&
                game.DirectPlatoon(side,1,Mission.Retreat)==null,"Rückzug vorbereiten");
            return game;
        }
        foreach (var tactic in Enum.GetValues<MarchTactic>())
        {
            var game=Start(tactic);
            BattleView View()=>game.Observe(side);
            Platoon Group()=>View().Platoons.Single();
            var before=View().Members(1).ToDictionary(p=>p.Id);
            Step(game,1);
            var first=Group().Guard;
            bool leap=tactic is MarchTactic.Bounding or MarchTactic.Flexible;
            Require(first!=null && first.Number==(leap ? 1 : 0) && first.Covering.Length==(leap ? 2 : 1),
                $"Falsche Nachhut {side} {tactic} · {first}");
            var troops=View().Members(1).ToArray();
            Require(troops.Where(p=>first!.Covering.Contains(p.Id)).All(p=>p.Kind==Kind.Sniper &&
                p.Cell==before[p.Id].Cell && p.LastAttack==game.Tick) &&
                troops.Any(p=>p.Cell!=before[p.Id].Cell && p.LastAttack==game.Tick),"Gegenfeuer beim Absetzen");
            Require(troops.All(p=>p.Target==before[p.Id].Target),"Rückzugsplätze geändert");
            if (leap)
            {
                for (int i=0;i<15 && Group().Guard?.Number==1;i++) game.Advance();
                var next=Group().Guard;
                Require(next?.Number==2 && next.Covering.ToHashSet().SetEquals(first!.Departures.Keys) &&
                    next.Departures.Keys.ToHashSet().SetEquals(first.Covering) &&
                    View().Members(1).Where(p=>next.Covering.Contains(p.Id)).All(first.Ready),
                    $"Ablösung vor Ankunft oder ausgeblieben · {side} {tactic} {Group()}");
            }
            Step(game,170);
            Require(Group().Guard==null && View().Members(1).All(p=>p.Automatic?.AfterRetreat==true),
                $"Nachhut zurückgelassen · {side} {tactic}");
        }
        var light=Start(MarchTactic.Flexible,Kind.Infantry);
        light.Advance();
        Require(light.Observe(side).Platoons.Single().Guard?.Number==0,"Leichter Beschuss");
        var lost=Start(MarchTactic.Bounding);
        lost.Advance();
        int nest=lost.Observe(side.Other()).Own.Single(p=>p.Kind==Kind.Nest).Id;
        lost.Dismantle(side.Other(),nest);
        lost.Advance();
        Require(lost.Observe(side).Platoons.Single().Guard==null &&
            lost.Observe(side).Platoons.Single().Status(lost.Observe(side))=="Rückzug · Sammeln",
            "Nachhut bleibt nach Kontaktverlust");
        var shell=Start(MarchTactic.Bounding);
        int gun=Add(shell,Kind.Field,At(23,6),side.Other());
        Require(shell.Command(side.Other(),[gun],At(17,6))==null,"Beschuss der Nachhut");
        shell.Advance();
        var watch=shell.Observe(side).Members(1).Single(p=>p.Cell==At(17,6));
        Require(shell.Observe(side).Platoons.Single().Guard!.Covering.Contains(watch.Id) &&
            watch.WarningUntil>shell.Tick,"Nachhut nicht gewarnt");
        shell.Advance();
        Require(shell.Observe(side).Platoons.Single().Guard==null &&
            shell.Observe(side).Own.Single(p=>p.Id==watch.Id).Cell!=watch.Cell,"Einschlag unterbricht Nachhut nicht");
        Step(shell,watch.WarningUntil-shell.Tick-1);
        var escaped=shell.Observe(side).Own.Single(p=>p.Id==watch.Id);
        Require(escaped.Withdrawing && !shell.Observe(side).Incoming.Any(s=>s.Impact.Contains(escaped.Cell)),
            $"Nachhut bleibt im Einschlag · {side} {escaped.Cell}");
        var cancel=Start(MarchTactic.Bounding);
        cancel.Advance();
        var guard=cancel.Observe(side).Platoons.Single().Guard!.Covering[0];
        cancel.Order(side,[guard],OrderKind.Hold);
        Require(cancel.Observe(side).Platoons.Single().Guard==null,"Einzelauftrag löst Nachhut nicht");
        Step(cancel,5);
        Require(cancel.Observe(side).Own.Single(p=>p.Id==guard).Assignment?.Kind==OrderKind.Hold,
            "Einzelauftrag von der Nachhut verdrängt");
    }

    private static void AllFoot(Side side)
    {
        var match=new Session(()=>Field(),side,Difficulty.Normal);
        var game=match.Match;
        int leader=Add(game,Kind.Officer,new(15,9),side);
        int soldier=Add(game,Kind.Infantry,new(13,9),side);
        int medic=Add(game,Kind.Medic,new(14,10),side);
        int pioneer=Add(game,Kind.Pioneer,new(10,11),side);
        int plane=Add(game,Kind.Biplane,new(10,5),side);
        int gun=Add(game,Kind.Field,new(10,7),side);
        Require(game.Enlist(side,[leader,soldier,medic])==null && game.Command(side,[plane],new(14,7))==null &&
            game.Command(side,[gun],new(15,7))==null,"Gesamtrückzug vorbereiten");
        game.Order(side,[soldier,pioneer],OrderKind.Hold);
        var before=match.View;
        game.Paused=true;
        match.RetreatAll();
        Require(match.View.Own.SequenceEqual(before.Own),"Gesamtrückzug trotz Pause");
        game.Paused=false;
        match.RetreatAll();
        Require(match.Selection.Count==0 && match.View.Platoons.Single().Order?.Task==Mission.Retreat &&
            match.View.Own.Where(p=>p.Kind.GroundTroop()).All(p=>p.Withdrawing) &&
            before.Own.Where(p=>!p.Kind.GroundTroop()).All(p=>match.View.Own.Contains(p)) &&
            !game.Observe(side.Other()).Own.Any(p=>p.Withdrawing),"Reichweite von Umschalt + T");
        match.Select([gun],false);
        game.Order(side,[leader,soldier,medic,pioneer],OrderKind.Stop);
        match.RetreatAll();
        Require(match.Selection.SetEquals([gun]) && match.View.Own.Where(p=>p.Kind.GroundTroop()).All(p=>p.Withdrawing),
            "Gesamtrückzug bei Geschützauswahl");

        var house=Field(terrain:rows=>rows[8][15]='#');
        int officer=Add(house,Kind.Officer,new(15,9),side);
        int engineer=Add(house,Kind.Pioneer,new(16,9),side);
        var site=new Cell(17,9);
        Add(house,Kind.Nest,site,side,100);
        Require(house.Enlist(side,[officer,engineer])==null &&
            house.Command(side,[officer],new(15,8),occupy:true)==null &&
            house.Command(side,[engineer],site)==null,"Hausbesatzung und Reparatur vorbereiten");
        house.Advance();
        Require(house.Observe(side).Members(1).Any(p=>p.BoundToHouse) &&
            house.Observe(side).Members(1).Any(p=>p.RepairOrder!=null),"Persönliche Aufträge vor Gesamtrückzug");
        house.RetreatAll(side);
        Step(house,30);
        Require(house.Observe(side).Members(1).All(p=>p.Withdrawing && !p.Garrisoned && p.RepairOrder==null),
            "Hausbesatzung oder Reparatur blockiert Gesamtrückzug");

        var closed=Field();
        int x=side==Blue ? 6 : 25;
        int[] wall=[..Enumerable.Range(0,17).Select(y=>Add(closed,Kind.Wire,new(x,y),side))];
        int[] team=[Add(closed,Kind.Officer,new(15,8),side),Add(closed,Kind.Infantry,new(15,9),side)];
        Require(closed.Enlist(side,team)==null,"Abgeschnittenen Zug bilden");
        closed.Order(side,team,OrderKind.Hold);
        closed.RetreatAll(side);
        Step(closed,8);
        var blocked=closed.Observe(side);
        Require(blocked.Members(1).All(p=>p.Withdrawing && p.Waiting && p.Target==null) &&
            blocked.Platoons.Single().Status(blocked)=="Rückweg blockiert","Rückzug bei gesperrtem Weg");
        Require(closed.Dismantle(side,wall[7])==null,"Rückweg freigeben");
        Step(closed,150);
        Require(closed.Observe(side).Members(1).All(p=>p.Automatic?.AfterRetreat==true && !p.Waiting),
            "Rückzug nach Öffnen des Wegs");
    }

    private static void AidOnRetreat(Side side)
    {
        var game=Field();
        int leader=Add(game,Kind.Officer,new(9,8),side);
        int medic=Add(game,Kind.Medic,new(9,9),side);
        int own=Add(game,Kind.Infantry,new(10,9),side,137);
        int other=Add(game,Kind.Infantry,new(8,9),side,30);
        int distant=Add(game,Kind.Infantry,new(17,9),side,5);
        Add(game,Kind.Balloon,new(18,9),side);
        Add(game,Kind.Sandbags,new(10,8),side);
        Require(game.Enlist(side,[leader,medic,own])==null &&
            game.DirectPlatoon(side,1,Mission.Retreat)==null,"Sanitätsdienst vorbereiten");
        Piece Unit(int id)=>game.Observe(side).Own.Single(p=>p.Id==id);
        game.Advance();
        Require(Unit(own).Health==139 && Unit(other).Health==30,"Zugkamerad vor fremdem Schwerverwundeten");
        Step(game,100);
        Require(Unit(own).Health==140 && Unit(other).Health==140 && Unit(distant).Health==5,
            "Fremde Verwundete nur in Zugsicht");
        int scout=Add(game,Kind.Sniper,new(15,9),side);
        game.Order(side,[scout],OrderKind.Hold);
        Require(game.Enlist(side,[leader,scout])==null,"Sicht erweitern");
        Step(game,160);
        Require(Unit(distant).Health==140 && Unit(medic).Cell.Within(Unit(leader).Cell,Platoon.Radius),
            $"Versorgung nach Sichtgewinn und Rückkehr · {Unit(medic).Cell} {Unit(distant).Health}");

        var march=Field(terrain:rows=>rows[8][15]='O');
        int officer=Add(march,Kind.Officer,new(15,7),side);
        int nurse=Add(march,Kind.Medic,new(15,8),side);
        int wounded=Add(march,Kind.Infantry,new(15,9),side,100);
        Require(march.Enlist(side,[officer,nurse,wounded])==null,"Zwischenhalt vorbereiten");
        march.Order(side,[wounded],OrderKind.Hold);
        march.Order(side,[officer],OrderKind.Retreat);
        march.Advance();
        var stop=march.Observe(side).Own.Single(p=>p.Id==nurse);
        Require(stop.Treating==wounded && stop.Assignment?.Kind==OrderKind.Retreat &&
            march.Observe(side).Own.Single(p=>p.Id==wounded).Health==102,"Versorgung am geschützten Zwischenhalt");
        Step(march,175);
        Require(march.Observe(side).Own.Single(p=>p.Id==nurse).Automatic?.AfterRetreat==true,
            "Sanitäter bleibt beim Absetzen zurück");
    }

    private static void ReturnToLine(Side side)
    {
        int X(int x)=>side==Blue ? x : 31-x;
        // Same initial cells, same entry order. The platoon must choose the
        // very same seats as the ordinary automatic distribution.
        Cell[] Seats(bool platoon)
        {
            var g=Field(terrain:rows=>
            {
                for (int y=0;y<rows.Length;y++)
                    rows[y][X(10)]=y%3==0 ? 'L' : '~';
            });
            int leader=Add(g,Kind.Officer,new(X(6),7),side);
            int medic=Add(g,Kind.Medic,new(X(7),7),side);
            int[] ids=[Add(g,Kind.Infantry,new(X(6),8),side),Add(g,Kind.Flame,new(X(8),8),side),
                Add(g,Kind.Sniper,new(X(6),9),side),Add(g,Kind.Infantry,new(X(8),9),side)];
            Add(g,Kind.Sandbags,new(X(7),8),side);
            Add(g,Kind.Barracks,new(X(2),14),side);
            if (platoon)
            {
                Require(g.Enlist(side,[leader,medic,..ids])==null,"Grabenbesetzung vorbereiten");
                g.Order(side,[leader],OrderKind.Retreat);
            }
            else g.Order(side,ids,OrderKind.Retreat);
            Step(g,160);
            var view=g.Observe(side);
            var posted=view.Own.Where(p=>ids.Contains(p.Id)).ToArray();
            Require(posted.All(p=>p.Automatic is {AfterRetreat:true,Trench:true} && p.Target==null),
                "Graben nicht besetzt");
            if (platoon)
            {
                Require(view.Platoons.Single().Status(view)=="Graben verteidigen" &&
                    view.Members(1).Where(p=>p.Kind.SupportRole()).All(p=>!view.Board.Trenches.Contains(p.Cell) &&
                        posted.Any(q=>p.Cell.Within(q.Cell,3))),"Führung und Sanitäter beim Zug");
                g.RetreatAll(side);
                Require(g.Observe(side).Members(1).Where(p=>p.Kind.SupportRole()).All(p=>p.SupportingRetreat),
                    "Offizier oder Sanitäter verlässt besetzte Linie");
                Step(g,4);
                Require(posted.All(p=>g.Observe(side).Own.Single(q=>q.Id==p.Id).Cell==p.Cell),
                    "Gesamtrückzug räumt eigene Linie");
            }
            return posted.Select(p=>p.Cell).ToArray();
        }
        Require(Seats(true).SequenceEqual(Seats(false)),"Rückzug ändert die Grabenverteilung");
        foreach (var map in Somme.Maps.Concat(Somme.TrenchMaps))
        {
            var game=new Battle(map,practice:true);
            var result=game.RetreatAll(side);
            var before=game.Observe(side);
            Require(before.Platoons.All(g=>g.Order?.Task==Mission.Retreat) &&
                before.Own.Count(p=>p.Withdrawing)==39,$"Drei volle Züge · {map.Name} {side} {result}");
            Step(game,360);
            var view=game.Observe(side);
            var fighters=view.Own.Where(p=>p.Kind is Kind.Infantry or Kind.Sniper or Kind.Flame).ToArray();
            var missing=fighters.Where(p=>p.Automatic?.Trench!=true || p.Target!=null ||
                !view.Board.Trenches.Contains(p.Cell)).ToArray();
            Require(fighters.Length==30 && missing.Length==0,$"Rückkehr zur Linie · {map.Name} {side} "+
                string.Join(" ",missing.Select(p=>$"{p.Id} {p.Cell}>{p.Target}")));
        }
    }
}
