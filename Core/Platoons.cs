using System.Collections.Immutable;

namespace Redoubt;

public enum Mission { Position, Defend, Capture, Patrol, Retreat }

public sealed record PlatoonOrder(Mission Task, Cell Goal, Cell? Return = null, int Zone = -1)
{
    public string Label => Task switch
    {
        Mission.Capture => $"Zone {(char)('A'+Zone)}",
        Mission.Defend => "Verteidigen",
        Mission.Patrol => "Patrouille",
        Mission.Retreat => "Rückzug",
        _ => "Position"
    };
}

// Membership belongs to a side. Selection slots never own orders or reserve capacity.
public sealed record Platoon(int Number, int? Leader, Cell Rally, ImmutableArray<Kind> Strength,
    PlatoonOrder? Order = null, int? Replacement = null)
{
    public const int Limit = 10;
    public const int Radius = 6;
    public string Status(BattleView view)
    {
        if (Leader==null)
            return Replacement!=null && view.Members(Number).Any(p=>p.Waiting) ? "Ersatz wartet" :
                Replacement!=null ? "Ersatz unterwegs" : view.Pending(Number,Kind.Officer)>0 ?
                "Ersatz bestellt" : "Offizier gefallen";
        var officer = view.Own.Single(p=>p.Id==Leader);
        if (officer.Halted || officer.CanRelease)
            return Order?.Task==Mission.Retreat ? "Rückzug · J" : "Hält · J";
        if (view.Own.Any(p=>p.PlatoonNumber==Number && p.Waiting))
            return "Weg blockiert";
        if (Order is not { } job) return "Sammeln";
        if (job.Task==Mission.Capture)
            return job.Label+(view.Control[job.Zone]==view.Side ? " sichern" : " einnehmen");
        return job.Task==Mission.Position && officer.Cell==job.Goal ? "Vor Ort" : job.Label;
    }
}

public partial record BattleView
{
    public Platoon[] Platoons { get; init; } = [];
    public int Pending(int number, Kind kind) => Training.Values.SelectMany(l=>l.Batches)
        .Where(b=>b.PlatoonNumber==number && b.Kind==kind).Sum(b=>b.Count);
    public IEnumerable<Piece> Members(int number) => Own.Where(p=>p.PlatoonNumber==number);
    internal int Vacancies(Platoon group, Kind kind) => group.Strength.Count(k=>k==kind) -
        Members(group.Number).Count(p=>p.Kind==kind) - Pending(group.Number,kind);
    public int PlacesFor(Platoon? group, Kind kind) => group==null ? Platoon.Limit :
        Platoon.Limit-group.Strength.Length+Vacancies(group,kind);

    public IEnumerable<Batch> Missing(Platoon group)
    {
        foreach (var kind in group.Strength.Distinct())
        {
            int need = Vacancies(group,kind);
            if (need>0) yield return new(kind,need,group.Number);
        }
    }
}

public sealed partial class Battle
{
    private readonly Dictionary<int,Platoon>[] platoons = [[],[]];
    private readonly int[] lastPlatoon = [0,0];

    private static Piece Attach(Piece unit, int? number)
    {
        bool clear = unit.Duty!=null || unit.Automatic is {AfterRetreat:false};
        return unit with
        {
            PlatoonNumber=number, Station=null, Joining=false, Waiting=false, DefenceHouse=false,
            Target=clear ? null : unit.Target, Duty=null, Automatic=clear ? null : unit.Automatic,
            Assignment=unit.Assignment is SecuredPosition ? null : unit.Assignment, AidBase=null
        };
    }

    // One officer plus new members, optionally including some of his own men.
    public string? Enlist(Side side, IEnumerable<int> selection)
    {
        if (Paused || Finished) return "Partie angehalten";
        var ids = selection.Distinct().Order().ToArray();
        if (ids.Any(id=>!pieces.TryGetValue(id,out var p) || p.Side!=side ||
            !p.Kind.GroundTroop() || !p.Ready(Tick)))
            return "Einsatzbereite eigene Fußtrupps wählen";
        var chosen = ids.Select(id=>pieces[id]).ToArray();
        if (chosen.Count(p=>p.Kind==Kind.Officer)!=1)
            return "Genau einen Offizier wählen";
        var officer = chosen.Single(p=>p.Kind==Kind.Officer);
        var groups = platoons[(int)side];
        int number = officer.PlatoonNumber ?? lastPlatoon[(int)side]+1;
        var group = groups.GetValueOrDefault(number) ?? new Platoon(number,officer.Id,officer.Cell,[]);
        if (group.Leader!=officer.Id || chosen.Any(p=>p.PlatoonNumber!=null && p.PlatoonNumber!=number))
            return "Zuerst aus dem bisherigen Zug herauslösen";
        var recruits = chosen.Where(p=>p.Id!=officer.Id && p.PlatoonNumber==null).ToArray();
        if (recruits.Length==0) return "Weitere Trupps auswählen";
        var slots = group.Strength;
        var vacancies = Observe(side).Missing(group).ToDictionary(b=>b.Kind,b=>b.Count);
        foreach (var unit in recruits)
        {
            if (vacancies.GetValueOrDefault(unit.Kind)>0)
                vacancies[unit.Kind]--;
            else
                slots = slots.Add(unit.Kind);
        }
        if (slots.Length>Platoon.Limit)
            return "Höchstens zehn Plätze plus Offizier · Ersatzplätze zählen mit";
        AssignOfficer(officer,group with { Strength=slots });
        foreach (var unit in recruits) pieces[unit.Id] = Attach(unit,number);
        return null;
    }

