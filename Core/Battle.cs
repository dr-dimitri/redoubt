namespace Redoubt;

public sealed record BattleRules(bool Computer, bool SwitchSides, bool UnlimitedSupply, bool Score)
{
    public static readonly BattleRules Regular = new(true,false,false,true);
    public static readonly BattleRules FreePractice = new(false,true,true,false);
}

public sealed partial class Battle
{
    public const int TicksPerSecond = 4;
    public const int BaseRadius = 5;
    internal const string OccupiedSite = "Feld belegt";
    public const int OutpostRadius = 3;
    public const int PioneerRadius = 3;
    public const int ZoneRadius = 3;
    public const int StartingSupply = 340;
    public const int BaseIncome = 5;
    public const int ZoneIncome = 3;
    private readonly Dictionary<int, Piece> pieces = [];
    private readonly int[] supply = [StartingSupply, StartingSupply];
    private readonly List<Impact> impacts = [];
    private readonly bool earlySpecialists;
    private readonly Side?[] control;
    private readonly HashSet<Cell> breaches = [];
    private Board board;
    private readonly Dictionary<Cell, int> houses = [];
    private readonly Dictionary<Cell, Wreck> wrecks = [];
    private int nextId;

    public Scenario Map { get; }
    public int Seed { get; }
    public BattleRules Rules { get; }
    public int Tick { get; private set; }
    public bool Paused
    {
        get;
        set
        {
            if (value!=field) evaluatorRevision++;
            field=value;
        }
    }
    public bool Finished { get; private set; }
    private Side? winner;

    public Battle(Scenario map, int seed = 1916, bool practice = false)
        : this(map,seed,practice,map.Starts.Where(s=>!practice || s.Kind==Kind.HQ))
    {
        if (practice)
            DeployPlatoons();
    }

    internal Battle(Scenario map, int seed, bool practice, IEnumerable<Deployment> starts)
        : this(map,seed,practice ? BattleRules.FreePractice : BattleRules.Regular,starts) { }

    internal Battle(Scenario map, int seed, BattleRules rules, IEnumerable<Deployment> starts)
    {
        if (rules.Computer && rules.SwitchSides)
            throw new ArgumentException("Mit Computergegner ist kein Seitenwechsel möglich.");
        // A stable opening for both sides in a replay. Varying the plan
        // must never consume randomness from combat or terrain.
        Seed = seed;
        earlySpecialists = (seed & 1)==0;
        incidents = new Random(seed);
        medicalRoll = new Random(seed ^ 0x741d);
        coverRoll = new Random(seed ^ 0xC0DE);
        bayonetRoll = new Random(seed ^ 0x4B19);
        ambushRoll = new Random(seed ^ 0x26B3);
        visualRoll = new Random(seed ^ 0x5E71);
        grenadeRoll = new Random(seed ^ 0x37A1);
        lineRoll = new Random(seed ^ 0x41F3);
        scatter = new Random(seed ^ 0x564f);
        Map = map;
        Rules = rules;
        board = map.Board;
        foreach (var cell in map.Board.Cells())
            if (map.Terrain(cell) == '#')
                houses[cell] = Buildings.InitialHealth(cell);
            else if (map.Terrain(cell) == 'r')
                houses[cell] = 0;
        control = new Side?[map.Zones.Count];
        captures = new CaptureState[map.Zones.Count];
        points = [new int[map.Zones.Count],new int[map.Zones.Count]];
        foreach (var start in starts)
            Add(start.Side, start.Kind, start.Cell, 0);
        UpdateControl();
    }

    internal void Add(Side side, Kind kind, Cell cell, int readyAt, int? health = null)
    {
        pieces.Add(nextId, new Piece(nextId, side, kind, cell, health ?? kind.Info().Health, readyAt)
        {
            Stats = Map.Info(kind),
            Grade = kind == Kind.Officer ? new Random(unchecked(Seed + nextId * 7919)).Next(3) : 0,
            Opposite = kind==Kind.Factory ? Footprint.Site(kind,cell).Opposite :
                kind==Kind.HQ && Map.Headquarters(side).Opposite!=cell
                ? Map.Headquarters(side).Opposite : null,
            Rally = kind == Kind.Barracks ? Map.DefaultRally(side,cell) : null,
            Flight = kind == Kind.Biplane ? Flight.Parked(Map.Board, cell) : null
        });
        nextId++;
    }

    private int Income(Side side) => BaseIncome + ZoneIncome * control.Count(owner => owner == side);

    // The trajectory audit consumes only this side's units and public totals
    // immediately after a step. Avoid constructing contacts and visual effects.
    internal (int Supply,int Score,int RivalScore,IEnumerable<Piece> Own) OwnState(Side side) =>
        (supply[(int)side], Map.TrenchVictory ? points[(int)side].Sum() : 0,
            Map.TrenchVictory ? points[(int)side.Other()].Sum() : 0, pieces.Values.Where(p=>p.Side==side));

    private bool SeenByOpponent(Piece target, Piece[] observers)
    {
        foreach (var observer in observers)
            if (observer.Side != target.Side && Spots(observer,target)) return true;
        return false;
    }

