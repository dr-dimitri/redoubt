using Redoubt;

internal static partial class TrafficChecks
{
    private static void MarchReview(Side side)
    {
        Cell goal=new(21,6), post=new(18,6);
        Battle Start(Cell end,MarchTactic tactic=MarchTactic.Flexible)
        {
            var g=Course(side);
            var ids=column.Take(9).Select((c,i)=>Place(g,side,c,i==0 ? Kind.Officer : Kind.Infantry)).ToArray();
            Check(g.Enlist(side,ids)==null && g.SetTactic(side,1,tactic)==null &&
                g.DirectPlatoon(side,1,Mission.Position,end)==null,"Marsch zur Lageprüfung");
            return g;
        }
        Platoon Group(Battle g) => g.Observe(side).Platoons.Single();
        int Nest(Battle g,Cell at) => Place(g,side.Other(),at,Kind.Nest);
        int Approach(Battle g)
        {
            int id=Nest(g,post);
            Step(g,side);
            Check(Group(g) is { Bound:null,Decision:null },"Unbekannter Posten am weiteren Weg");
            Place(g,side,new(18,11));
            Step(g,side);
            Check(!Unit(g,side,2).Cell.Within(post,Platoon.Radius) &&
                Group(g) is { Bound.Number:1,Decision.Situation.Bound.Threats:1 },"Aufklärung vor dem Zug");
            return id;
        }

        var far=Start(new(29,6));
        Place(far,side,new(28,11));
        Nest(far,new(28,6));
        Step(far,side);
        Check(far.Observe(side).Contacts.Any(t=>t.Kind==Kind.Nest) && Group(far).Decision==null,
            "Verfrühte Reaktion jenseits der Vorschau");

        var change=Start(goal);
        Approach(change);
        var first=Group(change).Bound!;
        Nest(change,new(18,7));
        Step(change,side);
        Check(Group(change).Bound==first,"Gruppen vor Ankunft gewechselt");
        for (int i=0;i<32 && Group(change).Bound==first;i++) Step(change,side);
        Check(Group(change) is { Bound: { Number:2 } next,Screen:null,Decision.Situation.Bound.Threats:2 } &&
            next.Moving.SequenceEqual(first.Covering) && next.Covering.SequenceEqual(first.Moving),
            "Zweite Bedrohung bei der Ablösung fehlt");

        var detour=Start(new(24,6));
        Nest(detour,new(15,6));
        Step(detour,side);
        Check(Group(detour).Contact is { Bypass:true },"Erster Umweg fehlt");
        var view=detour.Observe(side);
        var officer=Unit(detour,side,2);
        var path=Battle.FormationRoute(view,officer,new(24,6))!;
        // The second post covers the bend but cannot reach the direct road.
        Cell bend=path.MaxBy(c=>Math.Abs(c.Y-6));
        Cell second=new(17,bend.Y<6 ? 0 : 12);
        Place(detour,side,new(21,second.Y));
        Nest(detour,second);
        var direct=view.Board.Route(officer.Cell,new(24,6),new HashSet<Cell>(),view.Breaches)!;
        Check(path.Any(c=>c.Within(second,4)) && direct.All(c=>!c.Within(second,4)),
            "Teststellung bedroht ausschließlich den Umweg");
        Step(detour,side);
        Check(Group(detour) is { Contact:null,Bound.Number:1,Decision.Situation.Threats:2 },
            "Neue Gefahr am Umweg übergangen · "+Group(detour).Decision);

        var bypass=Start(new(23,6));
        int defended=Approach(bypass);
        Check(bypass.Dismantle(side.Other(),defended)==null,"Verteidiger entfernen");
        Place(bypass,side,new(17,11));
        int flank=Place(bypass,side.Other(),new(17,6));
        bypass.Order(side.Other(),[flank],OrderKind.Hold);
        for (int i=0;i<32 && Group(bypass).Bound!=null;i++) Step(bypass,side);
        Check(Group(bypass) is { Bound:null,Contact.Bypass:true,Decision.Choice.Action:MarchAction.Bypass },
            "Neuer sicherer Umweg nach dem Sprung · "+Group(bypass).Decision);

        foreach (bool returns in new[]{true,false})
        {
            var quiet=Start(goal);
            int id=Approach(quiet);
            var order=Group(quiet).Order;
            Check(quiet.Dismantle(side.Other(),id)==null,"Posten entfernen");
            for (int i=0;i<32 && Group(quiet).Bound?.ClearSince==null;i++) Step(quiet,side);
            Check(Group(quiet).Bound?.ClearSince==quiet.Tick,"Abwarten an den Sprungplätzen");
            Step(quiet,side,Battle.TicksPerSecond-1);
            Check(Group(quiet).Bound?.Number==1,"Sprung bei kurzem Sichtverlust beendet");
            if (returns) Nest(quiet,post);
            Step(quiet,side);
            Check(Group(quiet).Order==order && (returns ?
                Group(quiet).Bound is { Number:2,ClearSince:null } : Group(quiet) is { Bound:null,Decision:null }),
                "Lage nach kurzer Sichtpause · "+Group(quiet));
        }

        var danger=Start(goal);
        Approach(danger);
        Nest(danger,new(11,3));
        Step(danger,side);
        Check(Group(danger) is { Bound:null,Contact:null,Order.Goal:var end } && end==goal &&
            Group(danger).ResumeAt>danger.Tick,"Unmittelbare Gefahr für den Offizier ignoriert");

        var impact=Start(goal);
        Approach(impact);
        int gun=Place(impact,side.Other(),new(18,3),Kind.Field);
        impact.Order(side.Other(),[gun],OrderKind.Barrage,point:Unit(impact,side,2).Cell);
        Step(impact,side);
        Check(Group(impact).Bound!=null && impact.Observe(side).Incoming.Any(),
            "Einschlag während des Sprungs ankündigen");
        Step(impact,side);
        Check(Group(impact) is { Bound:null,Order.Goal:var target } && target==goal,
            "Warnung am Sprungplatz ignoriert");

        foreach (var tactic in new[]{MarchTactic.Flexible,MarchTactic.Objective})
        {
            var wait=Start(goal,tactic);
            Place(wait,side.Other(),new(10,10));
            Step(wait,side);
            var detail=Group(wait).Screen!;
            Place(wait,side,new(18,11));
            Nest(wait,post);
            Nest(wait,new(9,10));
            Place(wait,side,new(8,8),Kind.Sandbags);
            Step(wait,side);
            int until=wait.Tick+(tactic==MarchTactic.Flexible ? 5 : 3)*Battle.TicksPerSecond;
            var at=Unit(wait,side,2).Cell;
            Check(Group(wait) is { Bound:null,Contact:null,Decision.Choice.Action:MarchAction.Regroup } &&
                Group(wait).Returning?.WaitUntil==until && Group(wait).Returning!.Detail.SequenceEqual(detail.Detail),
                "Keine gemeinsame Rückkehr bei neuem Kontakt · "+Group(wait));
            while (wait.Tick<until && Group(wait).Returning!=null)
            {
                Check(Unit(wait,side,2).Cell==at && Group(wait).Returning?.WaitUntil==until,
                    "Sammelpunkt oder Wartefrist verschoben");
                Step(wait,side);
            }
            Check(wait.Tick==until && Group(wait).Decision?.Choice.Action!=MarchAction.Regroup && Group(wait).Order?.Goal==goal,
                $"Wartefrist {until} · Schritt {wait.Tick} · {Group(wait).Decision}");
            Step(wait,side);
            Check(Group(wait).Decision?.Choice.Action!=MarchAction.Regroup,"Wartefrist erneut begonnen");
        }
    }
}
