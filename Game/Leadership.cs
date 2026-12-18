using Godot;
using Redoubt;
using System.Linq;

public partial class Main
{
    private string SuccessionLabel => view.Succession switch
    {
        Succession.Hold => "Zug zusammenhalten",
        Succession.Automatic => "Automatisch anschließen",
        _ => "Anschluss vorschlagen"
    };

    private void CycleSuccession()
    {
        platoonBook.Mode=view.Succession switch
        {
            Succession.Suggest=>Succession.Hold,
            Succession.Hold=>Succession.Automatic,
            _=>Succession.Suggest
        };
        if (session.Submit(new(PlayerAction.Succession,(int)platoonBook.Mode)) is string error)
        {
            platoonBook.Mode=view.Succession;
            Notify(error);
            return;
        }
        view=session.View;
        if (orphan!=null) orphan=view.Platoons.Single(g=>g.Number==orphan.Number);
        RecordInput(view.Tick,"Führungswechsel",[],SuccessionLabel,rejected:false);
        if (!Sounds.IsTest && !platoonBook.Save()) Notify("Führungswechsel nur für diese Partie geändert");
        hud.QueueRedraw();
    }

    private static string OfferText(OfficerOffer offer) => offer.Destination is int n ?
        $"Anschluss an Zug {n}" : "Freier Offizier in Sicht";

    private void LeadershipChanges(BattleView previous)
    {
        if (previous.Platoons.Length==view.Platoons.Length &&
            previous.Platoons.All(g=>g.Leader!=null) && view.Platoons.All(g=>g.Leader!=null)) return;
        foreach (var group in view.Platoons)
        {
            var before=previous.Platoons.FirstOrDefault(g=>g.Number==group.Number);
            if (before==null) continue;
            if (group.Offer!=null && group.Offer!=before.Offer && view.Succession==Succession.Suggest)
                Notify($"{group.Number}. Zug   ·   {OfferText(group.Offer)}   ·   Links auf ! klicken");
            else if (group.Leader==null && before.Leader!=null)
                Notify($"{group.Number}. Zug   ·   Offizier gefallen   ·   Führungswechsel links im Zug");
            else if (group.Leader!=null && before.Leader==null)
                Notify($"{group.Number}. Zug   ·   Offizier übernimmt   ·   {group.Order?.Label ?? "Sammeln"}");
            else if (group.Replacement!=null && before.Replacement==null)
                Notify($"{group.Number}. Zug   ·   Freier Offizier übernimmt die Führung vor Ort");
        }
        foreach (var old in previous.Platoons)
        {
            // An automatic merger may happen in the tick the officer fell.
            if (view.Platoons.Any(g=>g.Number==old.Number && g.Leader==old.Leader &&
                g.Replacement==old.Replacement)) continue;
            var survivors=previous.Members(old.Number).Where(p=>p.Kind!=Kind.Officer).Select(p=>p.Id).ToHashSet();
            var first=view.Own.FirstOrDefault(p=>survivors.Contains(p.Id));
            if (first?.PlatoonNumber is not int number) continue;
            if (number!=old.Number) Notify($"{old.Number}. Zug schließt sich dem {number}. Zug an");
            if (session.Selection.Contains(first.Id) &&
                session.Selection.All(id=>survivors.Contains(id) || id==old.Replacement) &&
                view.Own.All(p=>!survivors.Contains(p.Id) || session.Selection.Contains(p.Id)))
                session.Selection.UnionWith(view.Members(number).Select(p=>p.Id));
        }
    }

    private void OpenSuccession(Platoon group)
    {
        BeginPlanning();
        if (duel==null) session.Match.RefreshOffers(Player);
        view=session.View;
        orphan=view.Platoons.Single(g=>g.Number==group.Number);
    }

    internal Rect2 AcceptLeadership => PlanRect(14,129,408,37);
    internal Rect2 OrderLeadership => PlanRect(14,195,408,34);
    internal Rect2 ChangeLeadership => PlanRect(14,277,408,32);