    private void AssignOfficer(Piece officer, Platoon group)
    {
        if (officer.PlatoonNumber==null)
        {
            lastPlatoon[(int)officer.Side] = group.Number;
            pieces[officer.Id] = Attach(officer,group.Number);
        }
        platoons[(int)officer.Side][group.Number] = group;
    }

    public string? TrainForOfficer(Side side, int officerId, Kind kind, int count=1)
    {
        if (Paused || Finished) return "Partie angehalten";
        if (!pieces.TryGetValue(officerId,out var officer) || officer.Side!=side ||
            officer.Kind!=Kind.Officer || !officer.Ready(Tick))
            return "Einsatzbereiten eigenen Offizier wählen";
        if (!kind.Trained() || kind==Kind.Officer || count<1)
            return "Fußtrupp und Anzahl wählen";
        int number = officer.PlatoonNumber ?? lastPlatoon[(int)side]+1;
        var group = platoons[(int)side].GetValueOrDefault(number) ?? new Platoon(number,officer.Id,officer.Cell,[]);
        if (group.Leader!=officerId) return "Ersatzoffizier ist noch unterwegs";
        var view = Observe(side);
        int places = view.PlacesFor(group,kind);
        if (count>places) return $"Nur noch {places} Plätze für {kind.Info().Name}";
        var post = School(view,officer.Cell,count);
        if (post==null) return "Zuerst eine Kaserne bereitstellen";
        int added = Math.Max(0,count-view.Vacancies(group,kind));
        var error = Enqueue(side,post.Id,new(kind,count,number,added));
        if (error!=null) return error;
        AssignOfficer(officer,group with { Strength=group.Strength.AddRange(Enumerable.Repeat(kind,added)) });
        return null;
    }

    public string? Detach(Side side, int number, IEnumerable<int> selection)
    {
        if (Paused || Finished) return "Partie angehalten";
        var ids = selection.Distinct().ToArray();
        var groups = platoons[(int)side];
        if (!groups.TryGetValue(number,out var group) || ids.Length==0 ||
            ids.Any(id=>!pieces.TryGetValue(id,out var p) || p.Side!=side ||
                p.PlatoonNumber!=number || p.Kind==Kind.Officer))
            return "Unterstellte Trupps desselben Zugs wählen";
        var slots = group.Strength;
        foreach (int id in ids)
        {
            slots = slots.Remove(pieces[id].Kind);
            pieces[id] = Attach(pieces[id],null);
        }
        groups[number] = group with { Strength=slots };
        if (slots.IsEmpty) Disband(side,number);
        return null;
    }

    public string? Disband(Side side, int number)
    {
        if (Paused || Finished) return "Partie angehalten";
        if (!platoons[(int)side].Remove(number)) return "Zug nicht verfügbar";
        foreach (var unit in pieces.Values.Where(p=>p.Side==side && p.PlatoonNumber==number))
            pieces[unit.Id] = Attach(unit,null);
        // Keep paid training intact. A dissolved number is never reused in this match.
        return null;
    }

    public string? ReplaceOfficer(Side side, int number, int officerId)
    {
        if (Paused || Finished) return "Partie angehalten";
        var groups = platoons[(int)side];
        if (!groups.TryGetValue(number,out var group) || group.Leader!=null ||
            group.Replacement!=null || Observe(side).Pending(number,Kind.Officer)>0)
            return "Zug hat bereits einen Offizier oder Ersatz";
        if (!pieces.TryGetValue(officerId,out var p) || p.Side!=side || p.Kind!=Kind.Officer ||
            !p.Ready(Tick) || p.PlatoonNumber!=null)
            return "Freien Offizier wählen";
        pieces[officerId] = Attach(p,number);
        groups[number] = group with { Replacement=officerId };
        return null;
    }

    public string? Reinforce(Side side, int number, bool officer)
    {
        if (Paused || Finished) return "Partie angehalten";
        if (!platoons[(int)side].TryGetValue(number,out var group)) return "Zug nicht verfügbar";
        var view = Observe(side);
        if (officer && (group.Leader!=null || group.Replacement!=null || view.Pending(number,Kind.Officer)>0))
            return "Ersatz bereits vorhanden";
        Batch[] jobs = officer ? [new(Kind.Officer,1,number)] : view.Missing(group).ToArray();
        if (jobs.Length==0) return "Keine offenen Plätze";
        int count = jobs.Sum(b=>b.Count);
        var post = School(view,group.Rally,count);
        if (post==null) return "Zuerst eine Kaserne bereitstellen";
        foreach (var batch in jobs) Enqueue(side,post.Id,batch);
        return null;
    }

    private static Piece? School(BattleView view, Cell rally, int count) =>
        view.Own.Where(p=>p.Kind==Kind.Barracks && p.Ready(view.Tick) &&
                (view.Training.GetValueOrDefault(p.Id)?.Count ?? 0)<=int.MaxValue-count)
            .MinBy(p=>(view.Training.GetValueOrDefault(p.Id)?.Count ?? 0,p.Cell.Distance(rally),p.Id));

    private void LostMember(Piece lost)
    {
        if (lost.PlatoonNumber is not int number) return;
        var groups = platoons[(int)lost.Side];
        var group = groups[number];
        if (!pieces.Values.Any(p=>p.Side==lost.Side && p.PlatoonNumber==number))
        {
            groups.Remove(number);
            return;
        }
        if (group.Replacement==lost.Id)
            groups[number] = group with { Replacement=null };
        if (group.Leader!=lost.Id) return;
        groups[number] = group with { Leader=null, Rally=lost.Cell };
        foreach (var member in pieces.Values.Where(p=>p.Side==lost.Side && p.PlatoonNumber==number))
            pieces[member.Id] = member with { Station=null, Joining=false, Waiting=false, AidBase=member.Cell };
    }
}
