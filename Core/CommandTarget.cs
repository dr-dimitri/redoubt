namespace Redoubt;

public enum TargetAction { Move, Position, Occupy, Occupied, Attack, Treat, Repair, Recall, Relocate, Invalid, Wait }

public sealed record CommandTarget(TargetAction Action, int[] Participants, int[] Guns, Platoon? Group=null);

public partial record BattleView
{
    // Resolve intent from the player's observation only. Route checks and the
    // actual changes to orders still belong to Battle, once the player clicks.
    public CommandTarget PlanCommand(IReadOnlySet<int> selection, Cell at, bool attackBuilding=false)
    {
        var selected=Own.Where(p=>selection.Contains(p.Id)).ToArray();
        var guns=selected.Where(p=>p.Kind.Artillery()).Select(p=>p.Id).ToArray();
        var members=selected.Where(p=>!p.Kind.Artillery()).ToArray();
        var ids=members.Select(p=>p.Id).ToArray();
        if (members.Length==0)
            return new(guns.Length>0 ? TargetAction.Relocate : TargetAction.Invalid,ids,guns);

        bool house=StandingHouse(at);
        bool occupy=!attackBuilding && house && members.Any(p=>p.Kind.GroundTroop()) &&
            Occupant(at)?.Side!=Side.Other();
        if (!occupy && !attackBuilding && Battle.SelectedPlatoon(this,ids.ToHashSet()) is Platoon group)
            return new(TargetAction.Position,ids,guns,group);

        var enemy=Contacts.FirstOrDefault(p=>p.Occupies(at));
        // A fixed position must not veto an ordinary move.
        if (!occupy && members.Any(p=>p.Kind.Mobile()))
        {
            members=members.Where(p=>p.Kind.Mobile() || p.Stats.Reaches(p.Cell,at) && (house || enemy!=null)).ToArray();
            ids=members.Select(p=>p.Id).ToArray();
        }
        if (members is [{Kind:Kind.Medic} medic] &&
            Own.FirstOrDefault(p=>p.Cell==at && p.PatientOf(medic,Tick)) is Piece patient)
            return new(CanTreat(medic,patient) ? TargetAction.Treat : TargetAction.Invalid,ids,guns);
        bool wait=members.Any(p=>p.Kind.GroundTroop()) &&
            Own.Any(p=>!selection.Contains(p.Id) && Battle.HoldsPlace(p,at));
        if (occupy)
        {
            if (wait) return new(TargetAction.Wait,ids,guns);
            return new(Occupant(at)==null ? TargetAction.Occupy : TargetAction.Occupied,ids,guns);
        }
        if (FriendlyHouse(at) || Map.TrenchVictory && Map.Headquarters(Side.Other()).Contains(at) ||
            enemy?.Kind==Kind.Balloon && !members.Any(p=>p.Kind.CanEngageAir()))
            return new(TargetAction.Invalid,ids,guns);
        if (members.Any(p=>p.Kind==Kind.Pioneer) && Own.Any(p=>p.Cell==at && p.Damaged(Tick)))
            return new(TargetAction.Repair,ids,guns);
        if (members.Any(p=>p.Flight!=null) && Own.Any(p=>p.Kind==Kind.Airfield && p.Cell==at && p.Ready(Tick)))
            return new(TargetAction.Recall,ids,guns);
        if ((house || enemy!=null && (enemy.Kind!=Kind.HQ || SeesAnyTile(enemy))) &&
            members.Any(p=>p.Stats.Power>0 && (p.Kind.Mobile() || p.Stats.Reaches(p.Cell,at))))
            return new(TargetAction.Attack,ids,guns);
        if (wait) return new(TargetAction.Wait,ids,guns);
        return new(members.Any(p=>p.Kind.Mobile()) ? TargetAction.Move : TargetAction.Invalid,ids,guns);
    }

    public bool CanTreat(Piece medic,Piece patient) => medic.Kind==Kind.Medic && medic.Ready(Tick) &&
        !medic.BoundToHouse && patient.PatientOf(medic,Tick) &&
        !Own.Any(p=>p.Id!=medic.Id && p.PatientOrder==patient.Id);
}

public sealed partial class Session
{
    // A targeted support command must never fall back to moving the selection
    // if the patient recovered or the damaged position disappeared.
    public string? Assist(Kind role, Cell target)
    {
        if (Network!=null) return Submit(new(PlayerAction.Assist,(int)role,Units:[..Selection],Point:target));
        var before=View;
        var helpers=before.Own.Where(p=>Selection.Contains(p.Id) && p.Kind==role && p.Commandable(before.Tick))
            .Select(p=>p.Id).ToHashSet();
        var plan=before.PlanCommand(helpers,target);
        if (role==Kind.Medic && plan.Action!=TargetAction.Treat)
            return "Einen verwundeten eigenen Trupp wählen";
        if (role==Kind.Pioneer && plan.Action!=TargetAction.Repair)
            return "Eine beschädigte eigene Stellung oder einen Ballon wählen";
        if (role is not (Kind.Medic or Kind.Pioneer)) return "Sanitäter oder Pioniere wählen";
        var error=Match.Command(Player,helpers,target);
        if (error==null) Attempt?.Issued(before,View,helpers,null,target,null,false);
        return error;
    }
}
