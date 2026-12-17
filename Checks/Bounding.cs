using Redoubt;

internal static partial class TrafficChecks
{
    private static void Bounding(Side side)
    {
        Cell end=new(26,6);
        Battle Start(int count,Action<char[][]>? terrain=null,MarchTactic tactic=MarchTactic.Bounding)
        {
            var g=Course(side,terrain);
            var ids=column.Take(count+1).Select((c,i)=>Place(g,side,c,i==0 ? Kind.Officer : Kind.Infantry)).ToArray();
            Check(g.Enlist(side,ids)==null && g.SetTactic(side,1,tactic)==null &&
                g.DirectPlatoon(side,1,Mission.Position,end)==null,"Überschlagendes Vorgehen vorbereiten");
            return g;
        }
        Platoon Group(Battle g) => g.Observe(side).Platoons.Single();
        Piece Officer(Battle g) => Unit(g,side,2);
        void Guard(Battle g,Cell cell)
        {
            int id=Place(g,side.Other(),cell);
            g.Order(side.Other(),[id],OrderKind.Hold);
        }

        Cell defended=new(18,6);
        Battle Approach(MarchTactic tactic,int count=8)
        {
            var g=Start(count,tactic:tactic);
            Place(g,side,new(13,10)); // The observer can see the post, but cannot engage it.
            Guard(g,new(16,6));
            Check(g.DirectPlatoon(side,1,Mission.Position,defended)==null,"Verteidigtes Ziel");
            Step(g,side);
            return g;
        }
        foreach (var tactic in new[]{ MarchTactic.Flexible,MarchTactic.Objective })
        {
            var auto=Approach(tactic);
            var chosen=Group(auto);
            Check(chosen is { Contact:null,Screen:null,Bound.Number:1,Decision: { Choice.Action:MarchAction.Bounding,
                Reason:"Verteidigtes Ziel",Alternative.Action:MarchAction.Fight,Situation.Bound.GuardedGoal:true } } &&
                chosen.Tactic==tactic && chosen.Order?.Goal==defended && auto.Observe(side.Other()).Platoons.Length==0,
                $"Automatische Wahl · {tactic} · {chosen.Decision}");
            Check(auto.SetTactic(side,1,tactic)==null && Group(auto)==chosen,"Erneute Vorgabe beendet Sprung");
            for (int i=0;i<40 && Group(auto).Bound?.Number==1;i++) Step(auto,side);
            Check(Group(auto) is { Bound: { Number:2 } next,Decision.Choice.Action:MarchAction.Bounding } &&
                next.Moving.SequenceEqual(chosen.Bound!.Covering) && Group(auto).Order==chosen.Order,
                "Automatische Ablösung · "+Group(auto));
            Step(auto,side,160);
            Check(Group(auto) is { Bound:null,Decision:null } && Group(auto).Tactic==tactic &&
                Officer(auto).Cell==defended,"Auftrag nach automatischem Sprung");
            var cancel=Approach(tactic);
            Check(cancel.SetTactic(side,1,MarchTactic.Closed)==null &&
                Group(cancel) is { Bound:null,Decision:null } && Group(cancel).Order?.Goal==defended,
                "Manuelle Vorgabe übernimmt laufenden Sprung");
        }
        Check(Group(Approach(MarchTactic.Closed)) is { Bound:null,Decision:null } &&
            Group(Approach(MarchTactic.Bounding)) is { Bound:not null,Decision:null },
            "Manuelle Taktiken automatisch geändert");
        Check(Group(Approach(MarchTactic.Flexible,3)) is { Bound:null,Decision.Alternative:null },
            "Zu wenige freie Trupps für zwei Gruppen");
        var unseen=Start(8,tactic:MarchTactic.Flexible);
        Guard(unseen,new(16,6));
        Check(unseen.DirectPlatoon(side,1,Mission.Position,defended)==null,"Unbekannter Posten");
        Step(unseen,side);
        Check(Group(unseen) is { Bound:null,Decision:null },"Verdeckter Gegner löst Sprung aus");
        foreach (var mission in new[]{Mission.Capture,Mission.Patrol})
        {
            var g=Start(8,tactic:MarchTactic.Flexible);
            Guard(g,new(14,7));
            Guard(g,new(15,7));
            Check(g.DirectPlatoon(side,1,mission,end,column[0],zone:1)==null,"Marschauftrag vorbereiten");
            var job=Group(g).Order;
            Step(g,side);
            Check(Group(g) is { Bound:not null,Decision.Choice.Action:MarchAction.Bounding } && Group(g).Order==job,
                "Automatischer Sprung auf dem Weg zum Ziel · "+mission);
        }
        var danger=Start(8,tactic:MarchTactic.Flexible);
        Guard(danger,new(15,5));
        Guard(danger,new(15,7));
        Step(danger,side);
        Check(Group(danger) is { Bound:not null, Decision: { Reason:"Mehrere Gegner",Situation.Bound.Threats:2 } },
            "Mehrere Gegner auf dem Marschweg");
        int heldGuard=Group(danger).Bound!.Covering[0];
        danger.Order(side,[heldGuard],OrderKind.Stop);
        Check(Group(danger) is { Bound:null,Decision:null } && Unit(danger,side,heldGuard).Halted,
            "Einzelhalt überstimmt automatische Entscheidung");

        foreach (int count in new[]{3,4,5,8,12})
        {
            var g=Start(count);
            int swaps=0;
            for (int i=0;i<200 && Officer(g).Cell!=end;i++)
            {
                var before=g.Observe(side);
                var previous=before.Platoons.Single().Bound;
                Step(g,side);
                var v=g.Observe(side);
                var group=v.Platoons.Single();
                Check(group.Order?.Goal==end && group.Contact==null && group.Screen==null,
                    "Sprung ändert den Auftrag oder stellt eine Sicherung ab");
                if (group.Bound is not { } b) continue;
                var troops=v.Members(1).ToArray();
                var leader=troops.Single(p=>p.Id==group.Leader);
                Check(count>=4 && b.Moving.Length>=2 && b.Covering.Length>=2 &&
                    b.Moving.Concat(b.Covering).Distinct().Count()==count && !b.Includes(2) &&
                    troops.All(p=>!p.Directed && p.Cell.Within(leader.Cell,Platoon.Radius)),
                    "Stärke und Zusammenhalt beim Sprung");
                var guards=troops.Where(p=>b.Covering.Contains(p.Id)).ToArray();
                Check(guards.All(p=>p.Station==p.Cell && p.Cell==before.Own.Single(q=>q.Id==p.Id).Cell),
                    "Deckungsgruppe bewegt sich");
                if (previous==null || b.Started!=g.Tick) continue;
                int line=guards.Max(p=>p.Cell.X);
                Check(troops.Where(p=>b.Moving.Contains(p.Id)).All(p=>p.Station?.X>line),
                    "Die nächste Gruppe kommt nicht über die sichernde Gruppe hinaus");
                Check(previous.Moving.SequenceEqual(b.Covering) && previous.Covering.SequenceEqual(b.Moving) &&
                    b.Number==previous.Number+1 && b.Rear==previous.Front && b.Front.X>previous.Front.X &&
                    before.Members(1).Where(p=>previous.Moving.Contains(p.Id) || p.Id==2).All(p=>p.Station==p.Cell),
                    "Ablösung vor der Ankunft oder falsche Sprungrichtung");
                swaps++;
            }
            Check(Officer(g).Cell==end && Group(g).Bound==null && (count<4 ? swaps==0 : swaps>=3),
                $"Marschziel mit {count} Trupps · Wechsel {swaps}");
        }

        var mixed=Start(3);
        int medic=Place(mixed,side,new(8,8),Kind.Medic);
        mixed.Add(side,Kind.Infantry,new(7,8),0,Kind.Infantry.Info().Health/2);
        int wounded=mixed.Observe(side).Own.Single(p=>p.Cell==new Cell(7,8)).Id;
        Check(mixed.Enlist(side,[2,medic,wounded])==null,"Gemischter Zug");
        Step(mixed,side);
        Check(Group(mixed).Bound==null,"Sanitäter oder Verwundeten für den Sprung mitgezählt");
        int pioneer=Place(mixed,side,new(7,7),Kind.Pioneer);
        Check(mixed.Enlist(side,[2,pioneer])==null,"Pionier hinzufügen");
        Step(mixed,side);
        Check(Group(mixed).Bound is { } activeMixed && !activeMixed.Includes(medic) &&
            !activeMixed.Includes(wounded) && activeMixed.Includes(pioneer),"Zusammensetzung der Gruppen");

        var fire=Start(8);
        var enemy=Place(fire,side.Other(),new(11,10));
        fire.Order(side.Other(),[enemy],OrderKind.Hold);
        Step(fire,side);
        var first=Group(fire).Bound!;
        Check(first.Covering.Any(id=>Unit(fire,side,id).LastAttack==fire.Tick) &&
            first.Moving.Any(id=>Unit(fire,side,id).Cell!=column[id-2]) &&
            fire.Observe(side.Other()).Contacts.All(p=>p.PlatoonNumber==null && p.Station==null),
            "Sichern und Vorrücken beim Kontakt oder fremde Zugdaten sichtbar");

        var crossfire=Start(8,rows=>rows[4][9]='O');
        crossfire.SetAutonomy(side,Autonomy.Support);
        Guard(crossfire,new(9,3));
        Guard(crossfire,new(11,10));
        Step(crossfire,side);
        var moving=Unit(crossfire,side,6);
        Check(Group(crossfire).Bound is { } leap && leap.Moving.Contains(moving.Id) &&
            moving.LastAttack==crossfire.Tick && moving.Response?.Destination==new Cell(9,4),
            $"Deckungssuche unter Beschuss beim Sprung · {side} · {moving.Response}");
        Step(crossfire,side);
        Check(Group(crossfire) is { Bound:null, Tactic:MarchTactic.Bounding } &&
            Group(crossfire).Order?.Goal==end && Unit(crossfire,side,6).Cell==new Cell(9,4),
            "Deckungssuche unterbricht den Sprung und erhält das Marschziel");

        var direct=Start(4);
        Step(direct,side);
        var active=Group(direct).Bound!;
        Check(direct.DirectPlatoon(side,1,Mission.Position,new(-1,-1))!=null && Group(direct).Bound==active,
            "Abgelehnter Auftrag hebt Sprung auf");
        int held=active.Covering[0];
        direct.Order(side,[held],OrderKind.Stop);
        Check(Group(direct).Bound==null && Unit(direct,side,held).Halted,"Einzelhalt übergangen");
        Step(direct,side,6);
        Check(Group(direct).Bound==null && Unit(direct,side,held).Halted,"Halt als freie Deckung gezählt");

        var orders=Start(8);
        Step(orders,side);
        int detached=Group(orders).Bound!.Moving[0];
        Check(orders.Detach(side,1,[detached])==null && Group(orders).Bound==null &&
            Unit(orders,side,detached).Station==null,"Sprung nach Herauslösen");
        Step(orders,side);
        Check(orders.SetTactic(side,1,MarchTactic.Flexible)==null && Group(orders) is { Bound:null,Order.Goal:var goal } &&
            goal==end,"Taktikwechsel verliert Ziel");
        Check(orders.SetTactic(side,1,MarchTactic.Bounding)==null,"Taktik wieder einstellen");
        Step(orders,side);
        Check(orders.DirectPlatoon(side,1,Mission.Defend,new(14,6))==null && Group(orders).Bound==null,
            "Verteidigung übernimmt Sprung");
        Step(orders,side);
        Check(Group(orders).Bound==null,"Überschlagende Verteidigung");
        var retreat=Start(8);
        Step(retreat,side);
        Check(retreat.DirectPlatoon(side,1,Mission.Retreat)==null && Group(retreat).Bound==null,
            "Rückzug übernimmt Sprung");

        var patrol=Start(6);
        var home=Officer(patrol).Cell;
        Check(patrol.DirectPlatoon(side,1,Mission.Patrol,end,home)==null,"Patrouille");
        for (int i=0;i<240 && Group(patrol).Order!.Goal==end;i++) Step(patrol,side);
        Check(Group(patrol).Order!.Goal==home,"Patrouille wendet nicht");
        for (int i=0;i<20 && Group(patrol).Bound==null;i++) Step(patrol,side);
        Check(Group(patrol).Bound is { } reverse && reverse.Front.X<reverse.Rear.X,"Sprungrichtung nach Wende");
        var capture=Start(6);
        Check(capture.DirectPlatoon(side,1,Mission.Capture,zone:1)==null,"Einnahme");
        Step(capture,side);
        Check(Group(capture).Bound!=null,"Sprung bei der Einnahme fehlt");
        Step(capture,side,200);
        Check(Group(capture).Bound==null && capture.Observe(side).Members(1).Any(p=>p.Id!=2 &&
            capture.Map.Zones[1].Contains(p.Cell)),"Zielwache fehlt");

        void Passage(char[][] rows)
        {
            foreach (var row in rows.Where((_,y)=>y!=6))
                for (int x=11;x<=16;x++) row[x]='T';
            rows[column[2].Y][column[2].X]='.';
        }
        var cramped=Start(6,Passage,MarchTactic.Flexible);
        Guard(cramped,new(15,6));
        Step(cramped,side);
        Check(Group(cramped) is { Bound:null,Decision: { Choice.Action:MarchAction.Fight,Alternative:null },ResumeAt:0 },
            "Unmöglicher Sprung verändert die Entscheidung oder setzt eine Sperrfrist");
        var narrow=Start(6,Passage);
        Step(narrow,side);
        Check(Group(narrow).Bound==null,"Sprung ohne freie Plätze");
        Step(narrow,side,200);
        Check(Officer(narrow).Cell==end,"Zug an Engstelle aufgehalten");

        var blocked=Start(6);
        Step(blocked,side);
        var initial=Group(blocked).Bound!;
        var post=Unit(blocked,side,initial.Moving[0]).Station!.Value;
        int obstruction=Place(blocked,side,post,Kind.Sandbags);
        Step(blocked,side,8*Battle.TicksPerSecond);
        Check(Group(blocked) is { Bound:null,Order.Goal:var destination } && destination==end,
            "Blockierter Sprung hält den Zug fest");
        Check(blocked.Dismantle(side,obstruction)==null,"Hindernis entfernen");
        Step(blocked,side,200);
        Check(Officer(blocked).Cell==end,"Auftrag nach Engpass verloren");

        var lost=Start(8);
        Step(lost,side);
        int attacker=Place(lost,side.Other(),new(11,6));
        Check(lost.SetBayonet(side.Other(),[attacker],true)==null,"Führungsausfall vorbereiten");
        Step(lost,side);
        Check(Group(lost) is { Leader:null,Bound:null,Order.Task:Mission.Position } &&
            lost.Observe(side).Members(1).All(p=>p.Station==null),"Sprung ohne Offizier");
    }
}
