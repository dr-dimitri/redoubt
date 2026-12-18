using System.Collections.Immutable;

namespace Redoubt;

// An empty roster means "officer only", optionally gathering free infantry once.
public sealed record PlatoonPlan(ImmutableArray<Kind> Roster, bool TakeFree=false)
{
    public static readonly ImmutableArray<Kind> Types =
        [Kind.Infantry,Kind.Sniper,Kind.Pioneer,Kind.Medic,Kind.Flame];
    public bool Valid => !Roster.IsDefault && Roster.Length<=Platoon.Limit &&
        Roster.All(k=>k.Trained() && k!=Kind.Officer);
}

public sealed record PlatoonQuote(ImmutableArray<Kind> Strength, int[] Volunteers, Batch[] Orders, int Nearby)
{
    public int Count => Orders.Sum(b=>b.Count);
    public int Cost => Orders.Sum(b=>b.Kind.Info().Cost*b.Count);
    public bool Fits => Strength.Length<=Platoon.Limit;
}

public partial record BattleView
{
    public bool CanFormPlatoon => Platoons.Length+Training.Values.Sum(t=>t.PlannedOfficers)<Platoon.PerSide;

    // At a barracks this is an estimate. Only the officer's actual position
    // and the unassigned squads at deployment decide who joins.
    public PlatoonQuote PreviewPlatoon(Piece source,PlatoonPlan plan)
    {
        var group=Platoons.FirstOrDefault(g=>g.Leader==source.Id);
        var free=Own.Where(p=>p.Kind==Kind.Infantry && p.PlatoonNumber==null &&
            p.Ready(Tick) && p.CanFollowPlatoon && p.Response==null && !p.Garrisoned &&
            p.Cell.Within(source.Cell,Kind.Officer.Info().Sight))
            .OrderBy(p=>p.Cell.Distance(source.Cell)).ThenBy(p=>p.Id)
            .Where(p=>Battle.CanJoin(this,p,source)).ToArray();
        var orders=new List<Batch>();
        var strength=ImmutableArray.CreateBuilder<Kind>();
        int take=0;
        foreach (var kind in PlatoonPlan.Types)
        {
            int old=group?.Strength.Count(k=>k==kind) ?? 0;
            int assigned=group==null ? 0 : old-Vacancies(group,kind);
            int wanted=plan.Roster.Count(k=>k==kind);
            if (plan.TakeFree && kind==Kind.Infantry)
            {
                int room=plan.Roster.IsEmpty ? group==null ? Platoon.Limit : PlacesFor(group,kind) :
                    Math.Max(0,wanted-assigned);
                take=Math.Min(free.Length,room);
                assigned+=take;
            }
            // A new template replaces only unfilled vacancies. An existing
            // member or queued recruit is never removed to make it fit.
            int total=Math.Max(assigned,plan.Roster.IsEmpty ? old : wanted);
            strength.AddRange(Enumerable.Repeat(kind,total));
            if (wanted>assigned)
            {
                // Shrinking a depleted roster can leave more vacancies than
                // orders. Only expansion beyond the old roster is cancellable.
                int added=Math.Max(0,wanted-Math.Max(old,assigned));
                orders.Add(new(kind,wanted-assigned,group?.Number,added));
            }
        }
        return new(strength.ToImmutable(),[..free.Take(take).Select(p=>p.Id)],[..orders],free.Length);
    }
}

public sealed partial class Battle
{
    public string? PlanOfficer(Side side,int building,PlatoonPlan plan,int? index=null)
    {
        if (Paused || Finished) return "Partie angehalten";
        if (!plan.Valid) return "Bis zu zwölf Trupps wählen";
        if (!pieces.TryGetValue(building,out var post) || post.Side!=side ||
            post.Kind!=Kind.Barracks || !post.Ready(Tick)) return "Fertige eigene Kaserne wählen";
        var line=training.GetValueOrDefault(building);
        if (index is int i && (line==null || i<0 || i>=line.Batches.Length || !line.Batches[i].CanPlan))
            return "Kein freier Offiziersauftrag";
        bool reserve=plan.TakeFree || !plan.Roster.IsEmpty;
        if (reserve && (index==null || line!.Batches[index.Value].Plan==null) && !Observe(side).CanFormPlatoon)
            return AllPlatoonsTaken;
        var job=new Batch(Kind.Officer,1) { Plan=reserve ? plan : null };
        if (index==null) return Enqueue(side,building,job);

        // Editing the next officer in a series never resets the deadline
        // or charges the supply cost a second time.
        int slot=index.Value;
        var batch=line!.Batches[slot];
        if (batch.Plan==job.Plan) return null;
        var batches=line.Batches.SetItem(slot,job);
        if (batch.Count>1) batches=batches.Insert(slot+1,batch with { Count=batch.Count-1 });
        training[building]=line with { Batches=batches };
        return null;
    }

    public string? FillPlatoon(Side side,int officerId,PlatoonPlan plan)
    {
        if (Paused || Finished) return "Partie angehalten";
        if (!plan.Valid) return "Bis zu zwölf Trupps wählen";
        if (!pieces.TryGetValue(officerId,out var officer) || officer.Side!=side ||
            officer.Kind!=Kind.Officer || !officer.Ready(Tick)) return "Einsatzbereiten Offizier wählen";
        if (GroupFor(officer) is not Platoon group) return AllPlatoonsTaken;
        if (group.Leader!=officerId) return "Ersatzoffizier ist noch unterwegs";
        var view=Observe(side);
        var quote=view.PreviewPlatoon(officer,plan);
        if (!quote.Fits) return "Vorhandene und bestellte Trupps belegen zu viele Plätze";
        if (quote.Count+quote.Volunteers.Length==0)
            return plan.Roster.IsEmpty ? "Keine freie Infanterie in Reichweite" : "Soll bereits erreicht";
        var post=quote.Count==0 ? null : School(view,officer.Cell,quote.Count);
        if (quote.Count>0 && post==null) return "Zuerst eine Kaserne bereitstellen";

        // School checks capacity for the entire order before membership changes.
        AssignOfficer(officer,group with { Strength=quote.Strength });
        foreach (int id in quote.Volunteers) pieces[id]=Attach(pieces[id],group.Number);
        foreach (var job in quote.Orders) Enqueue(side,post!.Id,job with { PlatoonNumber=group.Number });
        return null;
    }
}