    public BattleView Observe(Side side)
    {
        using var timing = SimulationProfile.Current?.Views.Measure();
        Piece[] own = pieces.Values.Where(p => p.Side == side).ToArray();
        bool Visible(Cell c) => own.Any(p => p.Sees(c, Tick));
        var contacts = pieces.Values.Where(p => p.Side != side && (p.Kind == Kind.HQ || SeenByOpponent(p,own)))
            .Select(p => p with {
                RollFrom = p.RollFrom is Cell gate && Footprint.Site(Kind.Factory,gate).Cells().Any(Visible) ? gate : null,
                Target = null, Assignment = null, Automatic = null, Response = null, LastAim = null, Entering = false,
                WindowOrder = false, MoveAt = 0, FireAt = 0, GrenadeAt = 0, Preference = Posture.Auto,
                ManualBayonet = false, ContactBayonet = p.BayonetActive(board,breaches),
                PlatoonNumber = null, Station = null, Joining = false, Waiting = false, WaitFor = null,
                HoldingCover = false, DefenceHouse = false, FightingOnMarch = false,
                PatientOrder = null, Treating = null, AidBase = null, Passage = null,
                Flight = p.Flight?.Contact(), RepairOrder = null, Repairing = null, Rally = null,
                WarningUntil = 0, Override = null, Duty = null, Halted = false }).ToArray();
        bool OriginVisible(Cell from, Kind kind) => kind.GroundTroop()
            ? own.Any(p=>p.Cell==from && p.Kind==kind) || contacts.Any(p=>p.Cell==from && p.Kind==kind)
            : Visible(from);
        var effects = impacts.Where(e => e.Loss == side || Visible(e.At))
            .Select(e => OriginVisible(e.From,e.Kind) ? e : e with { From = e.At }).ToArray();
        string result = !Finished ? "" : winner == null ? "Unentschieden" : winner == side ? "Sieg" : "Niederlage";
        return new BattleView(Map, side, Tick, supply[(int)side], Income(side), own, contacts,
            [.. control], effects, new HashSet<Cell>(breaches), Finished, result)
        {
            Platoons = [..platoons[(int)side].Values.OrderBy(g=>g.Number)],
            Succession = succession[(int)side],
            DefaultAutonomy = defaults[(int)side],
            EarlySpecialists = earlySpecialists,
            Captures = [.. captures], Front = front,
            Points = Map.TrenchVictory ? [.. points[(int)side]] : [],
            RivalPoints = Map.TrenchVictory ? [.. points[(int)side.Other()]] : [],
            BunkerHits = new Dictionary<Cell,int>(bunkerHits),
            Board = board, UnlimitedSupply = Rules.UnlimitedSupply,
            Ammunition = ammunition[(int)side],
            Incoming = [..incoming],
            Throws = throws.Where(t=>OriginVisible(t.From,Kind.Infantry)).ToArray(),
            Explosions = explosions.Where(e => Visible(e.At) ||
                own.Any(p=>p.Cell.Within(e.At,e.Width))).ToArray(),
            Lines = [..lines[(int)side]],
            Training = training.Where(t=>pieces[t.Key].Side==side).ToDictionary(),
            Houses = new Dictionary<Cell, int>(houses),
            Wrecks = wrecks.Where(pair => pair.Value.Kind == Kind.HQ ||
                pair.Value.Side == side || Visible(pair.Key) || pair.Value.Kind==Kind.Factory &&
                Footprint.Site(Kind.Factory,pair.Key).Cells().Any(Visible)).ToDictionary()
        };
    }

    public static string? PlacementError(BattleView view, Kind kind, Cell cell)
    {
        if (!kind.Trained() && !Roster.Menu.Contains(kind))
            return "Nicht baubar";
        if (view.Finished)
            return "Partie beendet";
        if (kind.Trained() || kind.Artillery())
            return view.CanPlace(kind,cell) ? null : kind.Artillery()
                ? "Fertige eigene Waffenfabrik wählen" : "Fertige eigene Kaserne wählen";
        if (kind == Kind.Biplane)
        {
            if (!view.Own.Any(p => p.Kind == Kind.Airfield && p.Cell == cell && p.Ready(view.Tick)))
                return "Fertigen eigenen Flugplatz wählen";
            if (view.Aircraft(cell)!=null)
                return "Diesem Flugplatz ist bereits ein Doppeldecker zugeordnet";
        }
        if (!kind.Barrier() && !view.UnlimitedSupply && view.Supply < kind.Info().Cost)
            return "Zu wenig Nachschub";
        if (kind == Kind.Biplane)
            return null;
        var site = Footprint.Site(kind,cell);
        foreach (var c in site.Cells())
        {
            if (!view.Board.Open(c))
                return "Kein freier Baugrund";
            if (!view.CanPlace(kind, c))
                return "Außerhalb des eigenen Baubereichs";
            if (view.Map.RoughGround.Contains(c))
                return "Für Bauten ebenes Gelände wählen";
            if (view.Map.Zones.Any(z => z.Cell == c))
                return "Zonenmitte freihalten";
            if (view.Own.Concat(view.Contacts).Any(p => p.BlocksSite(c) && p.Kind != Kind.Biplane))
                return OccupiedSite;
        }
        if (kind==Kind.Factory && !Exits(site).Any(c=>GunGround(view.Board,view.Map,c) &&
            !view.Own.Concat(view.Contacts).Any(p=>!p.Kind.Mobile() && p.Occupies(c))))
            return "Ausfahrt vor dem Werkstor freihalten";
        return null;
    }

    public static Cell? AirfieldNearHQ(BattleView view)
    {
        var area = view.Map.Headquarters(view.Side);
        var home = area.Anchor;
        // Leave room between the suggestion and the HQ model and label.
        var anchor = home with { X = home.X + 2 * Math.Sign(view.Map.Base(view.Side.Other()).X - home.X) };
        Cell? best = null;
        int distance = int.MaxValue;
        for (int y = area.Top - BaseRadius; y <= area.Bottom + BaseRadius; y++)
        for (int x = area.Left - BaseRadius; x <= area.Right + BaseRadius; x++)
        {
            var site = new Cell(x,y);
            if (!area.Within(site, BaseRadius) || site.Distance(anchor)>=distance ||
                PlacementError(view, Kind.Airfield, site) != null)
                continue;
            // Keep the hangar clear of the raised banks if a second site
            // is available. This is a preference, not a building restriction.
            int score = site.Distance(anchor);
            if (Board.Cardinal(site).Any(view.Board.Trenches.Contains))
                score += 2;
            if (score>=distance)
                continue;
            best = site;
            distance = score;
        }
        return best;
    }

