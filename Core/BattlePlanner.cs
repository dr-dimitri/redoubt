namespace Redoubt;

public static class BattlePlanner
{
    private static readonly Kind[] reinforcements =
        [Kind.Infantry, Kind.Flame, Kind.Sniper, Kind.Infantry, Kind.Flame];

    public static void Play(Battle game, Side side, Difficulty difficulty)
    {
        int interval = difficulty switch
        {
            Difficulty.Leicht => 16, Difficulty.Normal => 8, Difficulty.Schwer => 4,
            _ => throw new ArgumentOutOfRangeException(nameof(difficulty))
        };
        // A race to the trenches starts with the same clock as the player's
        // delegation. Preserve the existing cadence in the headquarters game.
        int decision = game.Map.TrenchVictory ? game.Tick : game.Tick+1;
        if (!game.Rules.Computer || game.Paused || game.Finished || decision%interval != 0)
            return;
        var view = game.Observe(side);
        if (view.Own.Any(p=>p.Kind==Kind.Officer) || view.Platoons.Length!=0)
            view = CoordinatePlatoons(game,view);
        var engaged = view.Map.TrenchVictory ? [] : TrenchOrders(game,view);
        if (!view.Map.TrenchVictory && difficulty != Difficulty.Leicht && view.Houses.Count > 0)
            foreach (var troop in view.Own.Where(p => p.Kind == Kind.Infantry && p.PlatoonNumber==null && p.Ready(view.Tick) &&
                p.Response == null && p.Assignment is not AmbushOrder && !engaged.Contains(p.Id)))
                if (UseHouse(game,view,troop))
                    engaged.Add(troop.Id);

        view = game.PlanAmbush(view,difficulty,engaged);
        game.PlanTargets(view,difficulty,false,engaged);
        foreach (var gun in view.Own.Where(p=>p.Kind.Artillery() && p.Ready(view.Tick) && !p.InTransit(view.Tick) &&
            p.NextShot<=view.Tick && view.HasAmmunition(p) && !engaged.Contains(p.Id)))
        {
            // The computer also needs an explicit order. Reassess targets
            // after reloading instead of continuing on an empty field.
            if (gun.Assignment is FireOrder)
                game.Command(side,[gun.Id],null);
            game.Order(side,[gun.Id],OrderKind.Attack);
        }
        foreach (var (id,goal) in FlightOrders(view))
            game.Command(side,[id],goal);
        int period = difficulty switch { Difficulty.Leicht => 12, Difficulty.Normal => 8, _ => 5 };
        // A queue can finish between two construction decisions. Use the
        // regular observation to restart an idle school without losing time.
        bool idle = view.Map.TrenchVictory && difficulty!=Difficulty.Leicht &&
            view.Own.Any(p=>p.Kind==Kind.Barracks && p.Ready(view.Tick) && !view.Training.ContainsKey(p.Id));
        if ((idle || decision % (period * Battle.TicksPerSecond) == 0) &&
            Purchase(view, difficulty) is { } build && Buy(game,view,build.Kind,build.Cell) is string error &&
            error != Battle.OccupiedSite)
            throw new InvalidOperationException(error);
    }

    private static string? Buy(Battle game, BattleView view, Kind kind, Cell cell)
    {
        if (!kind.Barrier()) return game.Build(view.Side,kind,cell);
        foreach (var end in Board.Cardinal(cell))
            if (Battle.SectionError(view,kind,end)==null)
                return game.OrderLine(view.Side,kind,cell,end);
        return null;
    }

