namespace Redoubt;

// Each level adds a capability. Posture and opponent difficulty are independent.
public enum Autonomy { Manual, Protection, Support, Independent }

public enum DutyKind { Zone, Defence, Headquarters }
public sealed record Duty(DutyKind Kind, int Zone = -1);

public sealed partial class Battle
{
    private readonly Autonomy[] defaults = [Autonomy.Support, Autonomy.Support];

    private Autonomy Level(Piece unit) => unit.Override ?? defaults[(int)unit.Side];

    internal void AssignDuty(Side side, Directive action)
    {
        var unit = pieces[action.Id];
        Cell? target = unit.Cell == action.Goal ? null : action.Goal;
        if (ApplyCommand(side,[action.Id],target) == null)
            pieces[action.Id] = pieces[action.Id] with { Duty = action.Duty };
    }

    private void DelegateOrders()
    {
        if (Tick % TicksPerSecond != 0)
            return;
        foreach (var side in Enum.GetValues<Side>())
        {
            if (!pieces.Values.Any(p => p.Side == side && p.PlatoonNumber==null && p.Kind.GroundTroop() && !p.Kind.SupportRole() &&
                Level(p) == Autonomy.Independent && !p.Directed))
                continue;
            var strategy = new Strategy(Observe(side),Difficulty.Schwer,true);
            foreach (var action in strategy.Plan())
                AssignDuty(side,action);
        }
    }

    // A null selection changes the side's default. A null level on a selection
    // removes the overrides. Validate the entire selection before writing.
    public string? SetAutonomy(Side side, Autonomy? level, IEnumerable<int>? selection = null)
    {
        if (Paused || Finished)
            return "Partie angehalten";
        if (!Enum.IsDefined(side) || level is Autonomy choice && !Enum.IsDefined(choice) ||
            selection == null && level == null)
            return "Ungültige Autonomiestufe";
        var ids = selection?.Distinct().ToArray();
        if (ids != null && (ids.Length == 0 || ids.Any(id => !pieces.TryGetValue(id, out var p) ||
            p.Side != side || !p.Kind.GroundTroop() || !p.Ready(Tick))))
            return "Einsatzbereite eigene Bodentrupps wählen";

        if (ids == null)
            defaults[(int)side] = level!.Value;
        foreach (var unit in pieces.Values)
        {
            if (unit.Side != side || !unit.Kind.GroundTroop() ||
                (ids == null ? unit.Override != null : !ids.Contains(unit.Id)))
                continue;
            var updated = ids == null ? unit : unit with { Override = level };
            var active = Level(updated);
            if (active < Autonomy.Independent && updated.Duty != null)
                updated = updated with { Duty = null, Target = null };
            if (updated.Assignment is SecuredPosition)
            {
                if (active == Autonomy.Independent)
                    updated = updated with { Assignment = null, Target = null };
                if (active == Autonomy.Manual)
                    updated = updated with { Target = null };
            }
            if (active < Autonomy.Support)
            {
                if (updated.Automatic is { AfterRetreat:false })
                    updated = updated with { Automatic = null, Target = null };
                if (updated.RepairOrder == null)
                    updated = updated with { Repairing = null };
                if (active == Autonomy.Manual || updated.Response is { Maneuver: true })
                    updated = updated with { Response = null };
            }
            pieces[unit.Id] = updated;
        }
        return null;
    }

    // Release only stationary orders. This is safe even in a mixed group
    // with an ongoing march, patrol, repair, or explicit building order.
    public int Release(Side side, IEnumerable<int> ids)
    {
        if (Paused || Finished)
            return 0;
        int released = 0;
        foreach (int id in ids.Distinct())
        {
            if (!pieces.TryGetValue(id, out var unit) || unit.Side != side ||
                !unit.Kind.GroundTroop() || !unit.Ready(Tick) || !unit.CanRelease)
                continue;
            pieces[id] = unit with { Halted = false, Assignment = null, Automatic = null, Target = null };
            released++;
        }
        return released;
    }
}
