using System.Numerics;

namespace Redoubt;

public enum Flag { UnionJack, AustralianBlueEnsign, BlackWhiteRed }

public record Deployment(Side Side, Cell Cell, Kind Kind);

public sealed class Scenario
{
    public string Name { get; }
    public string Date { get; }
    public string Introduction { get; }
    public string AlliedUnit { get; }
    public string GermanUnit { get; }
    public Flag AlliedFlag { get; init; } = Flag.UnionJack;
    public Flag Ensign(Side side) => side==Side.Blue ? AlliedFlag : Flag.BlackWhiteRed;
    public Board Board { get; }
    public IReadOnlySet<Cell> Bunkers { get; }
    internal IReadOnlySet<Cell> RoughGround { get; }
    internal TrenchLine[] Lines { get; }
    private readonly Stats light, field;
    public Stats Info(Kind kind) => kind switch
    {
        Kind.HQ when TrenchVictory => kind.Info() with { Description = "Unzerstörbare Basis   ·   Gräben bringen Siegpunkte" },
        Kind.Light => light,
        Kind.Field => field,
        _ => kind.Info()
    };
    private readonly Footprint[] bases;
    public Footprint Headquarters(Side side) => bases[(int)side];
    public Cell Base(Side side) => Headquarters(side).Anchor;
    public RallyMode DefaultRally(Side side,Cell site) =>
        !Headquarters(side).Within(site,Battle.BaseRadius) && Lines[(int)side].BeyondFront(site)
            ? RallyMode.Defend : RallyMode.Trench;
    public IReadOnlyList<Zone> Zones { get; }
    public bool TrenchVictory { get; }
    public LargeCrater? Landmark { get; }
    internal Relief? Profile { get; init; }
    public bool ObjectiveTrench(Cell cell) => TrenchVictory && Zones.Any(z => z.Contains(cell));
    public IReadOnlyList<Deployment> Starts { get; }
    private readonly string[] rows;
    private readonly List<(Vector2 Start,Vector2 End)> valley = [];
    private readonly int valleyStart;

    public Scenario(string name, string date, string introduction, string allied, string german,
        params string[] terrain)
        : this(name, date, introduction, allied, german, terrain, null) { }