    public string? Build(Side side, Kind kind, Cell cell)
    {
        if (Paused)
            return "Partie pausiert";
        var error = PlacementError(Observe(side), kind, cell);
        if (error != null)
            return error;
        if (kind.Barrier())
            return "Anfang und Ende der Baulinie wählen";
        if (kind.Trained() || kind.Artillery())
        {
            var post = pieces.Values.Single(p => p.Side==side && p.Kind==(kind.Artillery() ? Kind.Factory : Kind.Barracks)
                && p.Occupies(cell));
            return Train(side,post.Id,kind);
        }
        return Place(side,kind,cell) ? null : OccupiedSite;
    }

    private Cell? WreckAnchor(Cell cell)
    {
        if (wrecks.ContainsKey(cell)) return cell;
        foreach (var (anchor,site) in wrecks)
            if (site.Kind==Kind.Factory && Footprint.Site(site.Kind,anchor).Contains(cell))
                return anchor;
        return null;
    }

    private bool Place(Side side, Kind kind, Cell cell)
    {
        if (kind!=Kind.Biplane)
        {
            // Hidden occupants must not leak into previews or cost supply.
            var site = Footprint.Site(kind,cell);
            if (site.Cells().Any(c=>pieces.Values.Any(p=>p.BlocksSite(c) && p.Kind!=Kind.Biplane)))
                return false;
            foreach (var c in site.Cells())
            {
                if (WreckAnchor(c) is Cell wreck) wrecks.Remove(wreck);
                houses.Remove(c);
            }
        }
        if (!Rules.UnlimitedSupply)
            supply[(int)side] -= kind.Info().Cost;
        Add(side, kind, cell, Tick + kind.Info().BuildTicks);
        return true;
    }

    public string? Dismantle(Side side, int id)
    {
        if (Paused || Finished || !pieces.TryGetValue(id, out var piece) || piece.Side != side ||
            piece.Kind == Kind.HQ || (piece.Ready(Tick) && piece.Kind.Mobile() && (!piece.Kind.Artillery() || piece.InTransit(Tick))))
            return "Kein eigener Bau ausgewählt";
        if (piece.Kind==Kind.Airfield && pieces.Values.FirstOrDefault(p=>
            p.Side==side && p.Flight?.Field==piece.Cell) is Piece plane)
            pieces.Remove(plane.Id);
        RemoveTraining(piece);
        pieces.Remove(id);
        if (!Rules.UnlimitedSupply && !piece.Ready(Tick))
            supply[(int)side] = Math.Min(9999, supply[(int)side] + piece.Stats.Cost / 2);
        return null;
    }

    public string? SetPosture(Side side, IEnumerable<int> ids, Posture preference)
    {
        if (Paused || Finished)
            return "Partie angehalten";
        if (preference is not (Posture.Auto or Posture.Kneel or Posture.Prone))
            return "Unbekannte Haltung";
        var group = ids.Distinct().Select(id => pieces.GetValueOrDefault(id)).ToArray();
        if (group.Any(p => p == null || p.Side != side || !p.Ready(Tick)))
            return "Einheit nicht verfügbar";
        if (!group.Any(p => p!.Kind.GroundTroop()))
            return "Zuerst einen Bodentrupp wählen";
        foreach (var member in group)
            if (member!.Kind.GroundTroop())
                pieces[member.Id] = member with
                {
                    Preference = preference, Automatic = null,
                    Target = member.Automatic == null ? member.Target : null
                };
        return null;
    }

    public string? Command(Side side, IEnumerable<int> ids, Cell? target, bool occupy = false) =>
        ApplyCommand(side, ids, target, occupy, halt: target == null, direct:true);

