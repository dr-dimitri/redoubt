namespace Redoubt;

public sealed partial class Battle
{
    // Commands addressed to an officer or to exactly his whole platoon are
    // missions. A subset or several platoons still receive individual orders.
    public static Platoon? SelectedPlatoon(BattleView view, IReadOnlySet<int> ids)
    {
        if (ids.Count==0 || view.Platoons.Length==0) return null;
        return view.Platoons.FirstOrDefault(g=>g.Leader is int id && ids.Contains(id) &&
            (ids.Count==1 || ids.SetEquals(view.Members(g.Number).Select(p=>p.Id))));
    }

    // M, U, Z and T address the foot troops. An accompanying gun or
    // aircraft cannot turn a mission into individual orders for the men.
    public static Platoon? SelectedGroundPlatoon(BattleView view, IEnumerable<Piece> units) =>
        view.Platoons.Length==0 ? null :
            SelectedPlatoon(view,units.Where(p=>p.Kind.GroundTroop()).Select(p=>p.Id).ToHashSet());

    // Let a temporary reaction finish before assigning the next post.
    // A retreat is issued only once and must reach those members as well.
    private static bool Available(Piece p) => p.CanFollowPlatoon && p.Response==null;

    public string? DirectPlatoon(Side side, int number, Mission task, Cell? point=null,
        Cell? end=null, int? zone=null)
    {
        if (Paused || Finished) return "Partie angehalten";
        var groups = platoons[(int)side];
        if (!groups.TryGetValue(number,out var group) || group.Leader is not int id)
            return "Einsatzbereiten Offizier wählen";
        var officer = pieces[id];
        var view = Observe(side);
        var members = view.Members(number).ToArray();
        if (officer.HasHouseOrder) return "Zuerst das Gebäude verlassen";
        if (!Enum.IsDefined(task)) return "Unbekannter Zugauftrag";
        if (task==Mission.Assault)
            return StormTrench(view,group,officer,members,point);
        if (task==Mission.Retreat)
            return WithdrawPlatoon(view,group,officer,members,false) ? null : "Kein Rückzugsweg frei";
        if (task==Mission.Capture)
        {
            zone ??= NearestZone(members.Where(p=>p.Id==id || p.CanFollowPlatoon).ToArray(),view);
            if (zone is not int i || i<0 || i>=Map.Zones.Count)
                return "Keine erreichbare Kontrollzone";
            point = Map.Zones[i].Cell;
        }
        if (point is not Cell goal) return "Ziel wählen";
        if (task==Mission.Defend && officer.DefenceHouse && goal==officer.Cell &&
            group.Order?.Task==Mission.Defend) goal = group.Order.Goal;
        if (PointError(view,goal) is string error) return error;
        if (task==Mission.Patrol && (end is not Cell turn || PatrolPath(view,goal,turn)==null))
            return "Kein begehbarer Hin- und Rückweg";
        if (board.Route(officer.Cell,goal,FixedSites(view),breaches,leaveHouse:officer.Garrisoned)==null)
            return "Ziel unerreichbar";
        // Only the officer receives the explicit command. Orders given directly
        // to individual members, including indefinite ones, are never cleared.
        ApplyCommand(side,[id],null);
        groups[number] = groups[number] with { Order=new(task,goal,end,zone ?? -1), Decision=null };
        return null;
    }

    // Compare the formation immediately around the manoeuvre. Orders between
    // ticks and casualties in ResolveCombat must not count as reunions.
    internal Action<int,Side,Platoon,Platoon>? RecordMarch { get; set; }