    private Scenario(string name, string date, string introduction, string allied, string german,
        string[] terrain, Zone[]? sections)
    {
        if (terrain.Length == 0 || terrain.Any(row => row.Length != terrain[0].Length) ||
            string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(date) ||
            string.IsNullOrWhiteSpace(introduction) || string.IsNullOrWhiteSpace(allied) ||
            string.IsNullOrWhiteSpace(german))
            throw new ArgumentException("Kartendaten oder Szenarioangaben fehlen.");
        rows = [.. terrain];
        valleyStart = rows[0].Length;
        // Paired rows trace the two western arms. The long pair also
        // carries the eastward stem. Never infer a valley on another map.
        Vector2? previous = null;
        for (int y=0; y<rows.Length; y++)
        {
            int left = rows[y].IndexOf('v');
            if (left<0) continue;
            valleyStart = Math.Min(valleyStart,left-2);
            int right = rows[y].LastIndexOf('v');
            var centre = new Vector2(left+.5f,y+.5f);
            if (previous is Vector2 start) valley.Add((start,centre));
            if (right-left>1) valley.Add((centre,new(right-.5f,centre.Y)));
            previous = centre;
            y++;
        }
        HasTracks = rows.Any(row=>row.Contains('p'));
        IsVillage = rows.Any(row=>row.Contains('=')) || HasTracks && rows.Any(row=>row.Contains('#'));
        Name = name;
        Date = date;
        Introduction = introduction;
        AlliedUnit = allied;
        GermanUnit = german;
        var walls = new List<Cell>();
        var trenches = new List<Cell>();
        var ladders = new List<Cell>();
        var starts = new List<Deployment>();
        List<Cell>[] wings = [[],[]];
        Kind Role(Side side) => starts.Count(s => s.Side == side && s.Kind != Kind.HQ) switch
        {
            0 => Kind.Infantry, 1 => Kind.Sniper, _ => Kind.Flame
        };
        TrenchVictory = sections != null;
        var zones = new List<Zone>(sections ?? []);
        for (int y = 0; y < rows.Length; y++)
        for (int x = 0; x < rows[y].Length; x++)
        {
            var cell = new Cell(x, y);
            switch (Terrain(cell))
            {
                case 'A': starts.Add(new Deployment(Side.Blue, cell, Role(Side.Blue))); break;
                case 'D': starts.Add(new Deployment(Side.Gold, cell, Role(Side.Gold))); break;
                case 'H': starts.Add(new Deployment(Side.Blue, cell, Kind.HQ)); break;
                case 'Q': starts.Add(new Deployment(Side.Gold, cell, Kind.HQ)); break;
                case 'h': wings[(int)Side.Blue].Add(cell); break;
                case 'q': wings[(int)Side.Gold].Add(cell); break;
                case '*': zones.Add(new Zone(cell)); break;
                case '#' or 'T': walls.Add(cell); break;
                case 'L': ladders.Add(cell); goto case '~';
                case '~': trenches.Add(cell); break;
                case 'C' when Landmark == null: Landmark = new(cell); break;
                case '.' or 'p' or '=' or 'v' or 'O' or 'r': break;
                default: throw new ArgumentException($"Unbekanntes Gelände bei {cell}.");
            }
        }
        var rough = new HashSet<Cell>();
        if (Landmark is { } crater)
            foreach (var c in crater.Footprint())
            {
                if (c.X<0 || c.X>=rows[0].Length || c.Y<0 || c.Y>=rows.Length || Terrain(c) is not ('.' or 'C'))
                    throw new ArgumentException($"Großkrater überlagert Gelände oder Kartenrand bei {c}.");
                if (crater.Basin(c)) walls.Add(c);
                rough.Add(c);
            }
        Board = new Board(rows[0].Length, rows.Length, walls, trenches, ladders);
        if (zones.Count != (TrenchVictory ? 3 : 2) || Enum.GetValues<Side>().Any(side =>
            starts.Count(s => s.Side == side) != 4 ||
            starts.Count(s => s.Side == side && s.Kind == Kind.HQ) != 1) ||
            starts.Any(s => zones.Any(z => Board.Route(s.Cell, z.Cell) == null)))
            throw new ArgumentException($"Startplätze oder erreichbare Zonen fehlen in {name}.");
        bases = Enum.GetValues<Side>().Select(side => Footprint.Read(
            starts.Single(s => s.Side==side && s.Kind==Kind.HQ).Cell,wings[(int)side])).ToArray();
        Starts = starts.AsReadOnly();
        Zones = zones.AsReadOnly();
        rough.UnionWith(Board.Cells().Where(c=>Terrain(c) is '~' or 'L' or 'O' or 'v'));
        RoughGround = rough;
        Lines = [new(this,Side.Blue),new(this,Side.Gold)];
        // Measure the open cells between the two front lines in matching
        // lanes. Use one fixed radius per map, including the step from the
        // reference emplacement immediately behind the friendly trench.
        var gaps = Lines[0].Front.Join(Lines[1].Front, Lines[0].Lane, Lines[1].Lane,
            (a,b) => a.Distance(b) - 1).ToArray();
        double gap = gaps.Length == 0 ? 0 : gaps.Average();
        Stats WithRange(Kind kind, double fraction)
        {
            var stats = kind.Info();
            int range = 1 + (int)Math.Round(gap * fraction, MidpointRounding.AwayFromZero);
            // Small practice fixtures without two distinct fronts use the roster.
            return range > stats.MinimumRange ? stats with { Range = range } : stats;
        }
        light = WithRange(Kind.Light, .30);
        field = WithRange(Kind.Field, .50);
        Bunkers = Battle.PlaceBunkers(Board).Except(Zones.SelectMany(z => z.Section));
    }

    // One x coordinate per consecutive row. Keep the historical scenario
    // unchanged and reject any overlay that would erase an existing feature.
    internal Scenario WithObjectives(params (int Row, int[] Columns)[] paths)
    {
        var terrain = rows.Select(r => r.Replace('*', '.').ToCharArray()).ToArray();
        var sections = new List<Zone>();
        foreach (var (row, columns) in paths)
        {
            var path = columns.Select((x, i) => new Cell(x, row + i)).ToArray();
            if (path.Length < 3)
                throw new ArgumentException("Grabenabschnitt zu kurz");
            for (int i = 0; i < path.Length; i++)
            {
                var cell = path[i];
                if (!Board.Contains(cell) || terrain[cell.Y][cell.X] != '.' ||
                    i > 0 && Math.Abs(cell.X - path[i-1].X) > 1)
                    throw new ArgumentException($"Ungültiger Graben in {Name} bei {cell}");
                terrain[cell.Y][cell.X] = i == 0 || i == path.Length-1 || i == path.Length/2 ? 'L' : '~';
            }
            sections.Add(new Zone(path[path.Length/2]) { Section = [.. path] });
        }
        return new(Name, Date, Introduction, AlliedUnit, GermanUnit,
            terrain.Select(row => new string(row)).ToArray(), sections.ToArray()) { Profile = Profile, AlliedFlag = AlliedFlag };
    }