    // Clearing an old order during a transition is distinct from a player's Halt.
    private string? ApplyCommand(Side side, IEnumerable<int> ids, Cell? target, bool occupy = false,
        bool halt = false, bool direct = false)
    {
        if (Paused || Finished)
            return "Partie angehalten";
        var group = ids.Distinct().ToArray();
        if (group.Length == 0)
            return "Zuerst eine Einheit wählen";
        if (target is Cell at && group.Length==1 && pieces.TryGetValue(group[0],out var medic) &&
            medic.Side==side && medic.Kind==Kind.Medic &&
            pieces.Values.FirstOrDefault(p=>p.Cell==at && p.PatientOf(medic,Tick)) is Piece patient)
            return Treat(medic,patient);
        if (occupy && target is Cell siteToEnter)
            return EnterHouse(side, group, siteToEnter);
        if (target is Cell building && houses.GetValueOrDefault(building) > 0 &&
            pieces.Values.Any(p => p.Garrisoned && p.Cell == building && p.Side == side))
            return "Eigener Trupp im Gebäude";
        var repair = pieces.Values.FirstOrDefault(p => p.Side == side && p.Cell == target && p.Damaged(Tick));
        bool repairGroup = repair != null && group.Any(id => pieces.GetValueOrDefault(id)?.Kind == Kind.Pioneer);
        bool balloon = target is Cell site && pieces.Values.Any(p => p.Cell == site &&
            p.Side != side && p.Kind == Kind.Balloon) && pieces.Values.Any(p => p.Side == side && p.Sees(site, Tick));
        // Only units that will receive the order need a route to its target.
        bool Participates(Piece unit) => (!balloon || unit.Kind.CanEngageAir()) &&
            (!repairGroup || unit.Kind == Kind.Pioneer);
        HashSet<Cell>? fixedSites = null;
        Dictionary<int,Cell>? waiting = null;
        foreach (int id in group)
        {
            if (!pieces.TryGetValue(id, out var piece) || piece.Side != side || !piece.Ready(Tick))
                return "Einheit nicht verfügbar";
            if (target is not Cell goal || !Participates(piece))
                continue;
            if (!Map.Board.Contains(goal))
                return "Außerhalb der Karte";
            if (Map.TrenchVictory && Map.Headquarters(side.Other()).Contains(goal))
                return ProtectedHeadquarters;
            if (piece.Kind==Kind.Heavy && Map.Headquarters(side.Other()).Contains(goal))
                return "Schwere Artillerie kann das gegnerische HQ nicht direkt anvisieren";
            if (!piece.Kind.Mobile() || piece.Kind.Artillery())
            {
                if (piece.Stats.Power == 0 || !piece.Stats.Reaches(piece.Cell,goal))
                    return piece.Kind.Artillery() ? $"Ziel muss {piece.Stats.MinimumRange} bis {piece.Stats.Range} Felder entfernt sein" :
                        "Ziel außerhalb der Reichweite";
                if (houses.GetValueOrDefault(goal)>0 || piece.Kind.Artillery())
                    continue;
                if (!Observe(side).Contacts.Any(c => c.Occupies(goal)))
                    return "Sichtbares gegnerisches Ziel wählen";
            }
            else if (piece.Kind.GroundTroop())
            {
                if (direct && !repairGroup && !balloon && board.Open(goal) && pieces.Values.Any(p=>p.Side==side &&
                    !group.Contains(p.Id) && HoldsPlace(p,goal)) && !Observe(side).Contacts.Any(p=>p.Occupies(goal)))
                {
                    waiting ??= [];
                    var path=WaitingRoute(Observe(side),piece,goal,waiting.Values.ToHashSet());
                    if (path==null) return "Kein freier Warteplatz";
                    waiting[id]=path.Length==0 ? piece.Cell : path[^1];
                    continue;
                }
                fixedSites ??= FixedSites(Map,side,pieces.Values.Where(p=>p.Side==side));
                int reach = houses.GetValueOrDefault(goal) > 0 ? piece.Stats.Range : repairGroup ? PioneerRadius : 0;
                if (board.Route(piece.Cell,goal,fixedSites,breaches,reach,leaveHouse:piece.Garrisoned) != null)
                    continue;
                // A visible target already in range needs no movement, even from a closed-in house.
                if (!piece.Stats.Reaches(piece.Cell,goal) || !Observe(side).Contacts.Any(c=>c.Occupies(goal)))
                    return "Ziel unerreichbar";
            }
        }
        if (balloon && !group.Any(id => pieces[id].Kind.CanEngageAir()))
            return "Für Ballone Infanterie, MG-Nest oder Doppeldecker wählen";
        if (!balloon && !repairGroup && target is Cell land && group.Any(id=>pieces[id].Kind.Artillery()))
            AssignFire(group.Select(id=>pieces[id]),OrderKind.Barrage,[land]);
        foreach (int id in group)
        {
            var unit = pieces[id];
            if (target!=null && unit.Kind.Artillery())
                continue;
            if (!Participates(unit))
                continue;
            if (unit.PlatoonNumber is int n)
            {
                var groups=platoons[(int)side];
                groups[n]=LeaveDetail(groups[n],id);
            }
            bool recall = unit.Flight != null && pieces.Values.Any(p =>
                p.Side == side && p.Kind == Kind.Airfield && p.Cell == target && p.Ready(Tick));
            pieces[id] = unit with
            {
                Station = null, Joining = false, Waiting = false, WaitFor = null, HoldingCover = false, FightingOnMarch = false,
                Treating = null, PatientOrder = null, AidBase = null,
                Response = null, Duty = null, Halted = halt && unit.Kind.GroundTroop(),
                Target = recall ? null : target, Automatic = null, Entering = false,
                Assignment = null,
                WindowOrder = unit.Garrisoned && target is Cell aim && unit.Cell.Within(aim, unit.Stats.Range) &&
                    houses.GetValueOrDefault(aim) == 0 && pieces.Values.Any(p => p.Occupies(aim) && p.Side != side && !p.Concealed),
                Flight = !recall && target == unit.Target ? unit.Flight : unit.Flight?.Order(),
                RepairOrder = repairGroup ? repair!.Id : null, Repairing = null
            };
            queue.Remove(id);
            if (waiting!=null && waiting.TryGetValue(id,out var place))
                pieces[id]=WaitAt(pieces[id],target!.Value,place);
        }
        return null;
    }

    public void Advance()
    {
        if (Paused || Finished)
            return;
        DelegateOrders();
        if (Paused) return;
        Tick++;
        impacts.Clear();
        ArrangeFormations();
        PrepareAid();
        SpreadMarches();
        UpdateWaitingPlaces();
        Move();
        Heal();
        LeaveShelters();
        Repair();
        ResolveCombat();
        if (impacts.Any(i=>i.Destroyed && i.Kind.Artillery()))
            LeaveShelters();
        UpdateHaze();
        React();
        UpdateControl();
        UpdateCampaign();
        if (!Finished)
            UpdateAssignments();
        if (Tick % TicksPerSecond == 0 && !Finished && !Rules.UnlimitedSupply)
        {
            foreach (var side in Enum.GetValues<Side>())
                supply[(int)side] = Math.Min(9999, supply[(int)side] + Income(side));
            if (Tick % DeliveryTicks == 0)
                DeliverAmmunition();
        }
        if (!Finished)
        {
            UpdateLines();
            UpdateTraining();
            UpdateSuccession();
            UpdatePostings();
        }
    }