    private void ArrangeFormations()
    {
        if (platoons[0].Count+platoons[1].Count==0) return;
        foreach (var side in Enum.GetValues<Side>())
        {
            var groups = platoons[(int)side];
            if (groups.Count==0) continue;
            var view = Observe(side);
            var occupied = view.Own.Concat(view.Contacts).Where(p=>p.Kind!=Kind.Biplane).OccupiedCells();
            HashSet<Cell>? exits=null;
            var reserved = new HashSet<Cell>();
            foreach (var p in view.Own) ReservePlaces(p,reserved,station:false);
            foreach (var group in view.Platoons)
            {
                var members = view.Members(group.Number).OrderBy(p=>p.Id).ToArray();
                var current = group;
                if (group.Leader==null)
                {
                    if (group.Replacement is not int next || !Available(pieces[next])) continue;
                    var replacement = pieces[next];
                    var near = members.Where(p=>p.Id!=next && !p.Underground(Tick))
                        .MinBy(p=>(p.Cell.Distance(group.Rally),p.Id));
                    // Wait for sheltered members to return. A sole survivor
                    // has nobody left to meet and can take command here.
                    if (near==null && members.Length>1) continue;
                    if (near!=null && !replacement.Cell.Within(near.Cell,HandoverRadius))
                    {
                        Assemble(replacement,near.Cell,view,reserved);
                        continue;
                    }
                    current = group with { Leader=next, Replacement=null };
                    if (current.Order?.Task==Mission.Retreat) Withdraw(replacement,view);
                }
                var officer = pieces[current.Leader!.Value];
                var order = current.Order;
                if (order?.Task==Mission.Retreat && !officer.CanRelease && !officer.Directed)
                    order = null;
                if (order is { Task:Mission.Patrol, Return:Cell back } && officer.Cell==order.Goal)
                    order = order with { Goal=back, Return=order.Goal };
                current = current with { Rally=officer.Cell, Order=order };
                if (order?.Task==Mission.Retreat)
                {
                    groups[current.Number]=ArrangeRetreat(current,officer,members,view);
                    continue;
                }
                bool conducting = Available(officer);
                if (order?.Sweep is { } sweep)
                {
                    if (conducting)
                        groups[current.Number]=ArrangeAssault(current,officer,members,view,sweep,occupied,reserved);
                    else
                    {
                        foreach (var member in members) SetStation(member,null,false);
                        groups[current.Number]=current with { Contact=null, Returning=null };
                    }
                    continue;
                }
                current=PlanContact(current,officer,members,view,conducting);
                bool gathering=current.Decision?.Choice.Action==MarchAction.Regroup;
                current=ArrangeDetail(current,officer,members,view,occupied,reserved);
                if (current.Tactic==MarchTactic.Bounding || current.Bound!=null ||
                    current.Decision?.Choice.Action is MarchAction.Fight or MarchAction.Cover)
                    current=ArrangeBound(current,officer,members,view,conducting,occupied,reserved);
                RecordMarch?.Invoke(Tick,side,group,current);
                groups[current.Number]=current;
                if (current.Bound!=null) continue;
                if (current.Screen is { } detail)
                    members=members.Where(p=>!detail.Includes(p)).ToArray();
                var passing=current.Contact;
                if (conducting && order?.Task==Mission.Defend)
                {
                    ArrangeDefence(officer,members,order.Goal,view,occupied,reserved);
                    continue;
                }
                var centre = officer.Cell;
                Cell? destination = conducting ? order?.Goal : null;
                // A newly formed platoon gathers around its officer. Keep the
                // doors of active barracks clear, even on a single-exit site.
                // A direct order or a platoon mission takes precedence.
                bool assembling=conducting && order==null && view.Training.Count>0;
                if (assembling)
                {
                    exits??=view.Own.Where(p=>p.Kind==Kind.Barracks && view.Training.ContainsKey(p.Id))
                        .SelectMany(p=>Board.Cardinal(p.Cell)).ToHashSet();
                    if (exits.Contains(centre) && !officer.Garrisoned)
                    {
                        var threats=Threats(view);
                        destination=board.PassingPlaces(centre,occupied,breaches)
                            .Where(c=>!exits.Contains(c) && !reserved.Contains(c) &&
                                !threats.Any(t=>t.Stats.Reaches(t.Cell,c)) && !view.Incoming.Any(s=>s.Impact.Contains(c)))
                            .Select(c=>(Cell?)c).FirstOrDefault();
                    }
                }
                if (gathering) destination=centre;
                if (destination is Cell goal && order?.Task is Mission.Position or Mission.Patrol &&
                    view.Own.Any(p=>p.Id!=officer.Id && HoldsPlace(p,goal) &&
                        (p.PlatoonNumber!=group.Number || !Available(p))))
                {
                    var path=WaitingRoute(view,officer,goal,reserved);
                    destination=path is { Length:>0 } ? path[^1] : centre;
                }
                Zone? section = order?.Task==Mission.Capture ? Map.Zones[order.Zone] : null;
                // Keep one non-support squad on the scoring area. Leave the
                // officer in cover nearby once a guard can take over.
                var guard = section==null || !section.Cell.Within(centre,Platoon.Radius) ? null : members.Where(p=>!p.Kind.SupportRole() &&
                    p.Cell.Within(centre,Platoon.Radius) && Available(p))
                    .MinBy(p=>(!section.Contains(p.Cell),p.Cell.Distance(section.Cell),p.Id));
                // An escort takes the exposed place nearest a contact. The officer
                // has ordinary health and protection from the terrain, like his men.
                bool GuardsGoal(Piece p) => current.Tactic is MarchTactic.Flexible or MarchTactic.Objective &&
                    order is { Task:Mission.Position or Mission.Capture or Mission.Patrol } &&
                    p.Cell.Within(order.Goal,p.Stats.Range+1);
                var contacts=view.Contacts.Where(p=>p.Id!=passing?.Enemy && p.Id!=current.ReleasedEnemy &&
                    (p.Kind.Captures() || p.Kind==Kind.Nest) && p.Cell.Within(centre,Platoon.Radius));
                // At a defended goal a nearer threat can be between the
                // officer and the defender, even on a diagonal approach.
                bool approach=current.Screen==null &&
                    current.Decision is { Choice.Action:MarchAction.Fight or MarchAction.Cover,Situation.Urgent:false } &&
                    contacts.Any(p=>p.Ready(Tick) && GuardsGoal(p));
                bool InFront(Piece p) => approach && p.Ready(Tick) && destination is Cell aim &&
                    centre.Within(p.Cell,p.Stats.Range+1) &&
                    (p.Cell.X-centre.X)*(aim.X-centre.X)+(p.Cell.Y-centre.Y)*(aim.Y-centre.Y)>0;
                var contact=contacts.MinBy(p=>(!InFront(p),!GuardsGoal(p),p.Cell.Distance(centre),p.Id));
                var escort = contact==null ? null : members.Where(p=>p.Id!=guard?.Id && !p.Kind.SupportRole() &&
                    p.Cell.Within(centre,Platoon.Radius) && Available(p))
                    .MinBy(p=>(p.Cell.Distance(contact.Cell),p.Id));
                bool threatened=contact!=null && InFront(contact);
                // Keep one free squad close enough to support the escort.
                // Both stay in formation and keep their usual combat stops.
                var support=escort==null || contact==null || !threatened ? null :
                    members.Where(p=>p.Id!=escort.Id && p.Id!=guard?.Id && Fit(p) && p.Ready(Tick) &&
                        p.Cell.Within(centre,Platoon.Radius) && !CanEngage(p,contact))
                    .MinBy(p=>(p.Cell.Distance(contact.Cell),p.Id));
                if (destination is Cell target && centre.Within(target,3) && guard!=null)
                    destination = centre;
                if (destination is Cell forward && contact!=null && (escort!=null || guard!=null) &&
                    (threatened || forward.Distance(contact.Cell)<centre.Distance(contact.Cell)) &&
                    centre.Within(contact.Cell,contact.Stats.Range+1))
                    destination = centre;
                if (officer.DefenceHouse && destination==centre) destination = order?.Goal;
                if (destination is Cell march && march!=centre && !march.Within(centre,1))
                {
                    var route = board.Route(centre,march,FixedSites(view),breaches,leaveHouse:officer.Garrisoned,
                        allowed:passing==null ? null : passing.Clear);
                    if (route is { Length:>0 }) centre = route[Math.Min(1,route.Length-1)];
                }
                SetStation(officer,destination,false);
                reserved.Add(destination ?? officer.Cell);
                // Keep the existing spacing for up to ten squads plus the
                // officer. Larger formations need one more ring of cells.
                int radius = members.Length>11 ? Platoon.Radius-1 : 4;
                bool protect=current.Decision?.Choice.Action==MarchAction.Cover;
                var assigned = new List<(Cell Cell,Kind Kind)> { (centre,Kind.Officer) };
                foreach (var member in members.Where(p=>p.Id!=officer.Id)
                    .OrderBy(p=>p.Id==guard?.Id ? 0 : p.Id==support?.Id ? 1 : 2))
                {
                    if (!Available(member) || !conducting || member.Treating!=null && member.Cell.Within(officer.Cell,AidRadius))
                    {
                        SetStation(member,null,false);
                        continue;
                    }
                    if (!member.Cell.Within(officer.Cell,Platoon.Radius) ||
                        member.Joining && !member.Cell.Within(officer.Cell,4))
                    {
                        Assemble(member,officer.Cell,view,reserved);
                        continue;
                    }
                    bool scoring = member.Id==guard?.Id;
                    var places = scoring ? section!.Sites() : Nearby(centre,radius);
                    bool Free(Cell c) => board.Open(c) && !reserved.Contains(c) && (passing==null || passing.Clear(c)) &&
                        (!assembling || !exits!.Contains(c)) &&
                        (c==member.Cell || !occupied.Contains(c));
                    int Cost(Cell c)
                    {
                        int crowd = 0;
                        foreach (var other in assigned)
                            crowd += Crowding(member.Kind,c,other.Kind,other.Cell);
                        int gap = Math.Abs(c.Distance(centre)-(member.Kind==Kind.Medic ? 2 : 3));
                        int shield = member.Id==escort?.Id ? 5*c.Distance(contact!.Cell) : 0;
                        if (member.Id==support?.Id && !member.Stats.Reaches(c,contact!.Cell)) shield=24;
                        return 8*crowd + 2*gap + c.Distance(member.Cell) + shield -
                            (member.Station==c ? 3 : 0);
                    }
                    // Keep the mission, scoring guard and ordinary combat stops.
                    // Under pressure prefer a nearby sheltered place in formation.
                    bool Shelter(Cell c) => (c==member.Cell || board.Adjacent(member.Cell,c)) && view.Cover(c) &&
                        !view.Incoming.Any(s=>s.Impact.Contains(c)) &&
                        (!board.Trenches.Contains(c) || board.Trenches.Contains(member.Cell) ||
                            board.Route(c,officer.Cell,FixedSites(view),breaches)!=null);
                    var free=places.Where(Free);
                    var ranked=protect && !scoring && view.Level(member)>=Autonomy.Protection
                        ? free.OrderByDescending(Shelter).ThenBy(Cost) : free.OrderBy(Cost);
                    var best=ranked.FirstOrDefault(member.Cell);
                    reserved.Add(best);
                    assigned.Add((best,member.Kind));
                    SetStation(member,best,false);
                }
            }
        }
    }