    public char Terrain(Cell cell) => rows[cell.Y][cell.X];
    public string Unit(Side side) => side == Side.Blue ? AlliedUnit : GermanUnit;
    public Battle Create() => new(this);

    public const float CraterDepth = .235f;
    public const int CraterExitTicks = 2;
    public bool Crater(Cell cell) => Board.Contains(cell) && Terrain(cell) == 'O';
    public const float TrenchDepth = .35f;
    public const float ValleyDepth = .48f;
    public float Grade(float x, float y) =>
        (Profile?.Height(x/(Board.Width-1), y/(Board.Height-1)) ?? 0) + (Landmark?.Height(x,y) ?? 0);

    public float ValleyWeight(float x, float y)
    {
        if (x<valleyStart || valley.Count==0) return 0;
        var point = new Vector2(x,y);
        float distance = 4;
        foreach (var (a,b) in valley)
        {
            if (Math.Abs(y-a.Y)>4) continue;
            var dir = b-a;
            float t = Math.Clamp(Vector2.Dot(point-a,dir)/dir.LengthSquared(),0,1);
            distance = Math.Min(distance,Vector2.DistanceSquared(point,a+dir*t));
        }
        float trace = .086f*MathF.Cos(y*2.12f+x)+.061f*MathF.Sin(y-x*2.21f);
        float bank = Math.Clamp((MathF.Sqrt(distance)+trace-.61f)/.98f,0,1);
        return 1-bank*bank*(3-2*bank);
    }

    public float Elevation(Cell cell) => Grade(cell.X, cell.Y) -
        (Terrain(cell) switch
        {
            '~' or 'L' => TrenchDepth, 'O' => CraterDepth,
            _ => ValleyDepth*ValleyWeight(cell.X,cell.Y)
        });

    public int TravelTicks(Cell from, Cell to)
    {
        if (Board.Trenches.Contains(from) && !Board.Trenches.Contains(to))
            return 5;
        int ticks = Terrain(to) switch { '=' or 'p' => 2, '~' or 'L' or 'v' => 4, _ => 3 };
        if (from.X != to.X && from.Y != to.Y && !Board.Trenches.Contains(from))
            ticks = (int)Math.Round(ticks * Math.Sqrt(2));
        return ticks + (Crater(from) ? CraterExitTicks : 0);
    }

    // Both approaches span 19 columns, 14 more than on the original
    // 48-column map. Keep the centre and the two ends at their own scale.
    public static float RoadAxis(float x) =>
        x - Math.Clamp((x-13)*14/19,0,14) - Math.Clamp((x-45)*14/19,0,14);

    public bool IsVillage { get; }
    public bool HasTracks { get; }

    internal Scenario ClosePassage(Cell site)
    {
        if (Terrain(site)!='r') throw new ArgumentException("Durchgang fehlt");
        var copy = rows.ToArray();
        var row = copy[site.Y].ToCharArray();
        row[site.X] = '#';
        copy[site.Y] = new(row);
        return new(Name,Date,Introduction,AlliedUnit,GermanUnit,copy) { Profile=Profile, AlliedFlag=AlliedFlag };
    }
}

public static partial class Somme
{
    // A/D starts, H/Q headquarters with h/q extensions, * zone, ~ trench, L ladder, v depression, = road, # village building, T tree, O crater.
    public static readonly Scenario Beaumont = new("Beaumont-Hamel", "1. Juli 1916",
        "Vom Höhenzug fällt das offene Gelände zur Y-Schlucht ab. Zwischen den Gräben stehen nur noch einzelne Baumreste.",
        "Newfoundland Regiment", "Reserve-Infanterie-Regiment 119",
        "......~.....~.............O................................O...~..............",
        "......~.....~..O......O....OO.O..........O....O.......OO........~......vv.....",
        ".......L.....L.....................................O............L......vv.....",
        "........~.....~...............T......O...................O.....~.....vv.......",
        "........~.....~................O.....O..O.........O.O.........~......vv.......",
        "........~....~......O.............................O.....O....~.....vv.........",
        ".......~....~.......................................O..O.....~.....vv.........",
        "...A..~.....~......................*.....O....................~..vv....D......",
        "......L......L..................O.................O............L.vv...........",
        ".....~~~....~.~..................O...T.......O.........O.......~.vv...........",
        "..hh.~..L~~L...~.....................O.......O................~..vv...........",
        "..hH..~........~.......O.....................O...O...O........~..vv...........",
        ".......~.......~......................O..............O...O.....~.vv...........",
        ".......~......~........................O.......O................~..vv....Qq...",
        "........L....L...O...................O.....O....................L..vv....qq...",
        "...A....~...~............O..........................O..O.......~...vvvvvvvvvv.",
        ".......~....~................O....O..........O..O...O.........~....vvvvvvvvvv.",
        ".......~....~..O.......TO...O......O........O................~.....vv.........",
        "......~......~..............................................~......vv.........",
        "......~~~.....~...O.O..............O..O.O..*..............O.~....vv....D......",
        "......L..L...L~L...........O......................O..........L...vv...........",
        ".......~..~~~..~...........OO..........O......................~..vv...........",
        "........~.....~...............O.......O....O..................~..vv...........",
        "...A....~....~............O....................................~...vv.........",
        ".......~....~...................................O..............~...vv.........",
        "......~....~..........................O....O..................~......vvD......",
        ".....L.....L.........O.....................O.....O...........L.......vv.......",
        ".....~......~................O.....O............T............~.........vv.....",
        ".....~.......~..............OO.O..............................~........vv.....",
        "......~.......~.................T.O......O.....................~.........vv...",
        ".......L......L....O.....O.....................O................L........vv...",
        ".......~.....~...........O......................................~.............")
        { Profile = Relief.Beaumont };