    private void SuccessionClick(Platoon group)
    {
        if (ChangeLeadership.HasPoint(cursor)) { plannerMessage=""; CycleSuccession(); return; }
        bool order=OrderLeadership.HasPoint(cursor);
        string? error;
        if (AcceptLeadership.HasPoint(cursor) && group.Offer is OfficerOffer offer)
            error=session.Submit(new(PlayerAction.Accept,group.Number,offer.Destination ?? 0,[offer.OfficerId]));
        else if (order && group.Replacement==null && view.Pending(group.Number,Kind.Officer)==0)
            error=session.Submit(new(PlayerAction.Reinforce,group.Number,1));
        else return;
        RecordInput(view.Tick,"Führungswechsel",session.Selection,error ?? "OK",training:order);
        view=session.View;
        if (error!=null)
        {
            orphan=view.Platoons.Single(g=>g.Number==group.Number);
            plannerMessage=error;
            return;
        }
        if (duel!=null)
        {
            Notify("Führungswechsel vorgemerkt");
            ClosePlanner();
            return;
        }
        var target=view.Own.FirstOrDefault(p=>session.Selection.Contains(p.Id))?.PlatoonNumber;
        if (target is int n) PickPlatoon(n,false,false);
        Notify(target!=group.Number ? $"Anschluss an Zug {target}" : "Ersatzoffizier übernimmt bei Ankunft");
        ClosePlanner();
    }

    private void DrawSuccession(Platoon group)
    {
        var o=PlannerRect.Position;
        int count=view.Members(group.Number).Count(p=>p.Kind!=Kind.Officer);
        bool pending=group.Replacement!=null || view.Pending(group.Number,Kind.Officer)>0;
        var offer=group.Offer;
        Text($"{count} Trupps   ·   Bisheriger Auftrag   ·   {group.Order?.Label ?? "Sammeln"}",
            o.X+14,o.Y+63,15,Ivory);
        string status=pending ? group.Status(view) : offer!=null ? OfferText(offer) : view.Succession switch
        {
            Succession.Hold => "Zug wartet auf deine Entscheidung",
            Succession.Automatic => "Automatische Suche nach der Pause",
            _ => "Kein geeigneter Offizier in Sicht"
        };
        Text(status,o.X+14,o.Y+96,15,Brass);
        Text(offer?.Destination is int n ? $"Alle wechseln zum {n}. Zug und übernehmen dessen Auftrag." :
            "Ein freier Offizier führt den bisherigen Auftrag weiter.",o.X+14,o.Y+116,13,Muted);
        PlanButton(AcceptLeadership,offer?.Destination is int target ? $"Alle dem {target}. Zug anschließen" :
            "Freiem Offizier die Führung übergeben",true,offer!=null);
        string cost=view.UnlimitedSupply ? "kostenlos" : $"{Kind.Officer.Info().Cost} Nachschub";
        PlanButton(OrderLeadership,$"Ersatzoffizier bestellen   ·   {cost}",enabled:!pending);
        Text("Wenn ein Offizier fällt   ·   F2",o.X+14,o.Y+266,14,Brass);
        PlanButton(ChangeLeadership,SuccessionLabel+"   ›",true);
        string detail=view.Succession switch
        {
            Succession.Automatic => "Freier Offizier zuerst, sonst als ganzer Zug anschließen.",
            Succession.Hold => "Der Zug hält die Stellung und wartet auf Ersatz.",
            _ => "Ein ! am Zug meldet einen möglichen Wechsel."
        };
        Text(detail,o.X+14,o.Y+336,13,Ivory);
        Text(plannerMessage!="" ? plannerMessage : "Einzelbefehle und bestellter Ersatz haben Vorrang.",
            o.X+14,o.Y+360,13,plannerMessage=="" ? Muted : Brass,maxWidth:407);
    }
}
