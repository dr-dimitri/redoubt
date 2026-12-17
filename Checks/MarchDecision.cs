using Redoubt;

internal static partial class TrafficChecks
{
    private static void Decisions(Side side)
    {
        Cell flank=new(10,10), end=new(24,6);
        Battle Column(int health=140,Action<char[][]>? terrain=null,bool sections=false,
            Func<int,Kind>? role=null,int losses=0)
        {
            var g=Course(side,terrain);
            if (sections)
            {
                var map=g.Map.WithObjectives((1,[3,3,3]),(5,[24,24,24]),(8,[28,28,28]));
                g=new Battle(map,1916,false,map.Starts.Where(s=>s.Kind==Kind.HQ));
                g.SetAutonomy(side,Autonomy.Manual);
            }
            Place(g,side,column[0],Kind.Officer);
            for (int i=1;i<=8;i++)
            {
                var kind=role?.Invoke(i) ?? Kind.Infantry;
                g.Add(side,kind,column[i],0,Math.Min(health,kind.Info().Health));
            }
            for (int i=0;i<losses;i++)
            {
                Place(g,side,new(2,3+2*i));
                int enemy=Place(g,side.Other(),new(1,3+2*i));
                g.SetBayonet(side.Other(),[enemy],true);
                g.Order(side.Other(),[enemy],OrderKind.Hold);
            }
            var ids=g.Observe(side).Own.Where(p=>p.Kind.GroundTroop()).Select(p=>p.Id).ToArray();
            Check(g.Enlist(side,ids)==null,"Zug zum Vergleich");
            if (losses>0)
            {
                g.Order(side,ids,OrderKind.Hold);
                Step(g,side);
                Check(g.Release(side,ids[..9])==9 && g.Observe(side).Members(1).Count()==9,"Verlust vor dem Marsch");
            }
            return g;
        }

        MarchDecision Contact(Battle g,Cell? goal=null,Cell? opponent=null,Mission task=Mission.Position)
        {
            int id=Place(g,side.Other(),opponent ?? flank);
            g.Order(side.Other(),[id],OrderKind.Hold);
            Check(g.DirectPlatoon(side,1,task,goal ?? end,zone:1)==null,"Marsch zum Vergleich");
            Step(g,side);
            var group=g.Observe(side).Platoons.Single();
            var d=group.Decision ?? throw new Exception("Abwägung fehlt");
            Check(d.Reason.Length>0 && (d.Alternative==null || d.Choice.Cost<=d.Alternative.Value.Cost) &&
                (group.Contact!=null)==(d.Choice.Action is MarchAction.Screen or MarchAction.Bypass),
                "Kosten und tatsächlich ausgeführte Entscheidung");
            return d;
        }

        var clear=Contact(Column(),opponent:new(10,11));
        Check(clear.Choice.Action==MarchAction.Advance && clear.Alternative==null,"Ungefährlicher Kontakt");
        var fit=Contact(Column());
        Check(fit.Choice.Action==MarchAction.Screen && fit.Alternative?.Action==MarchAction.Fight &&
            MarchDecision.Compare(fit.Situation)==fit,"Bewertung aus unveränderlichen Eingaben wiederholen");
        var worn=Contact(Column(80));
        Check(worn is { Choice.Action:MarchAction.Cover, Situation.Fit:8, Alternative.Action:MarchAction.Screen },
            "Trotz gleicher Anzahl verwundete Trupps schonen");
        var shelter=Column(80,rows=>rows[5][11]='O');
        shelter.SetAutonomy(side,Autonomy.Protection);
        Check(Contact(shelter).Choice.Action==MarchAction.Cover &&
            shelter.Observe(side).Members(1).Any(p=>p.Station==new Cell(11,5)) &&
            shelter.Observe(side).Platoons.Single().Order?.Goal==end,
            "Gedeckten Platz im Zug beziehen und Marschziel behalten");
        var losses=Contact(Column(losses:4));
        Check(losses is { Situation.Losses:4, Situation.Fit:8, Choice.Action:MarchAction.Fight },
            "Ausfälle bei gleicher aktueller Stärke berücksichtigen");
        var expanding=Column();
        Place(expanding,side,new(4,4),Kind.Barracks);
        Check(expanding.TrainForOfficer(side,2,Kind.Infantry,4)==null && Contact(expanding)==fit,
            "Neue Ausbildungsplätze als Verluste gezählt");

        Cell near=new(17,6);
        var fortified=Contact(Column(terrain:rows=>rows[10][10]='O'),near);
        Check(fortified.Choice.Action==MarchAction.Cover && Contact(Column(),near).Choice.Action==MarchAction.Screen &&
            Contact(Column(terrain:rows=>rows[10][10]='O')).Choice.Action==MarchAction.Screen,
            "Zielnähe und gegnerische Deckung abwägen");
        var sheltered=Contact(Column(terrain:rows=>rows[8][11]='O'));
        Check(sheltered.Situation.Sheltered==1 && sheltered.Choice.Cost<fit.Choice.Cost,
            "Bereits gedeckten Trupp bevorzugen");
        var longReturn=MarchDecision.Compare(fit.Situation with { ReturnTicks=44 });
        Check(longReturn is { Choice.Action:MarchAction.Fight, Reason:"Rückweg zu lang" },
            "Langer Rückweg trotz offenem Weg");
        var tie=MarchDecision.Compare(fit.Situation with { DelayTicks=fit.Alternative!.Value.Cost-fit.Choice.Cost });
        Check(tie.Choice.Action==MarchAction.Fight && tie.Alternative?.Cost==tie.Choice.Cost,
            "Gleichstand ohne Aufteilung");
        var trapped=Contact(Column(terrain:rows=> {
            rows[7][10]=rows[8][11]=rows[8][9]='~';
        }));
        Check(trapped is { Alternative:null, Reason:"Rückweg versperrt" },"Sicherung ohne Grabenausstieg");

        var mixed=Column(role:i=>i switch { 1=>Kind.Flame, 2=>Kind.Medic, 3=>Kind.Pioneer, 6=>Kind.Sniper, _=>Kind.Infantry },
            terrain:rows=>rows[5][10]='O');
        var selected=Contact(mixed);
        Check(selected.Choice.Action==MarchAction.Screen && mixed.Observe(side).Platoons.Single().Contact!.Detail
            .SequenceEqual([8]),"Gedeckter Scharfschütze auf Distanz");
        foreach (var (score,rate,urgent) in new[]{(269,1,false),(270,1,true),(240,2,true),(299,0,false)})
        {
            var race=Column(80,sections:true);
            race.PrepareSections([new(rate>0 ? side.Other() : null,side==Side.Gold ? score : 0,
                side==Side.Blue ? score : 0),new(),new(rate==2 ? side.Other() : null)]);
            var choice=Contact(race,task:Mission.Capture);
            Check(choice.Situation.Urgent==urgent && (choice.Choice.Action==MarchAction.Screen)==urgent,
                "Zeitdruck bei der Einnahme");
        }
        foreach (int score in new[]{260,270})
        {
            var race=Column(sections:true);
            race.PrepareSections([new(side.Other(),side==Side.Gold ? score : 0,
                side==Side.Blue ? score : 0),new(),new()]);
            Check(Contact(race,task:Mission.Capture).Choice.Action==MarchAction.Screen,"Flanke vor der Einnahme");
            Place(race,side,new(21,11));
            Place(race,side.Other(),new(21,6),Kind.Nest);
            Step(race,side);
            var group=race.Observe(side).Platoons.Single();
            Check(group is { Returning:not null,Bound:null,Order.Task:Mission.Capture,Decision:not null } &&
                (group.Decision.Choice.Action==MarchAction.Regroup)==(score==260),
                "Eilige Einnahme hat Vorrang vor dem Sammeln · "+group);
        }
        var objective=Column(80);
        objective.SetTactic(side,1,MarchTactic.Objective);
        Check(Contact(objective).Choice.Action==MarchAction.Screen,"Auftrag höher gewichten");

        var approach=fit.Situation with { Exposed=false };
        var estimate=new BoundEstimate(1,false,0,12);
        MarchDecision Rate(MarchSituation s,BoundEstimate e) => MarchDecision.Together(s,"Weg versperrt").CompareBound(e);
        var normal=Rate(approach,estimate);
        Check(normal.Choice.Action==MarchAction.Bounding && normal.Alternative?.Action==MarchAction.Fight &&
            Rate(approach,estimate)==normal && Rate(approach,estimate with { Sheltered=2 }).Choice.Cost<normal.Choice.Cost,
            "Sprungbewertung mit und ohne Deckung");
        Check(Rate(approach with { Tactic=MarchTactic.Objective },estimate).Choice.Action==MarchAction.Fight &&
            Rate(approach with { Urgent=true },estimate) is { Choice.Action:MarchAction.Fight,Reason:"Einnahme eilt" } &&
            Rate(approach with { Losses=3 },estimate) is { Choice.Action:MarchAction.Fight,Reason:"Zug angeschlagen" },
            "Zeitdruck oder Verluste sprechen gegen einen langsamen Sprung");
        var equal=Rate(approach,estimate with { DelayTicks=16 });
        Check(equal.Choice.Action==MarchAction.Fight && equal.Alternative?.Cost==equal.Choice.Cost,
            "Bei Gleichstand keinen Sprung beginnen");
        var engaged=Rate(approach,estimate with { Engaged=true });
        Check(engaged is { Choice.Action:MarchAction.Fight,Alternative.Action:MarchAction.Bounding,
            Reason:"Zug im Gefecht" } && engaged.Alternative.Value.Cost==normal.Choice.Cost+10,
            "Bestehenden Feuerkontakt bei der Sprungwahl berücksichtigen");
    }
}
