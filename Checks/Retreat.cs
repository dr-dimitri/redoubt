using Redoubt;

internal static partial class PlatoonChecks
{
    private static void Withdrawal(Side side)
    {
        Cell At(int x,int y) => new(side==Blue ? x : 31-x,y);
        Battle Start(MarchTactic tactic,Kind enemy=Kind.Nest,bool trenches=false)
        {
            var game=Field(terrain:rows=>
            {
                if (trenches)
                    for (int y=2;y<=14;y++) rows[y][At(8,y).X]='L';
            });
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
        var direct=Start(MarchTactic.Flexible,trenches:true);
        direct.Advance();
        var column=direct.Observe(side);
        Require(column.Platoons.Single().Guard is {Number:1} detail &&
            column.Members(1).Where(p=>detail.Includes(p.Id)).All(p=>p.Target?.X==At(8,0).X && p.LastAttack==1),
            "Sicherung auf dem direkten Weg zum Graben");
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
        ReserveCover(side);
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
            Add(g,Kind.Sandbags,new(X(4),8),side);
            Add(g,Kind.Barracks,new(X(2),14),side);
            if (platoon)
            {
                Require(g.Enlist(side,[leader,medic,..ids])==null,"Grabenbesetzung vorbereiten");
                g.Order(side,[leader],OrderKind.Retreat);
            }
            else g.Order(side,ids,OrderKind.Retreat);
            var plans=g.Observe(side).Own.Where(p=>ids.Contains(p.Id)).ToArray();
            Require(plans.All(p=>p.Assignment?.Kind==OrderKind.Retreat && p.Target?.X==X(10)) &&
                plans.Select(p=>p.Target).Distinct().Count()==ids.Length,
                $"Grabenplätze beim Befehl reservieren · {side} · Zug={platoon} "+
                string.Join(" ",plans.Select(p=>$"{p.Cell}>{p.Target}")));
            Step(g,160);
            var view=g.Observe(side);
            var posted=view.Own.Where(p=>ids.Contains(p.Id)).ToArray();
            Require(posted.All(p=>p.Automatic is {AfterRetreat:true,Trench:true} && p.Target==null),
                "Graben nicht besetzt");
            if (platoon)
            {
                Require(view.Platoons.Single().Status(view)=="Graben verteidigen" &&
                    view.Members(1).Where(p=>p.Kind.SupportRole()).All(p=>p.Automatic?.Trench==true &&
                        view.Board.Trenches.Contains(p.Cell) && posted.Any(q=>p.Cell.Within(q.Cell,Platoon.Radius))),
                    "Offizier und Sanitäter gehen mit dem Zug in den Graben");
                g.RetreatAll(side);
                Step(g,4);
                Require(view.Members(1).All(p=>g.Observe(side).Own.Single(q=>q.Id==p.Id).Cell==p.Cell),
                    "Gesamtrückzug räumt eigene Linie");
            }
            return posted.Select(p=>p.Cell).ToArray();
        }
        Require(Seats(true).SequenceEqual(Seats(false)),"Rückzug ändert die Grabenverteilung");
        var shortMap=Field(terrain:rows=>
        {
            for (int y=5;y<=8;y++) rows[y][X(10)]=rows[y][X(6)]='L';
        }).Map;
        var crowded=new Battle(shortMap,1916,true,shortMap.Starts.Where(p=>p.Kind==Kind.HQ));
        int officer=Add(crowded,Kind.Officer,new(X(14),7),side);
        int[] team=[..Enumerable.Range(4,6).Select(y=>Add(crowded,Kind.Infantry,new(X(15),y),side))];
        Require(crowded.Enlist(side,[officer,..team])==null,"Kurze Front vorbereiten");
        crowded.RetreatAll(side);
        Piece[] Soldiers()=>crowded.Observe(side).Members(1).Where(p=>p.Kind==Kind.Infantry).OrderBy(p=>p.Id).ToArray();
        var seats=Soldiers().Select(p=>p.Target).ToArray();
        Require(seats.Distinct().Count()==6 && seats.Take(4).All(c=>c?.X==X(10)) &&
            seats.Skip(4).All(c=>c?.X==X(6)),"Zuerst die vier Frontplätze, dann der zweite Graben");
        Step(crowded,120);
        Require(Soldiers().Count(p=>p.Cell.X==X(10))==4 && Soldiers().Count(p=>p.Cell.X==X(6))==2 &&
            Soldiers().All(p=>p.Automatic?.Trench==true && p.Target==null),"Besetzung beider Gräben");
        Require(crowded.Command(side,[team[0]],new(X(12),8))==null,"Frontplatz räumen");
        Step(crowded,80);
        Require(Soldiers().Count(p=>p.Cell.X==X(10))==4 && Soldiers().Count(p=>p.Cell.X==X(6))==1,
            "Nachrücken aus dem zweiten Graben");

        // A temporary trip to a casualty must not cost a medic the last seat.
        var aidMap=Field(terrain:rows=>
        {
            rows[6][X(10)]=rows[8][X(10)]='L';
            rows[7][X(10)]='~';
        }).Map;
        var aid=new Battle(aidMap,1916,true,aidMap.Starts.Where(p=>p.Kind==Kind.HQ));
        aid.SetAutonomy(side,Autonomy.Manual);
        var seat=new Cell(X(10),7);
        int leader=Add(aid,Kind.Officer,new(X(10),6),side);
        int nurse=Add(aid,Kind.Medic,seat,side);
        int member=Add(aid,Kind.Infantry,new(X(10),8),side);
        int reserve=Add(aid,Kind.Pioneer,new(X(6),3),side);
        Require(aid.Enlist(side,[leader,nurse,member])==null,"Sanitätsdienst im Graben vorbereiten");
        aid.RetreatAll(side);
        Step(aid,50);
        int patient=Add(aid,Kind.Infantry,new(X(7),7),side,70);
        aid.Order(side,[patient],OrderKind.Stop);
        Piece Posted(int id)=>aid.Observe(side).Own.Single(p=>p.Id==id);
        Step(aid,15);
        Require(Posted(nurse).Cell!=seat && Posted(nurse).Treating==patient &&
            Posted(reserve).Target!=seat && Posted(reserve).Cell!=seat,"Grabenplatz während Behandlung freihalten");
        Step(aid,90);
        Require(Posted(patient).Health==Posted(patient).Stats.Health && Posted(nurse).Cell==seat &&
            Posted(nurse).Automatic?.Trench==true,"Sanitäter kehrt in den Graben zurück");
        aid.Command(side,[nurse],new(X(7),6));
        Step(aid,80);
        Require(Posted(reserve).Cell==seat,"Pionier übernimmt freigegebenen Grabenplatz");

        // A late arrival has to cross the only ladder in a fully manned line.
        var wall=Field(terrain:rows=>
        {
            for (int y=0;y<rows.Length;y++) rows[y][X(10)]=y==8 ? 'L' : '~';
            rows[8][X(6)]='L';
        }).Map;
        var full=new Battle(wall,1916,true,wall.Starts.Where(p=>p.Kind==Kind.HQ));
        var defenders=wall.Lines[(int)side].Front.ToDictionary(c=>Add(full,Kind.Infantry,c,side));
        full.RetreatAll(side);
        int extra=Add(full,Kind.Infantry,new(X(15),8),side);
        var rear=new Cell(X(6),8);
        full.Order(side,[extra],OrderKind.Retreat);
        Require(full.Observe(side).Own.Single(p=>p.Id==extra).Target==rear,
            "Zweiter Graben durch besetzte Leiter erreichbar");
        bool shared=false;
        for (int i=0;i<100;i++)
        {
            full.Advance();
            var group=full.OwnState(side).Own;
            Require(group.All(p=>!defenders.TryGetValue(p.Id,out var post) || p.Cell==post),
                "Verteidiger verlässt für den Durchgang seinen Posten");
            shared|=group.Single(p=>p.Id==extra).Cell==new Cell(X(10),8);
        }
        var settled=full.Observe(side).Own.ToDictionary(p=>p.Id);
        Require(shared && settled[extra].Cell==rear && settled[extra].Automatic?.Trench==true &&
            defenders.All(d=>settled[d.Key].Cell==d.Value && settled[d.Key].Automatic?.Trench==true),
            "Nachzügler erreicht den zweiten Graben durch die besetzte Leiter");

        foreach (var map in Somme.PracticeMaps.Concat(Somme.TrenchMaps))
        {
            var practice=new Battle(map,practice:true);
            CheckLine(practice,side);
            CheckLine(ForwardPlatoons(map,side),side);
            var line=map.Lines[(int)side];
            if (line.Rear.Count<6) continue;
            var wave=ForwardPlatoons(map,side,reinforcements:line.Front.Count+6-30);
            wave.RetreatAll(side);
            Step(wave,360);
            var posted=wave.Observe(side).Own.Where(p=>p.Automatic?.Trench==true && p.Target==null).ToArray();
            Require(line.Front.IsSubsetOf(posted.Select(p=>p.Cell)) &&
                posted.Count(p=>line.Rear.Contains(p.Cell) && p.Kind is Kind.Infantry or Kind.Sniper or Kind.Flame)==6 &&
                posted.Count(p=>line.Rear.Contains(p.Cell))==Math.Min(15,line.Rear.Count),
                $"Voller Graben · {map.Name} {side} · "+
                string.Join(" ",wave.Observe(side).Own.Where(p=>p.Kind.GroundTroop() &&
                    (p.Automatic?.Trench!=true || p.Target!=null)).Select(p=>$"{p.Id} {p.Cell}>{p.Target}")));
        }
    }

