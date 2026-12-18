using Redoubt;

internal static partial class PlatoonChecks
{
    private static void Templates()
    {
        var g=Field();
        int school=Add(g,Kind.Barracks,new(9,8));
        int free=Add(g,Kind.Infantry,new(8,10));
        int held=Add(g,Kind.Infantry,new(7,9));
        int distant=Add(g,Kind.Infantry,new(19,12));
        var plan=new PlatoonPlan([Kind.Infantry,Kind.Infantry,Kind.Sniper,Kind.Pioneer],true);
        Require(g.PlanOfficer(Blue,school,new([Kind.Officer]))!=null &&
            g.PlanOfficer(Gold,school,plan)!=null && !g.Observe(Blue).Training.Any(),"Ungültiger Zugplan");
        Require(g.Train(Blue,school,Kind.Officer,2)==null,"Offiziersserie");
        Step(g,10);
        var before=g.Observe(Blue);
        Require(g.PlanOfficer(Blue,school,plan,0)==null &&
            g.PlanOfficer(Blue,school,plan with { TakeFree=false })==null,"Zugplan während der Ausbildung");
        var line=g.Observe(Blue).Training[school];
        Require(line.Batches.Length==3 && line.Batches[0].Plan==plan && line.Batches[1].Plan==null &&
            line.ReadyAt==before.Training[school].ReadyAt && before.Supply==g.Observe(Blue).Supply &&
            before.Training[school].Batches.Length==1,"Plan nicht getrennt oder Zeit/Kosten geändert");
        Require(g.CancelTraining(Blue,school,2,true) && g.CancelTraining(Blue,school,1,true),"Weitere Pläne stornieren");
        g.Order(Blue,[held],OrderKind.Hold);
        Step(g,Kind.Officer.Info().BuildTicks-10);
        var view=g.Observe(Blue);
        var group=view.Platoons.Single();
        int officer=group.Leader!.Value;
        Require(view.Members(1).Select(p=>p.Id).ToHashSet().SetEquals([free,officer]) &&
            view.Own.Single(p=>p.Id==held).CanRelease && view.Own.Single(p=>p.Id==distant).PlatoonNumber==null &&
            view.Pending(1,Kind.Infantry)==1 && view.Pending(1,Kind.Sniper)==1 && view.Pending(1,Kind.Pioneer)==1,
            "Verfügbarkeit erst beim Austritt prüfen, fehlende Trupps einmal bestellen");
        Require(g.FillPlatoon(Blue,officer,plan)!=null && g.Observe(Blue).Training[school].Count==3,"Doppelbestellung");
        int late=Add(g,Kind.Infantry,new(9,11));
        g.Advance();
        Require(g.Observe(Blue).Own.Single(p=>p.Id==late).PlatoonNumber==null,"Keine dauerhafte Übernahme");
        var more=plan with { Roster=plan.Roster.Add(Kind.Infantry).Add(Kind.Medic) };
        Require(g.FillPlatoon(Blue,officer,more)==null && g.Observe(Blue).Pending(1,Kind.Medic)==1 &&
            g.Observe(Blue).Members(1).Any(p=>p.Id==late),"Laufende Bestellungen anrechnen");
        Require(g.FillPlatoon(Blue,officer,new([..Enumerable.Repeat(Kind.Flame,12)]))!=null &&
            g.Observe(Blue).Platoons.Single().Strength.Length==6,"Überfüllung ohne Teilauftrag abgewiesen");
        Require(g.CancelTraining(Blue,school,3,true) &&
            g.Observe(Blue).Platoons.Single().Strength.Length==5,"Storno gibt Vorlagenplatz frei");
        var plain=Field();
        int post=Add(plain,Kind.Barracks,new(8,8));
        var gather=new PlatoonPlan([],true);
        Require(plain.PlanOfficer(Blue,post,gather)==null,"Freie Infanterie ohne Vorlage");
        int infantry=Add(plain,Kind.Infantry,new(9,10));
        Step(plain,Kind.Officer.Info().BuildTicks);
        var after=plain.Observe(Blue);
        Require(after.Members(1).Any(p=>p.Id==infantry) && after.Training.Count==0 &&
            after.Supply==Battle.StartingSupply-Kind.Officer.Info().Cost+Battle.BaseIncome*8,"Nur den Offizier berechnen");
        for (int i=1;i<Platoon.PerSide;i++) Require(plain.PlanOfficer(Blue,post,plan)==null,"Reservierung");
        int spare=Add(plain,Kind.Officer,new(7,7));
        int unit=Add(plain,Kind.Infantry,new(7,6));
        Require(!plain.Observe(Blue).CanFormPlatoon && plain.PlanOfficer(Blue,post,plan)!=null &&
            plain.Enlist(Blue,[spare,unit])!=null && plain.Observe(Gold).CanFormPlatoon &&
            plain.CancelTraining(Blue,post,0,true) && plain.Enlist(Blue,[spare,unit])==null,
            "Zehn Züge einschließlich Plänen, Storno und Seitentrennung");
    }