    private static IEnumerable<Cell> Nearby(Cell centre,int radius)
    {
        for (int y=centre.Y-radius;y<=centre.Y+radius;y++)
        for (int x=centre.X-radius;x<=centre.X+radius;x++)
        {
            var cell = new Cell(x,y);
            if (cell.Within(centre,radius)) yield return cell;
        }
    }

    private void SetStation(Piece unit, Cell? goal, bool joining)
    {
        pieces[unit.Id] = unit with
        {
            Station=goal, Joining=joining, Waiting=unit.WaitFor!=null && unit.Target==null || joining && goal==null ||
                unit.Waiting && goal!=null && goal!=unit.Cell && goal==unit.Station
        };
    }

    private void Assemble(Piece unit,Cell centre,BattleView view,HashSet<Cell> reserved)
    {
        var blocked = Blocked(unit,view);
        var allies = view.Own.Where(p=>p.Kind.GroundTroop() && p.Id!=unit.Id).ToArray();
        var threats = Threats(view);
        bool Clear(Cell c) => !threats.Any(t=>t.Stats.Reaches(t.Cell,c));
        var goals = Nearby(centre,3).Where(c=>board.Open(c) && !reserved.Contains(c) &&
            !blocked.Contains(c) && Clear(c)).ToHashSet();
        var spaced = goals.Where(c=>!allies.Any(p=>Crowding(unit.Kind,c,p.Kind,p.Cell)>=3) &&
            !reserved.Any(p=>Crowding(unit.Kind,c,Kind.Infantry,p)>=3)).ToHashSet();
        Cell? Find(HashSet<Cell> candidates) => board.Closest(unit.Cell,candidates,blocked,breaches,unit.Garrisoned,Clear);
        var place = Find(spaced) ?? Find(goals);
        bool waiting = place==null;
        if (waiting && !view.Cover(unit.Cell))
        {
            // Wait nearby, without committing to a second long journey.
            bool Local(Cell c) => c.Within(unit.Cell,2) && Clear(c);
            var shelter = Nearby(unit.Cell,2).Where(c=>board.Open(c) && view.Cover(c) &&
                !blocked.Contains(c) && !reserved.Contains(c)).ToHashSet();
            place = board.Closest(unit.Cell,shelter,blocked,breaches,unit.Garrisoned,Local);
        }
        if (place is Cell stop) reserved.Add(stop);
        SetStation(unit,place,true);
        if (waiting) pieces[unit.Id] = pieces[unit.Id] with { Waiting=true };
    }