    private void Move()
    {
        ContinuePassages();
        BattleView? blue=null, gold=null;
        BattleView View(Side side) => side==Side.Blue ? blue ??= Observe(side) : gold ??= Observe(side);
        var occupied = pieces.Values.Where(p => p.Kind != Kind.Biplane).OccupiedCells();
        var hidden = pieces.Values.Where(p=>p.Concealed).ToArray();
        var plans = new List<MovePlan>();
        // Decide who is staying on the same snapshot for the entire column.
        // A shot during a step is not sufficient to predict a stop.
        foreach (var unit in pieces.Values)
        {
            bool fighting = unit.Kind.GroundTroop() && unit.MoveAt<=Tick && unit.Response==null &&
                !unit.WindowOrder && (unit.Target ?? unit.Station) is Cell next && next!=unit.Cell && FightOnMarch(unit);
            if (unit.FightingOnMarch!=fighting)
                pieces[unit.Id]=unit with { FightingOnMarch=fighting };
        }
        foreach (int id in pieces.Keys.ToArray())
        {
            var piece = pieces[id];
            if (!piece.Kind.Mobile() || !piece.Ready(Tick) || piece.MoveAt > Tick || piece.FightingOnMarch)
                continue;
            if (piece.Kind.Artillery())
            {
                PlanGun(piece,occupied,plans);
                continue;
            }
            if (piece.Flight != null)
            {
                Fly(piece);
                continue;
            }
            if (piece.Response is { } response)
            {
                PlanCover(piece,response,occupied,plans);
                continue;
            }
            if (piece.Target is not Cell goal)
            {
                if (piece.Station is Cell station && station!=piece.Cell &&
                    (Available(piece) || piece.PatientOrder!=null || piece.Treating!=null && piece.Withdrawing))
                {
                    var view = View(piece.Side);
                    if (FormationRoute(view,piece,station) is {Length:>0} march)
                        plans.Add(new(piece,march,march[0]==station && view.StandingHouse(station)));
                    else
                        pieces[id]=piece with { Waiting=true };
                }
                continue;
            }
            if (piece.Assignment?.Kind==OrderKind.Retreat && incoming.Count!=0 &&
                LeaveImpact(piece,goal,occupied) is Cell escape)
            {
                plans.Add(new(piece,[escape]));
                continue;
            }
            // An in-range attack from cover must never become a move order
            // when the opponent leaves the cell or is removed.
            if (piece.WindowOrder)
            {
                if (!pieces.Values.Any(p => p.Side != piece.Side && p.Occupies(goal) && !p.Concealed))
                    pieces[id] = piece with { Target = null, WindowOrder = false };
                continue;
            }
            if (piece.RepairOrder is int order)
            {
                if (!pieces.TryGetValue(order, out var site) || !site.Damaged(Tick))
                {
                    pieces[piece.Id] = piece with { Target = null, RepairOrder = null, Repairing = null };
                    continue;
                }
                if (piece.Cell.Within(goal, PioneerRadius))
                    continue;
            }
            bool houseGoal = houses.GetValueOrDefault(goal) > 0;
            var occupant = occupied.Contains(goal) ? pieces.Values.FirstOrDefault(p=>p.Id!=id &&
                p.Kind!=Kind.Biplane && p.Occupies(goal) && (p.Side==piece.Side || !p.Concealed)) : null;
            if (piece.Entering && !houseGoal || (piece.Entering || piece.Assignment is AmbushOrder) &&
                occupant!=null && (occupant.Side==piece.Side ? !Leaving(occupant) : Spots(piece,occupant)))
            {
                // A race for the site may be lost after the order was accepted.
                pieces[piece.Id] = piece with { Target = null, Entering = false,
                    Assignment = piece.Assignment is AmbushOrder ? new Assignment(OrderKind.Hold) : piece.Assignment };
                continue;
            }
            if (piece.Assignment is TrenchOrder assault)
            {
                if (goal==piece.Cell)
                {
                    pieces[id] = piece with { Target = null, Assignment = null };
                    continue;
                }
                if (occupant!=null && occupant.Side==piece.Side && occupant.Kind.GroundTroop() && !Leaving(occupant))
                {
                    bool inside = assault.Section.Contains(piece.Cell);
                    var nextGoal = inside ? null : AssaultPlace(piece,assault.Section,FixedSites(View(piece.Side)));
                    // A passing squad can displace a guard onto the last
                    // reserved slot. Let the column make room before giving up.
                    if (inside || nextGoal!=null || !CanYield(board,piece,occupant,Tick))
                    {
                        pieces[id] = piece with { Target = nextGoal, Assignment = nextGoal==null ? null : assault };
                        continue;
                    }
                }
            }
            var opponent = occupant?.Side==piece.Side ? null : occupant;
            bool enemyHQ = opponent?.Kind==Kind.HQ;
            bool enemyGoal = piece.Assignment?.Kind==OrderKind.Attack || opponent!=null;
            bool close = opponent!=null && ApproachForMelee(piece,opponent);
            if (goal == piece.Cell || piece.Assignment is not MarchOrder and not AmbushOrder && piece.Assignment?.Kind != OrderKind.Retreat &&
                occupied.Contains(goal) && !enemyGoal && piece.Cell.Within(goal, 1) && piece.WaitFor==null &&
                !(occupant!=null && CanPass(board,piece,occupant,Tick,share:false)))
            {
                pieces[piece.Id] = piece with { Target = null };
                continue;
            }
            if (!piece.Entering && (close ? board.Adjacent(piece.Cell,goal) :
                enemyHQ ? Map.Headquarters(piece.Side.Other()).Within(piece.Cell,piece.Stats.Range) :
                (enemyGoal || houseGoal) && piece.Cell.Within(goal, piece.Stats.Range)))
                continue;
            int reach = (enemyHQ || houseGoal) && !piece.Entering ? piece.Stats.Range : piece.RepairOrder != null ? PioneerRadius : 0;
            var limit = piece.Automatic?.RouteLimit(View(piece.Side),piece);
            // A route must not bend around an unseen ambush. The actual
            // step below still checks physical occupancy and blocked corners.
            var known=TravelObstacles(board,piece,Tick,pieces.Values);
            // Try another approach before giving up a reserved trench seat.
            if (piece.Assignment is RetreatToPost && queue.TryGetValue(id,out var delay) &&
                Tick-delay.Since>=TicksPerSecond && delay.Next!=goal)
                known.Add(delay.Next);
            var corners=hidden.Length==0 ? occupied : new HashSet<Cell>(occupied);
            foreach (var guard in hidden)
                if (guard.Side!=piece.Side) corners.Remove(guard.Cell);
            var path = piece.Assignment is RetreatToPost
                ? RetreatPath(View(piece.Side),piece,goal,known)
                : piece.Assignment is TrenchOrder
                ? AssaultPath(View(piece.Side),piece,goal,known)
                : board.Route(piece.Cell,goal,known,breaches,reach,piece.Garrisoned,piece.Entering,limit,corners);
            // Still approach an enemy blocking the only pass.
            if (path==null && piece.WaitFor==null && piece.Assignment is not RetreatToPost)
                path=board.Route(piece.Cell,goal,null,breaches,reach,piece.Garrisoned,piece.Entering,limit);
            if (path is {Length:>0})
                plans.Add(new(piece,path,piece.Entering && path[0]==goal));
        }
        MoveColumn(plans,occupied);
    }