    // Repeat the full practice deployment in front of the trenches. Keep
    // each squad's lane and put it on the first free site beyond the line.
    private static Battle ForwardPlatoons(Scenario map,Side side,int reinforcements=0)
    {
        var troops=new Battle(map,practice:true).Observe(side).Own.Where(p=>p.Kind.GroundTroop());
        var game=new Battle(map,1916,true,map.Starts.Where(p=>p.Kind==Kind.HQ));
        var line=map.Lines[(int)side];
        var occupied=new HashSet<Cell>();
        int Deploy(Cell front,Kind kind)
        {
            var site=Enumerable.Range(4,14).Select(d=>line.Behind(front,-d))
                .First(c=>map.Board.Open(c) && !map.Board.Trenches.Contains(c) &&
                    map.Board.Route(front,c)!=null && occupied.Add(c));
            return Add(game,kind,site,side);
        }
        foreach (var group in troops.GroupBy(p=>p.PlatoonNumber))
        {
            var ids=group.Select(p=>Deploy(line.Front.Single(c=>c.Y==p.Cell.Y),p.Kind)).ToArray();
            Require(game.Enlist(side,ids)==null,"Zug im Niemandsland aufstellen");
        }
        foreach (var front in line.Front.OrderBy(line.Lane).Take(reinforcements))
            Deploy(front,Kind.Infantry);
        return game;
    }