    private static Piece[] Threats(BattleView view) => view.Contacts.Where(p=>p.Ready(view.Tick) &&
        (p.Kind==Kind.Nest || p.Kind.Captures())).ToArray();

    // Shared by movement and the player's route preview. No unrestricted
    // fallback through a known danger area when a reunion is blocked.
    public static Cell[]? FormationRoute(BattleView view, Piece unit, Cell goal)
    {
        var group=unit.PlatoonNumber is int n ? view.Platoons.FirstOrDefault(g=>g.Number==n) : null;
        if (group?.Order?.Sweep!=null && unit.Treating==null && !unit.Joining)
            return AssaultPath(view,unit,goal,TravelObstacles(view,unit));
        // Keep tactical spacing on open ground. Share a passage when
        // the formation cannot reach its station around the other squads.
        var occupied = TravelObstacles(view.Board,unit,view.Tick,view.Own.Concat(view.Contacts),share:false);
        if (occupied.Contains(goal)) return null;
        var threats = Threats(view);
        var defence = !unit.Joining && unit.Treating==null && unit.PatientOrder==null &&
            group?.Order?.Task==Mission.Defend ? group.Order : null;
        var contact=group?.Contact;
        bool returning=group?.Returning?.Includes(unit)==true;
        var leap=!unit.Joining && group?.Bound is { } bound && (unit.Id==group.Leader || bound.Includes(unit.Id))
            ? bound : null;
        // A moving search window can alternate the costs of two routes on
        // every step. Include the whole defensive circle and its neighbours.
        var friends = view.Own.Where(p=>p.Id!=unit.Id && p.Kind.GroundTroop() &&
            (defence==null ? p.Cell.Within(unit.Cell,7) : p.Cell.Within(defence.Goal,Platoon.Radius+3))).ToArray();
        bool Allowed(Cell c) => !threats.Any(p=>p.Stats.Reaches(p.Cell,c));
        int Cost(Cell c)
        {
            int cost = 0;
            foreach (var ally in friends)
                cost += Crowding(unit.Kind,c,ally.Kind,ally.Cell);
            // A second medic may follow a wounded colleague. Avoid a
            // turn on every step as their relative positions change.
            if (leap!=null || unit.SupportingRetreat && unit.Treating!=null) return Math.Min(cost,1);
            if (returning)
            {
                // Avoid spending the entire march circling the rear ranks.
                cost=Math.Min(cost,view.Level(unit)>=Autonomy.Support ? 2 : 1);
                if (view.Level(unit)==Autonomy.Independent && !view.Cover(c)) cost++;
            }
            return cost;
        }
        Func<Cell,bool>? limit = unit.Joining ? Allowed : null;
        if (unit.SupportingRetreat)
            limit=SafeSupportRoute(view);
        else if (!unit.Joining && unit.Kind==Kind.Medic && unit.PatientOrder==null &&
            unit.AidBase is Cell home && (unit.Treating!=null || unit.PlatoonNumber==null ||
                view.Platoons.Any(g=>g.Number==unit.PlatoonNumber && g.Leader==null)))
            limit = c=>c.Within(home,AidRadius) && Allowed(c);
        // A detour outside the defended circle would trigger reunion and
        // release the post. Use the same boundary for movement and preview.
        else if (defence!=null)
            limit = c=>c.Within(defence.Goal,Platoon.Radius);
        else if (leap!=null)
            limit=c=>BoundStep(view,leap,c) && (unit.Kind!=Kind.Officer || Allowed(c));
        else if (!unit.Joining && contact!=null && unit.Treating==null && unit.PatientOrder==null)
            limit=contact.Includes(unit) ? c=>c==goal && view.Board.Adjacent(unit.Cell,c) : contact.Clear;
        var first=Blocked(unit,view);
        Cell[]? Route(HashSet<Cell> obstacles) => view.Board.WeightedRoute(unit.Cell,goal,obstacles,view.Breaches,
            Cost,limit,enterHouse:view.StandingHouse(goal),firstStep:first);
        return Route(occupied) ?? Route(TravelObstacles(view,unit));
    }

}