    public static readonly Scenario Pozieres = new("Pozières", "23. Juli 1916",
        "Die Straße von Albert nach Bapaume führt durch das Dorf. Zwischen beschädigten Häusern und Gärten steigt das Gelände zum Höhenrücken an.",
        "1. australische Division", "Infanterie-Regiment 157",
        "........~............................................T...O.....~...........=",
        ".........~.............TO....OT........T...............O.......~.........==.",
        ".........L...........TT....................O..........O.........L......==...",
        ".....T....~............O....O.O..#.......#..............T....D...~...==.....",
        ".......O...~......O..............#...=...#.....TOO.....O.........~.==.......",
        "...........~.#...................##..=................T.##......~==..Qq.....",
        "..........~..#........O....O.....#...=.............##...====O===~....qqO....",
        ".........~.......O....O......T.......=...##........======......~...##O...D..",
        "........L..................O.........=...#...======...........L....#........",
        "........~..####............T...T.....=.....==.................~##.O.........",
        ".........~.#.#.............O.........=...==..=..##TO.#O........~............",
        ".......T..~.........O................*.==....#.......#......###.~....O......",
        "...........~................O........==......#.....O.........#..~...........",
        ".........##~.....T......T..#.......===.......=..O.T............T.~..........",
        ".........#L........O...T...#.....==..........=....................L.........",
        "..........~##.......##O....O======.....##....=......T.............~#.....D..",
        "...........~...........======..........#.....=...O...............~.#........",
        "............~.=========....T.....##........*.=...OO............#~...........",
        "............=~=....T...O###...#..#...........=.................#~...........",
        ".......#..==.~................#.....O##O.....=.....T..O.....O..~.....O......",
        ".......#==....L........O.....O.......#.......=.OO.........O....L............",
        "......==.....T.~...............###.......##..=O...O.............~T..........",
        "....==.........~..........OT...#.#O.O....#..O=...................~..........",
        "..==.....A....~...O..OO..............O.......=..O.................~.........",
        "==....hh.....~........O..O.O.................=.....................~........",
        ".....AhH....~.......O.O..T.....#.............=....T..............O.~........",
        "............L.......T..........#.............=.O...T..............L.........",
        ".......O...T.~.....A.........................=T.....O.............~.........",
        "..............~..O.....O.....................=...................~..........",
        "...............~...O.........................=...O..............~...........",
        "...............L.........O...................=........O...O.....L...........",
        "..............~......O.......OO..............=......O............~..........")
        { Profile = Relief.Pozieres, AlliedFlag = Flag.AustralianBlueEnsign };

    public static readonly Scenario LaBoisselle = BuildLaBoisselle();
    public static readonly Scenario Longueval = BuildLongueval();
    public static readonly Scenario Serre = BuildSerre();
    public static readonly Scenario SerreSections = Serre.WithObjectives(
        (5,[36,36,37,37,36,36,37]),(16,[41,42,42,41,41,40,40]),(29,[45,44,44,45,46,46,45]));
    public static IReadOnlyList<Scenario> Maps { get; } = [Beaumont, Pozieres];
    public static IReadOnlyList<Scenario> PracticeMaps { get; } = [.. Maps, LaBoisselle, Longueval, Serre];
    public static IReadOnlyList<Scenario> TrenchMaps { get; } =
    [
        Beaumont.WithObjectives((3, [38,38,37,37,38,39,39]), (13, [36,36,37,37,36,36,37]),
            (24, [38,37,37,38,38,39,39])),
        Pozieres.WithObjectives((2, [36,35,35,36,36,35,35]), (12, [41,41,42,42,41,41,42]),
            (24, [42,42,41,41,42,43,43]))
    ];
}
