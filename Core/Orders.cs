namespace Redoubt;

public enum OrderKind { Attack, Retreat, Stop, Hold, Cover, Capture, Advance, Patrol, Assault, Barrage, FireLine, Ambush }
public record Assignment(OrderKind Kind, int ReferenceId = -1);

public sealed partial class Battle
{
    // One command may cover troops, aircraft and fixed positions. Each
    // participant gets its own legal target from the same observation.
    public string Order(Side side, IEnumerable<int> ids, OrderKind kind, int? zone = null,
        Cell? point = null, Cell? end = null)
    {
        if (Paused || Finished)
            return "Partie angehalten";
        var view = Observe(side);
        var selected = ids.ToHashSet();
        var group = view.Own.Where(p => selected.Contains(p.Id) && p.Commandable(Tick)).OrderBy(p => p.Id).ToArray();
        if (group.Length == 0 || group.Length != selected.Count)
            return "Einsatzbereite Einheiten wählen";
        if (kind==OrderKind.Ambush)
            return Ambush(view,group,point);
        if (PlatoonOrder.MissionFor(kind) is Mission mission && SelectedGroundPlatoon(view,group) is Platoon platoon)
        {
            if (DirectPlatoon(side,platoon.Number,mission,point,end,zone) is string error)
                return error;
            string missionLabel = $"{platoon.Number}. Zug · {platoons[(int)side][platoon.Number].Order!.Label}";
            if (mission==Mission.Retreat && group.Any(p=>p.Flight!=null))
            {
                foreach (var plane in group.Where(p=>p.Flight!=null)) Withdraw(plane,view);
                missionLabel+=" + Rückflug";
            }
            return missionLabel;
        }
        if (kind==OrderKind.Barrage)
        {
            if (point is not Cell aim || !board.Contains(aim))
                return "Ein Kartenfeld wählen";
            if (Map.TrenchVictory && Map.Headquarters(side.Other()).Contains(aim))
                return ProtectedHeadquarters;
            if (Map.Headquarters(side.Other()).Contains(aim) && group.All(p=>p.Kind==Kind.Heavy))
                return "Schwere Artillerie kann das gegnerische HQ nicht direkt anvisieren";
            if (view.FriendlyHouse(aim))
                return "Eigener Trupp im Gebäude";
            int guns = AssignFire(group,kind,[aim]);
            return guns==0 ? "Keine ausgewählte Artillerie in Reichweite" :
                $"Dauerfeuer   ·   {guns} von {group.Length} in Reichweite";
        }
        if (kind==OrderKind.FireLine)
        {
            if (point is not Cell first || end is not Cell last || first==last ||
                !board.Contains(first) || !board.Contains(last))
                return "Zwei verschiedene Kartenfelder wählen";
            var line = FireLine(first,last).RemoveAll(view.FriendlyHouse);
            int guns = AssignFire(group,kind,line);
            return guns==0 ? "Kein Feld der Linie in Reichweite" :
                $"Sperrfeuer   ·   {guns} von {group.Length} in Reichweite";
        }
        if (kind == OrderKind.Assault)
            return point is Cell focus ? Assault(group,view,focus) : "Graben wählen";
        if (kind == OrderKind.Stop)
            return Command(side, selected, null) ?? "Halt   ·   Laufende Aufträge beendet";

        if (kind is OrderKind.Capture or OrderKind.Cover or OrderKind.Advance or OrderKind.Patrol &&
            !group.Any(p => p.Kind.GroundTroop()))
            return "Einen Bodentrupp wählen";
        if (kind is OrderKind.Advance or OrderKind.Patrol)
        {
            if (point == null || kind == OrderKind.Patrol && end == null)
                return kind == OrderKind.Advance ? "Marschziel wählen" : "Zwei Patrouillenpunkte wählen";
            return March(group,view,point.Value,kind == OrderKind.Patrol ? end : null);
        }
        if (kind == OrderKind.Capture)
        {
            if (zone is int number && (number < 0 || number >= Map.Zones.Count))
                return "Unbekannte Kontrollzone";
            if (zone == null && view.Control.All(owner => owner == side))
                return "Alle Zonen in eigener Hand   ·   Zum Verstärken direkt wählen";
            zone ??= NearestZone(group,view);
            if (zone == null)
                return "Keine freie oder gegnerische Kontrollzone erreichbar";
        }

        int given = 0;
        foreach (var unit in group)
        {
            bool accepted = kind switch
            {
                OrderKind.Attack => AttackNearest(unit, view),
                OrderKind.Retreat => Withdraw(unit, view),
                OrderKind.Hold => Hold(unit),
                OrderKind.Cover => SeekCover(unit, view),
                OrderKind.Capture => TakeZone(unit, view, zone!.Value),
                _ => false
            };
            if (accepted)
                given++;
        }
        if (given == 0)
            return kind switch
            {
                OrderKind.Attack => "Kein sichtbarer Gegner erreichbar",
                OrderKind.Cover => "Keine freie Deckung erreichbar",
                OrderKind.Hold => "Bodentrupp oder Stellung wählen",
                OrderKind.Capture => "Kein freier Platz an der Kontrollzone",
                _ => group.Any(p => p.Kind.Mobile()) ? "Kein Rückzugsweg frei" : "Rückzug nur für mobile Einheiten"
            };
        string label = kind switch
        {
            OrderKind.Attack => "Angriff", OrderKind.Retreat => "Rückzug",
            OrderKind.Hold => "Stellung halten", OrderKind.Cover => "In Deckung gehen",
            OrderKind.Capture => $"{(Map.TrenchVictory ? "Graben" : "Kontrollzone")} {(char)('A'+zone!.Value)}",
            _ => "Auftrag"
        };
        return $"{label}   ·   {given} von {group.Length} bestätigt";
    }

