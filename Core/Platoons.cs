using System.Collections.Immutable;

namespace Redoubt;

public enum Mission { Position, Defend, Capture, Patrol, Retreat, Assault }

public sealed record PlatoonOrder(Mission Task, Cell Goal, Cell? Return = null, int Zone = -1)
{
    internal TrenchSweep? Sweep { get; init; }

    public static Mission? MissionFor(OrderKind? kind) => kind switch
    {
        OrderKind.Advance => Mission.Position,
        OrderKind.Patrol => Mission.Patrol,
        OrderKind.Capture => Mission.Capture,
        OrderKind.Retreat => Mission.Retreat,
        _ => null
    };

    public string Label => Task switch
    {
        Mission.Capture => $"Zone {(char)('A'+Zone)}",
        Mission.Defend => "Verteidigen",
        Mission.Patrol => "Patrouille",
        Mission.Retreat => "Rückzug",
        Mission.Assault => "Grabenangriff",
        _ => "Position"
    };
}

// Membership belongs to a side. Selection slots never own orders or reserve capacity.
public sealed record Platoon(int Number, int? Leader, Cell Rally, ImmutableArray<Kind> Strength,
    PlatoonOrder? Order = null, int? Replacement = null)
{
    public const int Limit = 12;
    public const int PerSide = 10;
    public const int Radius = 6;
    public MarchTactic Tactic { get; init; } = MarchTactic.Flexible;
    public MarchDecision? Decision { get; init; }
    public MarchContact? Contact { get; init; }
    public MarchContact? Returning { get; init; }
    public MarchBound? Bound { get; init; }
    public Rearguard? Guard { get; init; }
    internal ImmutableArray<int> Regrouping { get; init; } = [];
    public OfficerOffer? Offer { get; init; }
    public MarchContact? Screen => Returning ?? (Contact is { Bypass:false } ? Contact : null);
    internal int? ReleasedEnemy { get; init; }
    internal int ResumeAt { get; init; }
    public string TacticLabel => Tactic switch
    {
        MarchTactic.Closed => "Geschlossen",
        MarchTactic.Objective => "Auftragsorientiert",
        MarchTactic.Bounding => "Überschlagend",
        _ => "Flexibel"
    };
    public string Status(BattleView view)
    {
        if (Leader==null)
            return Replacement!=null && view.Members(Number).Any(p=>p.Waiting) ? "Ersatz wartet" :
                Replacement!=null ? "Ersatz unterwegs" : view.Pending(Number,Kind.Officer)>0 ?
                "Ersatz bestellt" : "Offizier gefallen";
        var officer = view.Own.Single(p=>p.Id==Leader);
        if (Order?.Task==Mission.Retreat && officer.Withdrawing)
        {
            if (Guard is { } guard) return guard.Label;
            if (view.Members(Number).Any(p=>p.Assignment?.Kind==OrderKind.Retreat && p.Waiting))
                return "Rückweg blockiert";
            if (view.Members(Number).Any(p=>p.Assignment?.Kind==OrderKind.Retreat))
            {
                if (view.Tick<ResumeAt) return "Rückzug · Sammeln";
                return view.Members(Number).Any(p=>p.Assignment is RetreatToPost { Post.Trench:true })
                    ? "Graben besetzen" : "Rückzug · Geschlossen";
            }
            var line=view.Members(Number).Where(p=>p.Automatic is {AfterRetreat:true,Trench:true});
            return !line.Any() ? "Reserve · J" : line.Any(p=>p.Target!=null) ? "Graben besetzen" : "Graben verteidigen";
        }
        if (officer.CanRelease)
            return officer.Automatic?.AfterRetreat==true ? "Rückzug · J" : "Hält · J";
        if (officer.BoundToHouse) return "Im Haus";
        if (officer.Directed && officer.Assignment?.Kind!=OrderKind.Retreat) return "Einzelauftrag";
        if (Order?.Sweep is { } sweep)
        {
            if (Contact is { } mg) return $"MG angreifen · {mg.Detail.Length}";
            if (sweep.Secured) return "Graben gesichert";
            if (!view.Members(Number).Any(p=>p.CanFollowPlatoon && Battle.CanAssault(p.Kind)))
                return "Kein Sturmtrupp frei";
            return sweep.Searching ? "Graben durchsuchen" : "Graben stürmen";
        }
        if (Contact is { } contact)
        {
            if (contact.Bypass) return "Umgeht Gegner";
            return $"Sicherung · {contact.Detail.Length}";
        }
        if (Returning is { } returning)
            return view.Members(Number).Any(p=>returning.Includes(p) && p.Waiting)
                ? "Rückweg blockiert" : Decision?.Choice.Action==MarchAction.Regroup ? "Sammelt Zug" : "Schließt auf";
        if (Bound is { CheckingRoute:true }) return "Prüft Marschweg";
        if (Bound is { } bound) return $"{bound.MovingName} vor · {bound.CoverName} sichert";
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
    public int PlacesFor(Platoon? group, Kind kind) => group==null ? (CanFormPlatoon ? Platoon.Limit : 0) :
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
    private const string AllPlatoonsTaken = "Höchstens zehn Züge pro Seite";

    private Platoon? GroupFor(Piece officer)
    {
        var groups = platoons[(int)officer.Side];
        if (officer.PlatoonNumber is int number) return groups[number];
        if (groups.Count+training.Where(t=>pieces[t.Key].Side==officer.Side)
            .Sum(t=>t.Value.PlannedOfficers)>=Platoon.PerSide) return null;
        for (int i=1;i<=Platoon.PerSide;i++)
            if (!groups.ContainsKey(i)) return new(i,officer.Id,officer.Cell,[]);
        return null;
    }

    private static Piece Attach(Piece unit, int? number)
    {
        bool clear = unit.Duty!=null || unit.Automatic is {AfterRetreat:false};
        return unit with
        {
            PlatoonNumber=number, Station=null, Joining=false, Waiting=false,
            // Temporary shelter stays temporary when changing platoons.
            DefenceHouse=number!=null && unit.DefenceHouse,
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
        if (GroupFor(officer) is not Platoon group) return AllPlatoonsTaken;
        int number = group.Number;
        if (group.Leader!=officer.Id || chosen.Any(p=>p.PlatoonNumber!=null && p.PlatoonNumber!=number))
            return "Zuerst aus dem bisherigen Zug herauslösen";
        var recruits = chosen.Where(p=>p.Id!=officer.Id && p.PlatoonNumber==null).ToArray();
        if (recruits.Length==0) return "Weitere Trupps auswählen";
        var slots=WithRecruits(Observe(side),group,recruits);
        if (slots.Length>Platoon.Limit)
            return "Höchstens zwölf Plätze plus Offizier · Ersatzplätze zählen mit";
        AssignOfficer(officer,group with { Strength=slots });
        foreach (var unit in recruits) pieces[unit.Id] = Attach(unit,number);
        return null;
    }

    private static ImmutableArray<Kind> WithRecruits(BattleView view,Platoon group,Piece[] recruits)
    {
        var slots = group.Strength;
        var vacancies = view.Missing(group).ToDictionary(b=>b.Kind,b=>b.Count);
        foreach (var unit in recruits)
        {
            if (vacancies.GetValueOrDefault(unit.Kind)>0)
                vacancies[unit.Kind]--;
            else
                slots = slots.Add(unit.Kind);
        }
        return slots;
    }

    private void AssignOfficer(Piece officer, Platoon group)
    {
        if (officer.PlatoonNumber==null)
            pieces[officer.Id] = Attach(officer,group.Number);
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
        if (GroupFor(officer) is not Platoon group) return AllPlatoonsTaken;
        if (group.Leader!=officerId) return "Ersatzoffizier ist noch unterwegs";
        var view = Observe(side);
        int places = view.PlacesFor(group,kind);
        if (count>places) return $"Nur noch {places} Plätze für {kind.Info().Name}";
        var post = School(view,officer.Cell,count);
        if (post==null) return "Zuerst eine Kaserne bereitstellen";
        int added = Math.Max(0,count-view.Vacancies(group,kind));
        var error = Enqueue(side,post.Id,new(kind,count,group.Number,added));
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
            group=LeaveDetail(group,id);
            slots = slots.Remove(pieces[id].Kind);
            pieces[id] = Attach(pieces[id],null);
        }
        groups[number] = group with { Strength=slots };
        // Vacant roster positions cannot keep a leaderless platoon alive.
        // As with the last casualty, retain paid orders as unassigned jobs.
        if (slots.IsEmpty || !pieces.Values.Any(p=>p.Side==side && p.PlatoonNumber==number))
            Disband(side,number);
        return null;
    }

    public string? Disband(Side side, int number)
    {
        if (Paused || Finished) return "Partie angehalten";
        if (!RemovePlatoon(side,number)) return "Zug nicht verfügbar";
        foreach (var unit in pieces.Values.Where(p=>p.Side==side && p.PlatoonNumber==number))
            pieces[unit.Id] = Attach(unit,null);
        return null;
    }

    // Keep the paid jobs and their deadlines. The next platoon using this
    // number must neither receive the old recruits nor lose slots on cancellation.
    private bool RemovePlatoon(Side side,int number)
    {
        if (!platoons[(int)side].Remove(number)) return false;
        foreach (var (id,line) in training)
            if (pieces[id].Side==side && line.Batches.Any(b=>b.PlatoonNumber==number))
                training[id] = line with { Batches=[..line.Batches.Select(b=>b.PlatoonNumber==number
                    ? new Batch(b.Kind,b.Count) : b)] };
        return true;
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
        groups[number] = group with { Replacement=officerId, Offer=null };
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
        if (officer) platoons[(int)side][number]=group with { Offer=null };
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
            RemovePlatoon(lost.Side,number);
            return;
        }
        if (group.Replacement==lost.Id)
            groups[number] = group with { Replacement=null };
        if (group.Screen!=null || group.Bound!=null || group.Guard!=null) groups[number]=LeaveDetail(group,lost.Id);
        if (group.Leader!=lost.Id) return;
        groups[number] = group with { Leader=null, Rally=lost.Cell, Contact=null, Returning=null,
            ReleasedEnemy=null, Decision=null, Bound=null, Guard=null, Regrouping=[] };
        foreach (var member in pieces.Values.Where(p=>p.Side==lost.Side && p.PlatoonNumber==number))
            pieces[member.Id] = member with { Station=null, Joining=false, Waiting=false, AidBase=member.Cell };
    }
}