    // The ordinary opponent uses the same public commands as the player.
    // Keep a mobile reserve for the existing HQ and objective planner.
    private static BattleView CoordinatePlatoons(Battle game, BattleView view)
    {
        var side = view.Side;
        foreach (var group in view.Platoons.Where(p=>p.Leader==null && p.Replacement==null))
            if (view.Pending(group.Number,Kind.Officer)==0 && view.Supply>=Kind.Officer.Info().Cost &&
                !view.Own.Any(p=>p.Kind==Kind.Officer))
                game.Reinforce(side,group.Number,true);
        if (game.Campaign?.Mission.Id==Chapter.Serre)
        {
            foreach (var group in view.Platoons.Where(p=>p.Leader!=null && p.Order==null))
                game.DirectPlatoon(side,group.Number,Mission.Capture,zone:group.Number<=3 ? group.Number-1 : 1);
            return game.Observe(side);
        }
        var officer = view.Own.FirstOrDefault(p=>p.Kind==Kind.Officer && p.Ready(view.Tick));
        if (officer==null) return game.Observe(side);
        var existing = view.Platoons.FirstOrDefault(p=>p.Number==officer.PlatoonNumber);
        if (existing==null && view.Platoons.FirstOrDefault(p=>p.Leader==null) is Platoon vacant)
        {
            game.ReplaceOfficer(side,vacant.Number,officer.Id);
            return game.Observe(side);
        }
        if (existing!=null && existing.Leader!=officer.Id) return view;
        bool Free(Piece p) => p.PlatoonNumber==null && p.Ready(view.Tick) && !p.Directed &&
            !p.CanRelease && !p.Garrisoned && p.Repairing==null && p.Response==null;
        var members = existing==null ? Array.Empty<Piece>() : view.Members(existing.Number).ToArray();
        if (members.Length<5)
        {
            var recruits = view.Own.Where(p=>Free(p) && p.Kind.Captures() && !p.Kind.SupportRole() &&
                p.Cell.Within(officer.Cell,Platoon.Radius) && !view.Map.Zones.Any(z=>z.Contains(p.Cell)))
                .OrderBy(p=>p.Cell.Distance(officer.Cell)).ThenBy(p=>p.Id).Take(2).Select(p=>p.Id).ToList();
            bool canLead = existing!=null || recruits.Count>0;
            if (view.Own.FirstOrDefault(p=>Free(p) && p.Kind==Kind.Medic) is Piece medic)
                recruits.Add(medic.Id);
            if (recruits.Count>0 && canLead &&
                game.Enlist(side,recruits.Prepend(officer.Id))==null)
                view = game.Observe(side);
        }
        var active = view.Platoons.FirstOrDefault(p=>p.Leader==officer.Id);
        if (active!=null && active.Order==null)
        {
            var zones = Enumerable.Range(0,view.Control.Length)
                .OrderBy(i=>view.Control[i]==side).ThenBy(i=>view.Map.Zones[i].Cell.Distance(officer.Cell));
            foreach (int i in zones)
                if (game.DirectPlatoon(side,active.Number,Mission.Capture,zone:i)==null)
                    break;
            view = game.Observe(side);
        }
        return view;
    }

    private static HashSet<int> TrenchOrders(Battle game, BattleView view)
    {
        var participating = new HashSet<int>();
        var contact = view.Contacts.Where(p=>p.Kind.GroundTroop() && Battle.EnemyTrench(view.Map,view.Side,p.Cell))
            .MinBy(p=>(p.Kind!=Kind.Flame,p.Cell.Distance(view.Map.Base(view.Side)),p.Id));
        if (contact==null)
        {
            var old = view.Own.Where(p=>p.Assignment is FireOrder {Mode:OrderKind.Assault}).Select(p=>p.Id).ToArray();
            if (old.Length>0) game.Command(view.Side,old,null);
            return participating;
        }
        var fresh = new List<int>();
        foreach (var unit in view.Own)
        {
            if (unit.PlatoonNumber!=null || unit.Assignment is AmbushOrder || unit.InTransit(view.Tick) ||
                !Battle.CanAssault(unit.Kind) || !unit.Ready(view.Tick) || unit.Garrisoned ||
                !unit.Kind.Artillery() && !unit.Cell.Within(contact.Cell,7))
                continue;
            if (unit.Assignment is TrenchOrder or FireOrder {Mode:OrderKind.Assault} || view.Board.Trenches.Contains(unit.Cell) &&
                Battle.EnemyTrench(view.Map,view.Side,unit.Cell))
                participating.Add(unit.Id);
            else
                fresh.Add(unit.Id);
        }
        if (fresh.Count>0)
        {
            game.Order(view.Side,fresh,OrderKind.Assault,point:contact.Cell);
            foreach (var unit in game.Observe(view.Side).Own)
                if (unit.Assignment is TrenchOrder or FireOrder {Mode:OrderKind.Assault})
                    participating.Add(unit.Id);
        }
        return participating;
    }

    private static bool UseHouse(Battle game, BattleView view, Piece troop)
    {
        // Never consult the opponent's hidden units or building orders.
        bool Engaged(Cell site) => view.Contacts.Any(p => p.Kind.GroundTroop() &&
            p.Cell.Within(site,troop.Stats.Range));
        if (troop.Garrisoned)
            return Engaged(troop.Cell);
        if (troop.Entering)
            return true;
        foreach (var (site,health) in view.Houses)
        {
            if (health <= Buildings.HouseHealth/3 || troop.Cell.Distance(site) != 1 ||
                view.Occupant(site) != null || view.Own.Any(p=>Battle.HoldsPlace(p,site)) || !Engaged(site))
                continue;
            if (game.Command(view.Side,[troop.Id],site,occupy:true) == null)
                return true;
        }
        return false;
    }

    public static IEnumerable<(int Id, Cell Goal)> Orders(BattleView view, Difficulty difficulty)
    {
        foreach (var action in new Strategy(view,difficulty,false).Plan())
            yield return (action.Id,action.Goal);
        foreach (var flight in FlightOrders(view))
            yield return flight;
    }