    // A detour into shelter can also reach the current patrol waypoint.
    private void StepTroop(Piece piece, Cell next, HashSet<Cell>? occupied, bool entered)
    {
        occupied?.Remove(piece.Cell);
        occupied?.Add(next);
        bool arrived = piece.Target==next;
        var moved = piece with
        {
            Cell = next, MoveAt = Tick + Map.TravelTicks(piece.Cell,next), Repairing = null,
            Waiting = false, HoldingCover = false,
            Garrisoned = entered, WindowOrder = false,
            // Seeking cover (D or a reaction) is temporary like a defensive
            // post. Only a specific doorway order or ambush binds a member.
            DefenceHouse = entered && piece.PlatoonNumber!=null &&
                (!piece.Entering || piece.Assignment?.Kind==OrderKind.Cover),
            Entering = piece.Entering && !(entered && arrived),
            Target = arrived && (entered || piece.Automatic != null || piece.Assignment is AmbushOrder) ? null : piece.Target
        };
        if (arrived && piece.WaitFor!=null)
            moved = moved with { Target=null, Waiting=true };
        else if (piece.Assignment is TrenchOrder assault)
            moved = moved with { Assignment=assault with { Previous=piece.Cell } };
        else if (arrived && piece.Assignment is MarchOrder march)
            moved = march.Second is Cell turn
                ? moved with { Target = next == march.First ? turn : march.First }
                : moved with { Target = null, Assignment = null };
        pieces[piece.Id] = moved;
        // A simultaneous race also ends for a rival that sees the winner.
        if (entered)
            foreach (var other in pieces.Values.Where(p => p.Target==next && p.Assignment?.Kind!=OrderKind.Barrage &&
                (p.Side==piece.Side || p.Entering && Spots(p,moved))).ToArray())
                pieces[other.Id] = other with { Target=null, Entering=false,
                    Assignment=other.Assignment is AmbushOrder ? new Assignment(OrderKind.Hold) :
                        other.Assignment is RetreatToPost or { Kind:OrderKind.Cover } ? other.Assignment : null };
    }

    public const int RepairPerTick = 2;

    private void Repair()
    {
        // Explicit orders get priority. Multiple crews cannot multiply the rate on one site.
        var claimed = new HashSet<int>();
        foreach (var crew in pieces.Values.Where(p => p.PioneerActive(Tick) && p.Response==null)
                     .OrderBy(p => p.RepairOrder == null).ThenBy(p => p.Id).ToArray())
        {
            // A pioneer can work at a quiet post. Movement and defence of
            // the post take precedence unless the player ordered the repair.
            if (crew.RepairOrder == null && (Level(crew) < Autonomy.Support || crew.Halted ||
                crew.Automatic is { Bunker:not null } or { Prone:true } ||
                crew.Joining || crew.Station is Cell post && post!=crew.Cell ||
                (crew.Station!=null || crew.Assignment?.Kind==OrderKind.Hold) &&
                pieces.Values.Any(p=>CanEngage(crew,p))))
            {
                if (crew.Repairing != null)
                    pieces[crew.Id] = crew with { Repairing = null };
                continue;
            }
            var site = pieces.Values.Where(p => p.Side == crew.Side && p.Damaged(Tick) &&
                    p.Cell.Within(crew.Cell, PioneerRadius) && !claimed.Contains(p.Id) &&
                    (crew.RepairOrder == null ? crew.Target == null : p.Id == crew.RepairOrder))
                .MinBy(p => ((float)p.Health / p.Stats.Health, p.Id));
            if (site == null)
            {
                if (crew.Repairing != null)
                    pieces[crew.Id] = crew with { Repairing = null };
                continue;
            }
            claimed.Add(site.Id);
            int hp = Math.Min(site.Stats.Health, site.Health + RepairPerTick);
            pieces[site.Id] = site with { Health = hp };
            pieces[crew.Id] = hp == site.Stats.Health
                ? crew with { Target = null, RepairOrder = null, Repairing = null }
                : crew with { Repairing = site.Id };
        }
    }

    private bool CanEngage(Piece actor, Piece other) =>
        other.Side != actor.Side && !other.Concealed && !Ignored(other) && !(other.Kind==Kind.HQ && (Map.TrenchVictory || actor.Kind==Kind.Heavy)) &&
        !other.Underground(Tick) && actor.Stats.Reaches(actor.Cell,other.AimFrom(actor)) && ClearSight(actor,other) &&
        other.Flight?.OnGround != true && (!other.Kind.Airborne() || actor.Kind.CanEngageAir() &&
            (other.Kind == Kind.Balloon || other.Ready(Tick)));