    public static bool CanBombard(Piece unit,Scenario map,Cell aim) =>
        unit.Kind.Artillery() && map.Board.Contains(aim) && unit.Stats.Reaches(unit.Cell,aim) &&
        !((map.TrenchVictory || unit.Kind==Kind.Heavy) && map.Headquarters(unit.Side.Other()).Contains(aim));

    private bool CanAttack(Piece unit, Piece enemy, BattleView view) =>
        unit.Stats.Power > 0 && !Ignored(enemy) &&
        // Enemy HQs stay marked on the map even when out of sight.
        (enemy.Kind != Kind.HQ || !Map.TrenchVictory && unit.Kind!=Kind.Heavy && view.SeesAnyTile(enemy)) && enemy.Flight?.OnGround != true &&
        ClearSight(unit,enemy) &&
        (!enemy.Kind.Airborne() || unit.Kind.CanEngageAir() &&
            (enemy.Kind == Kind.Balloon || enemy.Ready(view.Tick))) &&
        (unit.Kind.Mobile() && !unit.Kind.Artillery() || unit.Stats.Reaches(unit.Cell,enemy.AimFrom(unit)));

    private bool AttackNearest(Piece unit, BattleView view)
    {
        int DistanceSquared(Cell c) => (c.X-unit.Cell.X)*(c.X-unit.Cell.X) + (c.Y-unit.Cell.Y)*(c.Y-unit.Cell.Y);
        foreach (var enemy in view.Contacts.Where(p => CanAttack(unit,p,view))
                     .OrderByDescending(p => p.Kind==Kind.Flame && unit.Stats.Reaches(unit.Cell,p.Cell))
                     .ThenBy(p => DistanceSquared(p.Nearest(unit.Cell))).ThenBy(p => p.Id))
        {
            if (Command(unit.Side,[unit.Id],enemy.AimFrom(unit)) != null)
                continue;
            if (!unit.Kind.Artillery())
                pieces[unit.Id] = pieces[unit.Id] with { Assignment = new(OrderKind.Attack,enemy.Id) };
            return true;
        }
        return false;
    }

    private bool Withdraw(Piece unit, BattleView view, Piece? rendezvous=null) =>
        unit.Kind.GroundTroop() && WithdrawToPost(unit,view) || WithdrawToLandmark(unit,view,rendezvous,out _);

    private bool WithdrawToLandmark(Piece unit, BattleView view, Piece? rendezvous,out Piece? chosen)
    {
        chosen=null;
        if (unit.Flight != null)
            return ApplyCommand(unit.Side,[unit.Id],null) == null;
        if (!unit.Kind.GroundTroop())
            return false;
        var blocked = Blocked(unit,view);
        var reserved = Reserved(unit);
        AllowPassage(unit,view,blocked,reserved);

        // A position is a landmark, never a destination inside a structure.
        // Prefer a free, reachable cell at a completed post to the HQ fallback.
        var posts = view.Own.Where(p => p.Ready(Tick) && (p.Kind.Outpost() || p.Kind == Kind.Sandbags)).ToArray();
        Piece[] common = rendezvous==null ? [] : [rendezvous];
        var headquarters=view.Own.Where(p=>p.Kind==Kind.HQ).ToArray();
        foreach (var (anchors,limit) in new[] { (common,rendezvous?.Kind==Kind.HQ ? BaseRadius : OutpostRadius),
            (posts,1), (headquarters,BaseRadius) })
        {
            if (anchors.Length == 0)
                continue;
            // Leave room for large groups. Reservations only block destinations,
            // not other units' paths through the same area.
            for (int radius=1; radius<=limit; radius++)
            {
                var destinations = new Dictionary<Cell,int>();
                foreach (var anchor in anchors)
                foreach (var center in anchor.Area.Cells())
                    for (int x=-radius; x<=radius; x++)
                    for (int y=-radius; y<=radius; y++)
                    {
                        if (Math.Max(Math.Abs(x),Math.Abs(y)) != radius)
                            continue;
                        var c = new Cell(center.X+x,center.Y+y);
                        if (board.Open(c) && !blocked.Contains(c) && !reserved.Contains(c))
                            destinations.TryAdd(c,anchor.Id);
                    }
                if (board.Closest(unit.Cell,destinations.Keys.ToHashSet(),blocked,breaches,unit.Garrisoned) is not Cell goal)
                    continue;
                chosen=anchors.First(p=>p.Id==destinations[goal]);
                if (goal == unit.Cell)
                    return FinishRetreat(unit);
                if (Command(unit.Side,[unit.Id],goal) != null)
                    continue;
                pieces[unit.Id] = pieces[unit.Id] with { Assignment = new(OrderKind.Retreat,destinations[goal]) };
                return true;
            }
        }
        return false;
    }

