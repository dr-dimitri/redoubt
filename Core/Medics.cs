namespace Redoubt;

public sealed partial record Piece
{
    public bool PatientOf(Piece medic,int tick) => Id!=medic.Id && Side==medic.Side &&
        Kind.GroundTroop() && Health>0 && Health<Stats.Health && Ready(tick) && !Underground(tick);
}

public sealed partial class Battle
{
    public const int AidRadius = 4;
    private readonly Dictionary<int,bool> medicalContacts = [];
    private readonly Random medicalRoll;

    // Contact is shared by the opposing side and lasts through changes of
    // observer. An actual loss of sight ends it. The roll never alters area damage.
    private void ObserveMedics(Piece[] visible)
    {
        foreach (int id in medicalContacts.Keys.ToArray())
            if (!visible.Any(p=>p.Id==id))
                medicalContacts.Remove(id);
        foreach (var medic in visible)
            if (medic.Kind==Kind.Medic && !medicalContacts.ContainsKey(medic.Id))
                medicalContacts[medic.Id] = medicalRoll.Next(2)==0;
    }

    internal bool Ignored(Piece unit) => unit.Kind==Kind.Medic &&
        medicalContacts.GetValueOrDefault(unit.Id) && Map.Lines[(int)unit.Side.Other()].BeyondFront(unit.Cell);

    private string? Treat(Piece medic,Piece patient)
    {
        if (!medic.Ready(Tick) || medic.BoundToHouse || !patient.PatientOf(medic,Tick))
            return "Einen verwundeten eigenen Trupp wählen";
        if (pieces.Values.Any(p=>p.Id!=medic.Id && p.PatientOrder==patient.Id))
            return "Patient bereits zugewiesen";
        if (board.Route(medic.Cell,patient.Cell,FixedSites(Observe(medic.Side)),breaches,reach:1,
            leaveHouse:medic.Garrisoned,enterHouse:patient.Garrisoned)==null)
            return "Verwundeter nicht erreichbar";
        ApplyCommand(medic.Side,[medic.Id],null);
        pieces[medic.Id] = pieces[medic.Id] with { PatientOrder=patient.Id };
        return null;
    }