    // Skip only the movement step, including while reloading. ResolveCombat
    // still fires during a retreat. Neither a shell warning nor damage alone
    // identifies a target, and a distant contact never changes the route.
    private bool FightOnMarch(Piece unit)
    {
        if (unit.Assignment?.Kind==OrderKind.Retreat)
        {
            var group=FormationOf(unit);
            return unit.Treating!=null || group?.Order?.Task==Mission.Retreat &&
                (group.Guard?.Holds(unit)==true || group.Regrouping.Contains(unit.Id));
        }
        if (unit.Stats.Power==0) return false;
        foreach (var other in pieces.Values)
        {
            if (other.Side==unit.Side) continue;
            // Only M deliberately stops for every target, including obstacles.
            if (unit.Assignment?.Kind!=OrderKind.Advance && !other.Kind.GroundTroop() &&
                (other.Stats.Power==0 || other.Kind.Artillery())) continue;
            if (!CanEngage(unit,other) || !unit.Sees(other.Nearest(unit.Cell),Tick)) continue;
            if (PassContact(unit,other)) continue;
            // A directed bayonet attack must still close to the adjacent tile.
            if (unit.Target is Cell goal && other.Occupies(goal) && ApproachForMelee(unit,other)) continue;
            return true;
        }
        return false;
    }