    private static void CheckLine(Battle game,Side side)
    {
        var map=game.Map;
        var line=map.Lines[(int)side];
        var result=game.RetreatAll(side);
        var before=game.Observe(side);
        Require(before.Platoons.All(g=>g.Order?.Task==Mission.Retreat && g.Status(before)=="Graben besetzen") &&
            before.Own.Count(p=>p.Withdrawing)==39,$"Drei volle Züge · {map.Name} {side} {result} "+
                string.Join(" ",before.Own.Where(p=>p.Waiting).Select(p=>$"{p.Kind} {p.Id} {p.Cell}>{p.Target}"))+
                $" · Front {line.Front.Count}");
        static bool Fighter(Piece p)=>p.Kind is Kind.Infantry or Kind.Sniper or Kind.Flame;
        int front=Math.Min(39,line.Front.Count);
        int rear=Math.Min(39-front,line.Rear.Count);
        // Check the destinations from the moment of the order, including
        // any reassignment in transit. Final positions alone miss an HQ detour.
        for (int i=0;i<360;i++)
        {
            var troops=game.OwnState(side).Own.Where(p=>p.Kind.GroundTroop()).ToArray();
            var seats=troops.Select(p=>p.Target ?? p.Cell).ToArray();
            Require(seats.Distinct().Count()==39 && seats.Count(line.Front.Contains)==front &&
                seats.Count(line.Rear.Contains)==rear && troops.Where(Fighter).All(p=>line.Front.Contains(p.Target ?? p.Cell)) &&
                TrafficChecks.SeparateStops(troops,game.Tick) &&
                troops.Where(p=>p.ReservedBunker!=null).GroupBy(p=>p.ReservedBunker)
                    .All(g=>g.Count()<=Battle.BunkerCapacity) &&
                troops.All(p=>p.Assignment is RetreatToPost || p.Automatic?.AfterRetreat==true),
                $"Grabenplätze · {map.Name} {side} · Schritt {game.Tick} · "+string.Join(" ",seats));
            game.Advance();
        }
        var view=game.Observe(side);
        var settled=view.Own.Where(p=>p.Kind.GroundTroop()).ToArray();
        Require(settled.All(p=>p.Passage==null && p.Target==null) && settled.Select(p=>p.Cell).Distinct().Count()==39,
            $"39 getrennte Endplätze · {map.Name} {side}");
        var missing=view.Own.Where(p=>Fighter(p) && (p.Automatic?.Trench!=true ||
            p.Target!=null || !line.Front.Contains(p.Cell))).ToArray();
        Require(missing.Length==0,$"Rückkehr zur Linie · {map.Name} {side} "+
            string.Join(" ",missing.Select(p=>$"{p.Id} {p.Cell}>{p.Target}")));
        var support=view.Own.Where(p=>p.Kind.SupportRole() || p.Kind==Kind.Pioneer).ToArray();
        Require(support.Count(p=>p.Underground(game.Tick))==39-front-rear,
            $"Bunkerplätze bei voller Linie · {map.Name} {side} · "+
            string.Join(" ",support.Select(p=>$"{p.Kind} {p.Cell} B{p.ReservedBunker}")));
        Require(support.Count(p=>p.Automatic?.Trench==true)==front+rear-30 && support.All(p=>
            p.Automatic?.AfterRetreat==true && p.Target==null && !line.BeyondFront(p.Cell) &&
            p.Automatic.Trench==view.Board.Trenches.Contains(p.Cell)),
            $"Grabenplätze der Unterstützung · {map.Name} {side} · "+
            string.Join(" ",support.Select(p=>$"{p.Kind} {p.Cell}>{p.Target}")));
    }
}