    private void PrepareAid()
    {
        if (!pieces.Values.Any(p=>p.Kind==Kind.Medic)) return;
        var claimed = new HashSet<int>();
        // Orders precede ongoing treatments. Keep a patient until recovery
        // instead of switching on every change in relative health.
        foreach (var medic in pieces.Values.Where(p=>p.Kind==Kind.Medic && p.Ready(Tick) && p.Passage==null)
            .OrderBy(p=>p.PatientOrder==null).ThenBy(p=>p.Treating==null).ThenBy(p=>p.Id).ToArray())
        {
            bool direct = medic.PatientOrder!=null;
            bool standing = medic.CanRelease;
            var updated = medic with { Treating=null };
            if (medic.PlatoonNumber==null || medic.Treating!=null)
                updated = updated with { Station=null };
            pieces[medic.Id] = updated;
            var group = medic.PlatoonNumber is int n ? platoons[(int)medic.Side][n] : null;
            bool marching=group?.Order?.Task==Mission.Retreat && medic.Assignment?.Kind==OrderKind.Retreat && medic.Target!=null;
            bool retreat=marching || medic.SupportingRetreat;
            if (medic.Halted || medic.Response!=null || medic.Automatic is { Bunker:not null } or { Prone:true } ||
                medic.BoundToHouse || medic.Joining ||
                !direct && !retreat && (medic.Target!=null || medic.Directed && !standing))
                continue;
            var origin = group?.Leader!=null ? group.Rally : medic.AidBase ?? medic.Cell;
            bool search = medic.SupportingRetreat || !marching && !standing && (direct || Level(medic)>=Autonomy.Support);
            var view = Observe(medic.Side);
            var blocked = Blocked(medic,view);
            HashSet<Cell>? passage=null;
            var safe=SafeSupportRoute(view,avoidShells:retreat);
            bool Local(Cell c) => direct || (retreat || c.Within(origin,AidRadius)) && safe(c);
            // During a bound only treat beside a protected halt. Never
            // send a moving medic back through the column to chase a patient.
            if (marching && (!medic.Cell.Within(origin,Platoon.Radius) ||
                !view.Cover(medic.Cell) && !NearSandbags(medic,view.Own) || !safe(medic.Cell))) continue;
            Cell[]? Approach(Piece patient)
            {
                if (retreat && (!safe(patient.Cell) || patient.PlatoonNumber!=medic.PlatoonNumber &&
                    !view.Members(group!.Number).Any(p=>p.Kind!=Kind.Medic && Spots(p,patient)))) return null;
                if (patient.Cell.Within(medic.Cell,1)) return [];
                if (!search || !direct && !retreat && !patient.Cell.Within(origin,AidRadius)) return null;
                var goals = Board.Cardinal(patient.Cell).Where(c=>board.Open(c) &&
                    !blocked.Contains(c) && Local(c)).ToHashSet();
                // A guarded ladder can be the only way out of the trench.
                // Keep the treatment site free even when sharing the approach.
                return board.NearestRoute(medic.Cell,goals,blocked,breaches,medic.Garrisoned,allowed:Local) ??
                    board.NearestRoute(medic.Cell,goals,passage ??= TravelObstacles(view,medic),
                        breaches,medic.Garrisoned,allowed:Local);
            }
            var patients = from p in view.Own
                where p.PatientOf(medic,Tick) && !claimed.Contains(p.Id) && (!direct || p.Id==medic.PatientOrder)
                let path = Approach(p)
                where path!=null
                orderby retreat && p.PlatoonNumber!=medic.PlatoonNumber,
                    !retreat && p.Id!=medic.Treating, (double)p.Health/p.Stats.Health,
                    p.PlatoonNumber!=medic.PlatoonNumber, path.Length, p.Id
                select (Patient:p,Path:path);
            if (patients.FirstOrDefault() is {Patient: not null} choice)
            {
                claimed.Add(choice.Patient.Id);
                // Keep the medic's seat free while the treatment replaces the march.
                var post=standing ? medic.Automatic : null;
                if (medic.SupportingRetreat && post is { Trench:true, MedicPost:null })
                    post=post with { MedicPost=medic.Target ?? medic.Cell };
                updated = updated with { Treating=choice.Patient.Id,
                    Station=choice.Path.Length>0 ? choice.Path[^1] : null, Waiting=false,
                    Target=medic.SupportingRetreat ? null : medic.Target,
                    AidBase=direct || retreat ? null : origin, Automatic=post };
            }
            if (updated.Treating==null)
            {
                if (direct && (!pieces.TryGetValue(medic.PatientOrder!.Value,out var p) || !p.PatientOf(medic,Tick)))
                    updated = updated with { PatientOrder=null, Waiting=false };
                else if (direct)
                    updated = updated with { Waiting=true };
                if (!direct && group?.Leader==null && medic.AidBase is Cell home)
                    updated = medic.Cell==home || !search ? updated with { AidBase=null } :
                        updated with { Station=home };
            }
            pieces[medic.Id] = updated;
        }
    }

    private void Heal()
    {
        foreach (var medic in pieces.Values)
        {
            if (medic.Treating is not int id || medic.MoveAt>Tick || medic.Underground(Tick) ||
                !pieces.TryGetValue(id,out var patient) || !patient.PatientOf(medic,Tick) ||
                !medic.Cell.Within(patient.Cell,1))
                continue;
            // Alternating 1 and 2 at four fixed steps per second gives 6 HP/s.
            int health = Math.Min(patient.Stats.Health,patient.Health+1+(Tick&1));
            pieces[id] = patient with { Health=health };
            if (health==patient.Stats.Health)
                pieces[medic.Id] = medic with { Treating=null, PatientOrder=null, Station=null };
        }
    }
}