    private void ResolveCombat()
    {
        // Both sides act on the same snapshot. A simultaneous loss of both HQs is a draw.
        var damage = new Dictionary<int, int>();
        var masonry = new Dictionary<Cell, int>();
        RegroupFireOrders();
        foreach (var unit in pieces.Values)
            if (unit is { Target:null, Assignment:AmbushOrder { Hidden:false } })
                pieces[unit.Id] = PrepareAmbush(unit);
        var units = pieces.Values.ToArray();
        Piece[] visible;
        using (SimulationProfile.Current?.Visibility.Measure())
            visible = units.Where(p=>SeenByOpponent(p,units)).ToArray();
        ObserveMedics(visible);
        foreach (var actor in units)
        {
            if (actor.Stats.Power == 0 || !actor.Ready(Tick) || actor.NextShot > Tick || actor.InTransit(Tick) ||
                actor.Response is {Shell:true} || actor.Automatic?.Bunker!=null ||
                actor.Repairing != null || actor.Flight is { OnMission: false })
                continue;
            if (actor.Target==null && actor.Assignment is AmbushOrder)
            {
                if (actor.Concealed)
                    TriggerAmbush(actor,visible,damage);
                continue;
            }
            if (actor.Kind.Artillery())
            {
                if (actor.Assignment is FireOrder order)
                    readyGuns.Add((actor,order));
                continue;
            }
            bool house = !actor.Entering && actor.Target is Cell site && houses.GetValueOrDefault(site)>0 &&
                actor.Stats.Reaches(actor.Cell,site);
            if (house)
            {
                var cell = actor.Target!.Value;
                int strength = actor.Stats.Power * (actor.Kind==Kind.Flame ? 2 : 1);
                if (!MissesShot(actor))
                    masonry[cell] = masonry.GetValueOrDefault(cell) + strength;
                impacts.Add(new Impact(actor.Cell,cell,actor.Kind,false));
            }
            else
            {
                var formation=FormationOf(actor);
                var screen=formation?.Contact;
                int? priority=screen!=null && screen.Includes(actor) ? screen.Enemy : null;
                var guard=formation?.Guard;
                bool covering=guard?.Covering.Contains(actor.Id)==true;
                var target = visible.Where(p => CanEngage(actor,p))
                    .MinBy(p => (covering && !guard!.Threats.Contains(p.Id),
                        actor.Assignment is { Kind: OrderKind.Attack } attack
                            ? p.Id != attack.ReferenceId : actor.Target is not Cell mark || !p.Occupies(mark),
                        !Melee(actor,p), priority!=null && p.Id!=priority, p.Kind != Kind.Flame, p.Stats.Power == 0,
                        actor.Cell.Distance(p.Nearest(actor.Cell)), p.Health, p.Id));
                if (target == null)
                    continue;
                if (Melee(actor,target))
                {
                    // Resolve losses together, including the usual consequences of a lost unit.
                    damage[target.Id] = target.Health;
                    impacts.Add(new Impact(actor.Cell,target.Cell,actor.Kind,false,target.Kind) { Melee=true });
                    pieces[actor.Id] = actor with { FireAt=Tick+actor.Stats.Cooldown };
                    continue;
                }
                if (TryGrenade(actor,target,units))
                {
                    smallArms[target.Id] = actor;
                    continue;
                }
                bool miss = ProtectedFrom(target,actor.Cell,units) && coverRoll.Next(5)==0;
                miss |= MissesShot(actor);
                if (!miss)
                {
                    int amount = actor.Stats.Power;
                    if (!target.Kind.Mobile() && actor.Kind==Kind.Flame)
                        amount *= 2;
                    Hit(target,amount);
                    if (target.Garrisoned)
                        masonry[target.Cell] = masonry.GetValueOrDefault(target.Cell) + Math.Max(1, amount / 3);
                }
                if ((actor.Kind.GroundTroop() || actor.Kind==Kind.Nest) && target.Kind.GroundTroop())
                    smallArms[target.Id] = actor;
                impacts.Add(new Impact(actor.Cell, target.AimFrom(actor), actor.Kind, false, miss ? null : target.Kind));
            }
            pieces[actor.Id] = actor with { FireAt = Tick + actor.Stats.Cooldown, LastAttack = Tick };
        }

        FireReadyGuns();

        // Resolve at the landing cell, never at the target's new position.
        // Already launched shots survive the loss of their source.
        foreach (var shot in incoming)
        {
            var blast = shot.Impact;
            if (blast.Born!=Tick)
                continue;
            var at = blast.At;
            bool breach = BreakTrench(at);
            int power = blast.Kind.Info().Power;
            bool house = houses.GetValueOrDefault(at)>0;
            var target = units.FirstOrDefault(p=>p.Occupies(at) && !p.Kind.Airborne() && !p.Underground(Tick));
            if (house && (shot.House || target==null))
            {
                masonry[at] = masonry.GetValueOrDefault(at)+power*(blast.Kind==Kind.Heavy ? 2 : 1);
                target = null;
            }
            else if (target!=null)
            {
                Hit(target,power * (!target.Kind.Mobile() && blast.Kind==Kind.Heavy ? 2 : 1));
                if (target.Garrisoned)
                    masonry[at] = masonry.GetValueOrDefault(at)+Math.Max(1,power/3);
            }
            Blast(blast,power,target?.Id,house);
            impacts.Add(new Impact(shot.From,at,blast.Kind,breach,target?.Kind));
        }
        incoming.RemoveAll(s=>s.Impact.Born<=Tick);
        foreach (var toss in throws)
            if (toss.Impact.Born==Tick)
                Blast(toss.Impact,GrenadePower);
        throws.RemoveAll(t=>t.Impact.Born<=Tick);

        List<Cell>? collapsed = null;
        // Resolve simultaneous losses in waves. A collapse or another
        // explosion may cause a further loss, never two rolls for one squad.
        var resolved = new HashSet<int>();
        while (true)
        {
            foreach (var (cell, amount) in masonry)
            {
                houses[cell] = Math.Max(0,houses[cell]-amount);
                if (houses[cell]>0)
                    continue;
                (collapsed ??= []).Add(cell);
                Collapse(cell,damage);
            }
            masonry.Clear();
            bool anotherWave = false;
            foreach (var lost in units)
            {
                if (lost.Kind != Kind.Flame || damage.GetValueOrDefault(lost.Id)<lost.Health ||
                    !resolved.Add(lost.Id) || incidents.Next(5)==0)
                    continue;
                Blast(Explosion.Create(lost.Cell,lost.Cell,lost.Kind,Tick,++explosionId),40,lost.Id);
                anotherWave = true;
            }
            if (!anotherWave)
                break;
        }
        if (collapsed != null)
            board = board.WithoutWalls(collapsed);
        foreach (var (id, amount) in damage)
        {
            var victim = pieces[id];
            if (victim.Health > amount)
                pieces[id] = victim with { Health = victim.Health - amount, AlertUntil = Tick + 10,
                    Assignment = victim.Concealed ? new Assignment(OrderKind.Hold) : victim.Assignment };
            else
                Remove(victim);
        }
        foreach (var plane in pieces.Values.Where(p => p.Flight != null).ToArray())
            if (!pieces.Values.Any(p => p.Side == plane.Side && p.Kind == Kind.Airfield && p.Cell == plane.Flight!.Field))
                Remove(plane);
        var bases = pieces.Values.Where(p => p.Kind == Kind.HQ).ToArray();
        Finished = Rules.Score && bases.Length < 2;
        if (Finished)
            winner = bases.SingleOrDefault()?.Side;

        void Blast(Explosion blast, int power, int? primary = null, bool houseTarget = false)
        {
            explosions.Add(blast with { Variant = visualRoll.Next(Explosion.Variants) });
            int splash = blast.Kind is Kind.Flame or Kind.Infantry ? power : power/2;
            foreach (var other in units)
                if (other.Id != primary && !other.Kind.Airborne() && blast.Intersects(other))
                    Hit(other,splash);
            foreach (var (cell,hp) in houses)
                if (hp>0 && blast.Contains(cell) && (!houseTarget || cell!=blast.At))
                    masonry[cell] = masonry.GetValueOrDefault(cell)+splash;
        }

        void Hit(Piece victim, int amount)
        {
            if (victim.Underground(Tick) || Map.TrenchVictory && victim.Kind == Kind.HQ)
                return;
            if (victim.Kind.GroundTroop())
            {
                if (victim.Garrisoned)
                {
                    int protection = Buildings.Protection(houses[victim.Cell]);
                    amount = (amount * (100-protection) + 99) / 100;
                }
                else if (Map.Crater(victim.Cell) || houses.GetValueOrDefault(victim.Cell, -1) == 0 || WreckAnchor(victim.Cell)!=null)
                    amount = (amount * 4 + 4) / 5;
                else if (Map.Board.Trenches.Contains(victim.Cell) && !breaches.Contains(victim.Cell))
                    amount = (amount * 3 + 3) / 4;
            }
            if (victim.Kind != Kind.Sandbags && !victim.Kind.Airborne() &&
                NearSandbags(victim,units))
                amount = (amount * 2 + 2) / 3;
            damage[victim.Id] = damage.GetValueOrDefault(victim.Id) + amount;
        }

        void Remove(Piece victim)
        {
            // A witnessed loss ends the contact immediately. An unseen
            // disappearance has to go through the ordinary sight timeout.
            if ((victim.Kind.Captures() || victim.Kind==Kind.Nest) && visible.Any(p=>p.Id==victim.Id))
            {
                var groups=platoons[(int)victim.Side.Other()];
                foreach (var group in groups.Values.Where(g=>g.Contact?.Enemy==victim.Id))
                    groups[group.Number]=Recall(group);
            }
            RemoveTraining(victim);
            pieces.Remove(victim.Id);
            LostMember(victim);
            medicalContacts.Remove(victim.Id);
            foreach (var medic in pieces.Values)
                if (medic.Treating==victim.Id || medic.PatientOrder==victim.Id)
                    pieces[medic.Id] = medic with { Treating=null, PatientOrder=null, Station=null };
            if (!victim.Kind.Mobile())
                wrecks[victim.Cell] = new(victim.Side, victim.Kind);
            impacts.Add(new Impact(victim.Cell, victim.Cell, victim.Kind, true, victim.Kind, victim.Side));
        }
    }
}