    private static void SuccessionChecks()
    {
        static Battle Orphan(bool blocked=false)
        {
            var g=Field(terrain:rows=>
            {
                if (blocked)
                    foreach (var cell in Board.Cardinal(new(13,8))) rows[cell.Y][cell.X]='T';
            });
            int fallen=Add(g,Kind.Officer,new(9,8),hp:1);
            int survivor=Add(g,Kind.Infantry,new(10,8));
            g.Enlist(Blue,[fallen,survivor]);
            g.DirectPlatoon(Blue,1,Mission.Defend,new(9,8));
            int nest=Add(g,Kind.Nest,new(8,8),Gold);
            g.Advance();
            g.Dismantle(Gold,nest);
            Require(g.Observe(Blue).Platoons.Single().Leader==null,"Führungsloser Zug für Übergabe");
            return g;
        }
        static int Target(Battle game)
        {
            int id=Add(game,Kind.Officer,new(12,9));
            Require(game.Enlist(Blue,[id,Add(game,Kind.Pioneer,new(12,10))])==null,"Aufnehmender Zug");
            return id;
        }
        var g=Orphan();
        var order=g.Observe(Blue).Platoons.Single().Order;
        Target(g);
        int free=Add(g,Kind.Officer,new(13,9));
        Step(g,4);
        var view=g.Observe(Blue);
        var offer=new OfficerOffer(free,null);
        Require(view.Succession==Succession.Suggest && view.Platoons[0].Offer==offer &&
            view.Platoons[0].Leader==null && view.Members(1).Count()==1,"Nur vorschlagen, freier Offizier zuerst");
        Require(g.AcceptOffer(Blue,1,offer)==null,"Angebot bestätigen");
        Step(g,32);
        Require(g.Observe(Blue).Platoons[0].Leader==free && g.Observe(Blue).Platoons[0].Order==order,
            "Freier Offizier setzt ursprünglichen Auftrag fort");
        var a=Orphan();
        int target=Target(a);
        a.SetSuccession(Blue,Succession.Hold);
        Step(a,4);
        Require(a.Observe(Blue).Platoons[0].Offer==null,"Zusammenhalten ohne Vorschlag");
        a.SetSuccession(Blue,Succession.Suggest);
        var move=new OfficerOffer(target,2);
        Require(a.Observe(Blue).Platoons[0].Offer==move,"Anschluss an Zug in Sichtweite");
        int id=a.Observe(Blue).Members(1).Single().Id;
        a.Order(Blue,[id],OrderKind.Hold);
        Require(a.AcceptOffer(Blue,1,move)!=null,"Veralteter Vorschlag nach Einzelbefehl");
        a.SetSuccession(Blue,Succession.Automatic);
        Step(a,4);
        Require(a.Observe(Blue).Members(1).Single().CanRelease,"Automatik lässt Einzelbefehl bestehen");
        a.Release(Blue,[id]);
        Step(a,4);
        Require(a.Observe(Blue).Platoons.Single().Leader==target && a.Observe(Blue).Members(2).Count()==3,
            "Gemeinsamer automatischer Anschluss");
        var b=Orphan();
        int leader=Target(b);
        Add(b,Kind.Barracks,new(4,8));
        b.TrainForOfficer(Blue,leader,Kind.Infantry,11);
        b.SetSuccession(Blue,Succession.Automatic);
        Step(b,4);
        Require(b.Observe(Blue).Platoons.Length==2,"Reservierte Plätze im Zielzug");
        Require(b.Reinforce(Blue,1,true)==null,"Ersatz bestellen");
        Add(b,Kind.Officer,new(11,10));
        Step(b,4);
        Require(b.Observe(Blue).Platoons[0] is {Leader:null,Replacement:null,Offer:null} &&
            b.Observe(Blue).Pending(1,Kind.Officer)==1,"Bestellter Ersatz hat Vorrang");

        var closed=Orphan(blocked:true);
        Add(closed,Kind.Officer,new(13,8));
        Step(closed,4);
        Require(closed.Observe(Blue).Platoons[0].Offer==null,"Sichtweite allein reicht nicht für eine Übergabe");
        var two=Orphan();
        int next=Add(two,Kind.Officer,new(10,14),hp:1);
        two.Enlist(Blue,[next,Add(two,Kind.Infantry,new(10,13))]);
        int bunker=Add(two,Kind.Nest,new(10,15),Gold);
        two.Advance();
        two.Dismantle(Gold,bunker);
        int spare=Add(two,Kind.Officer,new(10,11));
        two.SetSuccession(Blue,Succession.Automatic);
        Step(two,2);
        var candidates=two.Observe(Blue).Platoons;
        Require(candidates.Length==2 && candidates.Count(p=>p.Replacement==spare)==1 &&
            candidates.All(p=>p.Leader==null),"Freier Offizier darf nur einen Zug übernehmen");
    }
}