    private void UpdateAssignments()
    {
        // March orders turn or finish when moving onto the waypoint.
        static bool NeedsUpdate(Piece p) => p.Response == null && p.Passage == null &&
            p.Assignment is { Kind: not OrderKind.Hold }
            and not GunMove and not MarchOrder and not TrenchOrder and not FireOrder and not AmbushOrder;
        if (!pieces.Values.Any(NeedsUpdate))
            return;
        foreach (var side in Enum.GetValues<Side>())
        {
            var ordered = pieces.Values.Where(p => p.Side == side && NeedsUpdate(p)).ToArray();
            if (ordered.Length == 0)
                continue;
            var view = Observe(side);
            foreach (var unit in ordered)
            {
                var job = unit.Assignment!;
                if (job.Kind is OrderKind.Cover or OrderKind.Capture)
                {
                    UpdatePositionOrder(unit,view,job);
                    continue;
                }
                if (job.Kind == OrderKind.Attack)
                {
                    var enemy = view.Contacts.FirstOrDefault(p => p.Id == job.ReferenceId);
                    if (enemy != null && CanAttack(unit,enemy,view))
                    {
                        if (unit.Target is Cell mark && enemy.Occupies(mark))
                            continue;
                        if (Command(side,[unit.Id],enemy.AimFrom(unit)) == null)
                        {
                            pieces[unit.Id] = pieces[unit.Id] with { Assignment = job };
                            continue;
                        }
                    }
                }
                else if (job.Kind == OrderKind.Retreat)
                {
                    if (job is RetreatToPost planned &&
                        (unit.Target==null && !unit.Garrisoned ||
                         planned.Post.Bunker is { } bunker && (bunker.Trail.Any(breaches.Contains) ||
                            FrontThreatened(side,bunker.Door))))
                    {
                        WithdrawToPost(unit,view);
                        continue;
                    }
                    if (job is not RetreatToPost && job.ReferenceId<0)
                    {
                        if (unit.Id%TicksPerSecond==Tick%TicksPerSecond) Withdraw(unit,view);
                        continue;
                    }
                    if (unit.Target is not Cell goal || unit.Cell == goal)
                    {
                        if (job is RetreatToPost arrival)
                            SetRetreatPost(unit,unit.Cell,arrival.Post);
                        else FinishRetreat(unit);
                        continue;
                    }
                    // A free destination can be encircled by settled troops.
                    // Reconsider a queue that has made no progress for two seconds.
                    bool stuck=queue.TryGetValue(unit.Id,out var wait) && Tick-wait.Since>=2*TicksPerSecond;
                    var anchor=pieces.GetValueOrDefault(job.ReferenceId);
                    bool valid=job is RetreatToPost ? !breaches.Contains(goal) : anchor!=null;
                    if (valid && !stuck && OnTheWay(unit,goal,view))
                    {
                        // A casualty can release a reservation long before
                        // the next squad reaches its temporary destination.
                        if (job is RetreatToPost march && unit.Id%TicksPerSecond==Tick%TicksPerSecond &&
                            !Map.Lines[(int)side].Front.Contains(goal) &&
                            ChoosePost(unit,view,march.Post) is { } plan &&
                            (plan.At!=goal || plan.Post!=march.Post))
                            SetRetreatPost(unit,plan.At,plan.Post);
                        continue;
                    }
                    if (!Withdraw(unit,view,FormationOf(unit)?.Order?.Task==Mission.Retreat ? anchor : null))
                        AwaitRetreat(unit);
                    continue;
                }
                // A lost contact never turns into a move to its last known position.
                ApplyCommand(side,[unit.Id],null);
            }
        }
    }
}