    private static IEnumerable<(int Id, Cell Goal)> FlightOrders(BattleView view)
    {
        Cell goal = view.Map.Base(view.Side.Other());
        if (view.Map.TrenchVictory)
        {
            int zone = Enumerable.Range(0,view.Control.Length)
                .OrderByDescending(i => view.Captures[i].Claimant == view.Side.Other())
                .ThenByDescending(i => view.Captures[i].Contested)
                .ThenByDescending(i => view.Control[i] == view.Side.Other())
                .ThenBy(i => view.Control[i] == view.Side).First();
            goal = view.Map.Zones[zone].Cell;
        }
        foreach (var plane in view.Own.Where(p => p.Kind == Kind.Biplane && p.Ready(view.Tick)))
            if (plane.Target==null && plane.Flight?.Phase==FlightPhase.Parked)
                yield return (plane.Id,goal);
    }

    public static (Kind Kind, Cell Cell)? Purchase(BattleView view, Difficulty level)
    {
        var pending = view.Training.Values.SelectMany(line => line.Batches).ToArray();
        int Count(Kind kind) => view.Own.Count(p => p.Kind == kind) +
            pending.Where(b => b.Kind==kind).Sum(b=>b.Count);
        // Support roles cannot replace the ordinary squads needed for objectives.
        int troops = view.Own.Count(p => p.Kind.GroundTroop() && !p.Kind.SupportRole()) +
            pending.Where(b=>b.Kind.GroundTroop() && !b.Kind.SupportRole()).Sum(b=>b.Count);
        var home = view.Map.Base(view.Side);
        var rival = view.Map.Base(view.Side.Other());
        bool trenches = view.Map.TrenchVictory;
        bool advanced = level == Difficulty.Schwer;
        bool danger = !trenches && view.Contacts.Any(p => p.Kind.Mobile() && p.Kind!=Kind.Medic && view.Map.Headquarters(view.Side).Within(p.Cell,8));
        bool foothold = view.Control.Contains(view.Side);
        bool trailing = trenches && (view.Control.Count(c=>c==view.Side)<2 || view.RivalScore>view.Score ||
            view.Captures.Any(c=>c.Claimant == view.Side.Other()));
        int opponent = view.Contacts.Count(p=>p.Kind.Captures());
        // Two repeatable openings. A more varied first wave takes longer
        // to train. On hard, compensate by ordering replacements earlier.
        int basic = (advanced ? 6 : 5) - (view.EarlySpecialists ? 1 : 0);
        int groupSize = advanced ? (view.EarlySpecialists ? 10 : 8) : basic+3;
        int needed = advanced ? Math.Clamp(opponent+3,trailing ? groupSize : groupSize-2,14) : groupSize;
        bool airSupport = view.Tick >= (trenches ? 480 : advanced ? 180 : 320) &&
            (!advanced || troops >= 5 && foothold);
        Kind Replacement()
        {
            if (level == Difficulty.Leicht || !trenches && !advanced)
                return reinforcements[(view.Own.Length + view.Tick / Battle.TicksPerSecond) % reinforcements.Length];
            if (Count(Kind.Infantry) == 0)
                return Kind.Infantry;
            if (trenches && (Count(Kind.Infantry)<basic || view.Supply<Kind.Sniper.Info().Cost))
                return Kind.Infantry;
            if (!trenches && !danger && Count(Kind.Flame) * 3 < troops)
                return Kind.Flame;
            if (Count(Kind.Sniper) * 3 < troops)
                return Kind.Sniper;
            return Kind.Infantry;
        }
        Kind kind;
        // A queue does not reserve funds. Avoid spending the last supplies
        // on a static structure while reinforcements are still waiting.
        if (trenches && advanced && Count(Kind.Barracks)>0 &&
            view.Training.Values.Any(line=>line.ReadyAt==null))
            return null;
        // In the race for the trenches finish the opening wave first. A
        // support purchase in its place can decide the initial scoring race.
        int supportAt = (trenches ? 90 : 40)*Battle.TicksPerSecond;
        bool support = view.Tick>=supportAt && troops>=4 && !danger &&
            Count(Kind.Barracks)>0 && pending.Length==0;
        if (support && Count(Kind.Officer)==0 && view.Platoons.Length==0 && view.Supply>=Kind.Officer.Info().Cost)
            kind = Kind.Officer;
        else if (support && Count(Kind.Officer)>0 && Count(Kind.Medic)==0 && view.Supply>=Kind.Medic.Info().Cost)
            kind = Kind.Medic;
        else if (troops < 3 || advanced && Count(Kind.Barracks) == 0 ||
            trenches && level!=Difficulty.Leicht && troops<needed)
            kind = Replacement();
        else if (trenches && advanced && trailing && view.Supply<Kind.Nest.Info().Cost+Kind.Infantry.Info().Cost)
            return null;
        else if (Count(Kind.Nest) == 0 && (danger || foothold || !trenches && !advanced || level == Difficulty.Leicht))
            kind = Kind.Nest;
        else if (advanced && troops < 5)
            kind = Replacement();
        else if (advanced && foothold && Count(Kind.Barracks) == 1 && troops >= (trenches ? 5 : 8) &&
            view.Supply >= Kind.Barracks.Info().Cost && !danger)
            kind = Kind.Barracks;
        else if (airSupport && Count(Kind.Airfield)==0)
            kind = Kind.Airfield;
        else if (airSupport && Count(Kind.Biplane)==0 &&
            view.Own.Any(p=>p.Kind==Kind.Airfield && p.Ready(view.Tick) && view.InTerritory(p.Cell)))
            kind = Kind.Biplane;
        else if (troops < (advanced ? 7 : 5))
            kind = Replacement();
        else if (level != Difficulty.Leicht && Count(Kind.Pioneer) == 0 && view.Tick < 300)
            kind = Kind.Pioneer;
        else if (advanced && !trenches && Count(Kind.Wire) == 0)
            kind = Kind.Wire;
        else if (level != Difficulty.Leicht && Count(Kind.Nest) > 0 && Count(Kind.Sandbags) == 0)
            kind = Kind.Sandbags;
        else if (Count(Kind.Field) == 0)
            kind = Kind.Field;
        else if (level != Difficulty.Leicht && Count(Kind.Balloon) == 0 && view.Tick < 600)
            kind = Kind.Balloon;
        else if (level == Difficulty.Schwer && Count(Kind.Heavy) == 0 && view.Supply >= Kind.Heavy.Info().Cost)
            kind = Kind.Heavy;
        else if (!view.Own.Any(p => p.Kind == Kind.Airfield && view.InTerritory(p.Cell)))
            kind = Kind.Airfield;
        else if (Count(Kind.Biplane) == 0 && view.Own.Any(p => p.Kind == Kind.Airfield &&
            view.InTerritory(p.Cell) && p.Ready(view.Tick)))
            kind = Kind.Biplane;
        else if (Count(Kind.Light) == 0)
            kind = Kind.Light;
        else if (troops < 12)
            kind = Replacement();
        else
            return null;

        if (kind.Artillery())
        {
            var factory = view.Own.FirstOrDefault(p=>p.Kind==Kind.Factory);
            if (factory!=null)
                return factory.Ready(view.Tick) ? (kind,factory.Cell) : null;
            kind = Kind.Factory;
        }
        if (kind.Barrier() && view.Lines.Count>0) return null;
        if (kind.Trained())
        {
            var post = view.Own.Where(p=>p.Kind==Kind.Barracks && p.Ready(view.Tick))
                .MinBy(p=> (view.Training.GetValueOrDefault(p.Id)?.Count ?? 0,
                    p.Cell.Distance(danger ? home : rival), p.Id));
            if (post != null)
                return (kind,post.Cell);
            if (Count(Kind.Barracks)>0)
                return null;
            kind = Kind.Barracks;
        }
        if (view.Supply < kind.Info().Cost)
            return null;
        var front = view.Map.Zones.Where((_,i) => view.Control[i] == view.Side)
            .MinBy(z => z.Cell.Distance(rival));
        Cell focus = kind switch
        {
            Kind.Barracks when Count(Kind.Barracks)>0 && front!=null => front.Cell,
            Kind.Airfield or Kind.Barracks or Kind.Factory => home,
            Kind.Sandbags => view.Own.First(p => p.Kind == Kind.Nest).Cell,
            Kind.Nest when advanced && danger => home with { X = home.X + Math.Sign(rival.X-home.X) * 2 },
            Kind.Nest when advanced && front!=null => front.Cell,
            _ when trenches && front!=null => front.Cell,
            _ => rival
        };
        var cells = from cell in view.Map.Board.Cells()
                    where view.CanPlace(kind, cell)
                    where !kind.Barrier() || Board.Cardinal(cell).Any(c=>Battle.SectionError(view,kind,c)==null)
                    where kind.Mobile() || !view.Map.Zones.Any(z=>z.Contains(cell))
                    where kind != Kind.Barracks || Board.Cardinal(cell).Count(c => view.Board.Open(c) &&
                        !view.Own.Any(p=>p.Occupies(c) && !p.Kind.Mobile())) >= 2
                    orderby cell.Distance(focus), cell.Distance(home)
                    select cell;
        foreach (var cell in cells)
            if (Battle.PlacementError(view, kind, cell) == null)
                return (kind, cell);
        return null;
    }
}
