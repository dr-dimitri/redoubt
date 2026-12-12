namespace Redoubt;

public sealed class Scenario
{
    public string Name { get; }
    public string Date { get; }
    public string Introduction { get; }
    public string AlliedUnit { get; }
    public string GermanUnit { get; }
    public Board Board { get; }
    public int Duration { get; }
    public int Interval { get; }
    public IReadOnlyList<Zone> Zones { get; }
    public IReadOnlyList<Squad> Starts { get; }
    private readonly string[] rows;

    public Scenario(string name, string date, string introduction, string allied, string german,
        int duration, int interval, params string[] terrain)
    {
        if (terrain.Length == 0 || terrain.Any(row => row.Length != terrain[0].Length) ||
            string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(date) ||
            string.IsNullOrWhiteSpace(introduction) || string.IsNullOrWhiteSpace(allied) ||
            string.IsNullOrWhiteSpace(german) || interval <= 0 || duration < interval)
            throw new ArgumentException("Kartendaten oder Szenarioangaben fehlen.");
        rows = [.. terrain];
        Name = name;
        Date = date;
        Introduction = introduction;
        AlliedUnit = allied;
        GermanUnit = german;
        Duration = duration;
        Interval = interval;
        var walls = new List<Cell>();
        var starts = new List<Squad>();
        var zones = new List<Zone>();
        for (int y = 0; y < rows.Length; y++)
        for (int x = 0; x < rows[y].Length; x++)
        {
            var cell = new Cell(x, y);
            switch (Terrain(cell))
            {
                case 'A': starts.Add(new Squad(starts.Count, Side.Blue, cell)); break;
                case 'D': starts.Add(new Squad(starts.Count, Side.Gold, cell)); break;
                case '*': zones.Add(new Zone(cell)); break;
                case '#' or 'T' or 'O': walls.Add(cell); break;
                case '.' or '=' or '~' or 'v': break;
                default: throw new ArgumentException($"Unbekanntes Gelände bei {cell}.");
            }
        }
        Board = new Board(rows[0].Length, rows.Length, walls);
        if (zones.Count != 2 || starts.Count(s => s.Side == Side.Blue) != 3 ||
            starts.Count(s => s.Side == Side.Gold) != 3 ||
            starts.Any(s => zones.Any(z => Board.Route(s.Cell, z.Cell) == null)))
            throw new ArgumentException($"Startplätze oder erreichbare Zonen fehlen in {name}.");
        Starts = starts.AsReadOnly();
        Zones = zones.AsReadOnly();
    }

    public char Terrain(Cell cell) => rows[cell.Y][cell.X];
    public string Unit(Side side) => side == Side.Blue ? AlliedUnit : GermanUnit;
    public Match Create() => new(Board, Zones, Starts, Duration, Interval);

    public float Elevation(Cell cell)
    {
        float grade = rows.Length - 1 - cell.Y;
        float slope = IsVillage ? (cell.X + grade) * .034f : (Board.Width - cell.X) * .042f;
        return slope + (Terrain(cell) switch { '~' => -.19f, 'v' => -.33f, _ => 0 });
    }

    public bool IsVillage => rows.Any(row => row.Contains('='));
}

public static class Somme
{
    // A/D starts, * zone, ~ trench, v depression, = road, # ruin, T tree, O crater.
    public static readonly Scenario Beaumont = new("Beaumont-Hamel", "1. Juli 1916",
        "Vom Höhenzug fällt das offene Gelände zur Y-Schlucht ab. Zwischen den Gräben stehen nur noch einzelne Baumreste.",
        "Newfoundland Regiment", "Reserve-Infanterie-Regiment 119", 360, 4,
        "..~..~..........~...v..",
        "..~..~~...O....~~..v...",
        ".~~...~........~..v....",
        ".A~..~~..*..O..~.v..D..",
        "..~~~~....T....~~v.....",
        "..~..~.O......O.~v.....",
        ".~~..~~....O....~~v....",
        ".A~...~.........~.vvvvv",
        "..~..~~..O....~~~.v....",
        "..~..~.......*..~v..D..",
        "..~~~~.O...O....~v.....",
        ".A~..~~.........~.v....",
        ".~~...~......O.~~..vD..",
        "..~..~~..O.....~....v..",
        "..~..~.........~.....v.");

    public static readonly Scenario Pozieres = new("Pozières", "23. Juli 1916",
        "Die Straße von Albert nach Bapaume führt durch das Dorf. Zwischen beschädigten Häusern und Gärten steigt das Gelände zum Höhenrücken an.",
        "1. australische Division", "Infanterie-Regiment 157", 360, 4,
        "....O.......T........==",
        "..T......#...#..D..==..",
        "......#..#.=.....==....",
        "....O......=.#.==..#..D",
        ".....##.T..=.==..#.....",
        "...T...=...*=..##...O..",
        "....#..=..==.....T.....",
        ".....#.===..#..=...#..D",
        "......==.#....*=.#.....",
        "...#==.....#...=....O..",
        "..==..T.##...#.=..T....",
        "==..A......O...=.......",
        "..A.....#......=..O....",
        ".....T.....A...=.......",
        "...............=.......");

    public static IReadOnlyList<Scenario> Maps { get; } = [Beaumont, Pozieres];
}
