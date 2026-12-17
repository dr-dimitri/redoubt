using Redoubt;

internal static partial class TrafficChecks
{
    private static readonly Cell[] column =
    [
        new(10,6), new(10,7), new(11,8), new(9,8), new(9,5), new(8,6), new(10,5),
        new(8,5), new(9,6), new(9,4), new(8,4), new(10,4), new(7,6)
    ];

    private static void Tactics(Side side)
    {
        Cell end=new(24,6), flank=new(10,10);
        Battle Start(int count,Cell enemy,MarchTactic tactic=MarchTactic.Flexible,
            Kind kind=Kind.Infantry,Action<char[][]>? terrain=null,int? hp=null)
        {
            var game=Course(side,terrain);
            var ids=column.Take(count+1).Select((c,i)=>Place(game,side,c,i==0 ? Kind.Officer : Kind.Infantry)).ToArray();
            game.Add(side.Other(),kind,enemy,0,hp);
            game.Order(side.Other(),[game.Observe(side.Other()).Own.Single(p=>p.Cell==enemy).Id],OrderKind.Hold);
            Check(game.Enlist(side,ids)==null && game.SetTactic(side,1,tactic)==null &&
                game.DirectPlatoon(side,1,Mission.Position,end)==null,"Taktik vorbereiten");
            return game;
        }
        Platoon Group(Battle g) => g.Observe(side).Platoons.Single();
        Piece Leader(Battle g) => Unit(g,side,Group(g).Leader!.Value);
        foreach (var (count,expected) in new[]{ (5,0),(6,1),(7,1),(8,2),(12,2) })
        {
            var g=Start(count,flank);
            Step(g,side);
            var group=Group(g);
            Check((group.Contact?.Detail.Length ?? 0)==expected && group.Decision?.Situation.Fit==count,
                $"Sicherung bei {count} Trupps");
            if (expected==0) continue;
            var contact=group.Contact!;
            Check(!contact.Bypass && contact.Detail.All(id=>
                Unit(g,side,id) is {LastAttack:1} p && p.Station==p.Cell && p.Cell==column[id-2]) &&
                Leader(g).Cell.X>10 && group.Order?.Goal==end,"Sicherung schießt, Offizier marschiert");
            Check(g.Observe(side.Other()).Platoons.Length==0 &&
                g.Observe(side.Other()).Contacts.All(p=>p.Station==null && p.PlatoonNumber==null),
                "Sicherung der Gegenseite verraten");
            if (count>=8) Check(g.Observe(side).Members(1).Single(p=>p.Id==5).Cell!=column[3],
                "Hauptteil bleibt am gebundenen Gegner stehen");
            for (int i=0;i<100;i++)
            {
                Step(g,side);
                var now=Group(g);
                Check(now.Order==group.Order && (now.Contact==null || now.Contact.Detail.All(contact.Detail.Contains)),
                    "Sicherung verstärkt oder Auftrag verloren");
            }
            Check(Group(g).Screen==null && Leader(g).Cell==end &&
                contact.Detail.All(id=>Unit(g,side,id).Cell.Within(end,Platoon.Radius)),"Wiederanschluss nach Flankenkontakt");
            Check(group.Returning==null && contact.Detail.Length==expected,"Ältere Sicht verändert");
        }

        foreach (var option in new[]{MarchTactic.Closed,MarchTactic.Flexible,MarchTactic.Objective})
        {
            Cell nest=new(15,6);
            var g=Start(8,nest,option,Kind.Nest);
            Step(g,side);
            if (option==MarchTactic.Closed)
            {
                Check(Group(g) is { Contact:null, Decision:null },"Geschlossener Zug weicht aus");
                continue;
            }
            Check(Group(g) is { Contact.Bypass:true, Decision.Choice.Action:MarchAction.Bypass },
                "Freies Umgehen des MG");
            for (int i=0;i<100;i++)
            {
                Check(!Leader(g).Cell.Within(nest,4),"Umweg durch MG-Feuer");
                Step(g,side);
            }
            Check(Leader(g).Cell==end && Group(g).Contact==null,"Umweg endet am ursprünglichen Ziel");
        }
        var blocked=Start(8,new(15,6),terrain:rows=>
        {
            for (int y=0;y<rows.Length;y++) if (y!=6) rows[y][15]='T';
        });
        Step(blocked,side);
        Check(Group(blocked) is { Contact:null,Bound.Number:1,Decision: { Choice.Action:MarchAction.Bounding,
            Alternative.Action:MarchAction.Fight,Reason:"Marschweg bedroht" } },"Gesperrter Umweg");
        var slow=Start(8,new(15,6),kind:Kind.Nest,terrain:rows=>
        {
            foreach (var row in rows.Where((_,y)=>y!=6))
                for (int x=10;x<=20;x++) row[x]='O';
        });
        Step(slow,side);
        Check(Group(slow) is { Contact:null, Bound:not null, Decision: { Choice.Action:MarchAction.Bounding,
            Alternative.Action:MarchAction.Fight, Situation: { ExtraSteps:<=3,Bound.Sheltered:>0 } } rated } &&
            rated.Situation.DelayTicks>rated.Alternative.Value.Cost,
            "Gedeckten Sprung mit Kampfhalt und langsamem Umweg durch Trichter vergleichen");
        foreach (var tactic in new[]{ MarchTactic.Flexible,MarchTactic.Objective })
        {
            var wide=Start(8,new(15,6),tactic,Kind.Nest,rows=>
            {
                for (int y=1;y<=11;y++) if (y!=6) rows[y][12]='T';
            });
            Step(wide,side);
            Check((Group(wide).Contact?.Bypass==true)==(tactic==MarchTactic.Objective),
                "Langer Umweg nur auftragsorientiert");
        }

        foreach (var level in Enum.GetValues<Autonomy>())
        {
            var cover=Start(8,flank,terrain:rows=>rows[8][12]='O');
            cover.SetAutonomy(side,level);
            Step(cover,side);
            var guard=Unit(cover,side,4);
            Check(Group(cover).Screen?.Includes(guard)==true &&
                guard.Cell==(level==Autonomy.Manual ? column[2] : new Cell(12,8)),
                "Deckung der Sicherung · "+level);
        }
        var bound=Start(6,flank);
        bound.Order(side,[8],OrderKind.Stop);
        Step(bound,side);
        Check(Group(bound).Contact==null && Unit(bound,side,8).Halted,"Persönlichen Halt als freie Stärke gezählt");

        foreach (var task in new[]{Mission.Capture,Mission.Patrol})
        {
            var g=Start(8,flank);
            Check(g.DirectPlatoon(side,1,task,end,column[0],zone:1)==null,"Marschauftrag · "+task);
            var mission=Group(g).Order;
            Step(g,side);
            Check(Group(g).Contact is { Bypass:false } && Group(g).Order==mission,
                "Sicherung verdrängt Zugauftrag · "+task);
        }
        var goal=Start(8,flank);
        Check(goal.DirectPlatoon(side,1,Mission.Position,new(11,10))==null,"Zielkontakt vorbereiten");
        Step(goal,side);
        Check(Group(goal) is { Contact:null, Decision.Reason:"Gegner am Ziel", Decision.Alternative:null },
            "Gegner am Auftragsziel umgangen");

        var switchToBounds=Start(8,flank);
        Step(switchToBounds,side);
        var oldScreen=Group(switchToBounds).Contact;
        Check(switchToBounds.SetTactic(side,1,MarchTactic.Bounding)==null &&
            oldScreen!=null && Group(switchToBounds) is { Contact:null,Bound:null } && Group(switchToBounds).Returning==oldScreen,
            "Überschlagend übernimmt aktive Sicherung");
        for (int i=0;i<80 && Group(switchToBounds).Bound==null;i++) Step(switchToBounds,side);
        Check(Group(switchToBounds) is { Bound:not null,Screen:null,Order.Goal:var destination } && destination==end,
            "Kein Sprung nach Rückkehr der Sicherung");

        var changed=Start(8,flank);
        Step(changed,side);
        var assigned=Group(changed).Screen!.Detail;
        Check(changed.Detach(side,1,assigned)==null && Group(changed).Screen==null &&
            assigned.All(id=>Unit(changed,side,id) is { PlatoonNumber:null,Station:null }),
            "Herausgelöste Trupps bleiben in Sicherung");

        var defeated=Start(8,flank,hp:1);
        Step(defeated,side);
        var sent=Group(defeated).Screen!;
        Check(!defeated.Observe(side.Other()).Own.Any(p=>p.Id==sent.Enemy) &&
            Group(defeated).Returning!=null,"Rückkehr nach sichtbarem Verlust des Gegners");
        Step(defeated,side,90);
        Check(Group(defeated).Screen==null && Leader(defeated).Cell==end &&
            sent.Detail.All(id=>Unit(defeated,side,id).Cell.Within(end,Platoon.Radius)),"Anschluss nach Gefecht");

        var cut=Start(8,flank);
        Step(cut,side);
        var original=Group(cut).Screen!;
        int nestId=Place(cut,side.Other(),new(12,7),Kind.Nest);
        Check(cut.RecallScreen(side,1)==null,"Rückruf bei neuem Kontakt");
        Step(cut,side);
        Check(Group(cut).Returning!=null && original.Detail.All(id=>Unit(cut,side,id).Waiting) &&
            Group(cut).Status(cut.Observe(side))=="Rückweg blockiert","Sicherung durch MG-Feuer geschickt");
        Check(cut.Dismantle(side.Other(),nestId)==null,"Rückweg freigeben");
        Step(cut,side,100);
        Check(Group(cut).Screen==null && original.Detail.All(id=>Unit(cut,side,id).Cell.Within(end,Platoon.Radius)),
            "Anschluss nach Freigabe des Rückwegs");

        var direct=Start(8,flank);
        Step(direct,side);
        var screen=Group(direct).Contact!;
        int first=screen.Detail[0];
        Check(direct.DirectPlatoon(side,1,Mission.Position,new(-1,-1))!=null && Group(direct).Contact==screen,
            "Ungültiger Auftrag beendet Sicherung");
        direct.Order(side,[first],OrderKind.Hold);
        Check(!Group(direct).Contact!.Detail.Contains(first),"Einzelauftrag nicht sofort beachtet");
        Check(direct.RecallScreen(side,1)==null && Group(direct) is { Returning:not null, Decision:null } &&
            direct.RecallScreen(side,1)!=null,"Sicherung zurückrufen");
        Step(direct,side,50);
        Check(Unit(direct,side,first) is { CanRelease:true,Station:null } &&
            Group(direct).Screen==null,"Persönliche Stellung nach Rückruf");

        var retreat=Start(8,flank);
        Step(retreat,side);
        Check(retreat.DirectPlatoon(side,1,Mission.Retreat)==null && Group(retreat).Screen==null,
            "Rückzug überstimmt Sicherung");

        var away=Start(8,flank);
        Step(away,side);
        var prior=Group(away).Contact!;
        Place(away,side.Other(),new(10,12),Kind.Sandbags);
        away.Order(side.Other(),[prior.Enemy],OrderKind.Retreat);
        Step(away,side,4);
        Check(Group(away).Contact==null &&
            prior.Detail.All(id=>!Unit(away,side,id).Cell.Within(Unit(away,side.Other(),prior.Enemy).Cell,3) &&
                Unit(away,side,id).Cell.Within(Leader(away).Cell,Platoon.Radius)),"Abziehenden Gegner verfolgt");

        var crossfire=Start(10,flank);
        Place(crossfire,side.Other(),new(10,2));
        Step(crossfire,side);
        Check(Group(crossfire) is { Contact:null, Decision.Choice.Action:MarchAction.Cover, Decision.Alternative:null },
            "Zug im Kreuzfeuer aufgeteilt");
        var hidden=Start(8,flank);
        Place(hidden,side.Other(),new(19,5));
        Step(hidden,side);
        var known=Start(8,flank);
        Step(known,side);
        Check(Group(hidden).Contact is {Detail.Length:2} && Group(hidden).Decision==Group(known).Decision,
            "Verdeckter Gegner beeinflusst Entscheidung");
        Place(known,side.Other(),new(10,2));
        Step(known,side);
        Check(Group(known) is { Contact:null, Decision:null },"Neue Gefahr beendet Sicherung");
        var reduced=Start(8,flank);
        Step(reduced,side);
        var detail=Group(reduced).Contact!.Detail;
        reduced.Order(side,[10],OrderKind.Stop);
        Step(reduced,side);
        Check(Group(reduced).Contact==null && detail.Length==2 && Unit(reduced,side,10).Halted,
            "Zwei Trupps sichern trotz gesunkener verfügbarer Stärke");

        var orders=Start(8,flank);
        Step(orders,side);
        orders.Paused=true;
        Check(orders.RecallScreen(side,1)!=null && orders.SetTactic(side,1,MarchTactic.Closed)!=null &&
            Group(orders).Contact!=null,"Änderung in Pause");
        orders.Paused=false;
        Check(orders.SetTactic(side,1,MarchTactic.Closed)==null && Group(orders).Returning!=null,
            "Wechsel zu Geschlossen ruft Sicherung zurück");
        Check(orders.DirectPlatoon(side,1,Mission.Defend,new(14,6))==null,"Auftragswechsel");
        Step(orders,side,80);
        Check(Group(orders).Screen==null && Group(orders).Order?.Task==Mission.Defend,
            "Kein Wiederanschluss an die Verteidigung");

        var lost=Start(8,flank);
        Step(lost,side);
        int attacker=Place(lost,side.Other(),Leader(lost).Cell with { X=12 });
        Check(lost.SetBayonet(side.Other(),[attacker],true)==null,"Bajonett im Führungswechsel");
        Step(lost,side);
        Check(Group(lost) is { Leader:null, Screen:null, Contact:null, Decision:null, Order.Task:Mission.Position } &&
            lost.Observe(side).Members(1).All(p=>!p.Joining && p.Station==null),
            "Sicherung sucht gefallenen Offizier");
    }
}
