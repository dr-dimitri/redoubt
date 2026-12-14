using Redoubt;

internal static class Combat
{
    // One mirrored pair starts within reach of the opposite objective.
    private static Scenario Field(Side? defender = null) => new("Test", "1916", "Testfeld", "Blau", "Gold",
        defender switch
        {
            Side.Blue => ".H..D......Q.",
            Side.Gold => ".H......A..Q.",
            _ => ".H..D...A..Q."
        },
        ".............",
        defender switch
        {
            Side.Blue => ".A...........",
            Side.Gold => "...........D.",
            _ => "............."
        },
        "...*.....*...",
        ".............",
        ".............",
        ".............",
        ".A.........D.",
        ".A.........D.");

    private static void Require(bool value, string error)
    {
        if (!value)
            throw new InvalidOperationException(error);
    }

    private static void Attack(Battle game, Side side, Cell cell)
    {
        int id = game.Observe(side).Own.Single(p => p.Kind == Kind.Infantry).Id;
        Require(game.Command(side, [id], cell) == null, "Auftrag abgelehnt");
    }

    private static void Until(Battle game, int tick)
    {
        while (game.Tick < tick && !game.Finished)
            game.Advance();
    }

    public static void Check()
    {
        var draw = Field().Create();
        foreach (var side in Enum.GetValues<Side>())
            Attack(draw, side, draw.Map.Base(side.Other()));
        Until(draw, 600);
        Require(draw.Finished && draw.Observe(Side.Blue).Outcome == "Unentschieden" &&
            draw.Observe(Side.Gold).Outcome == "Unentschieden", "Gleichzeitiger HQ-Verlust");

        foreach (var side in Enum.GetValues<Side>())
        {
            var field = Field(side);
            var site = side == Side.Blue ? new Cell(2, 1) : new Cell(10, 1);
            var simple = field.Create();
            var fortified = field.Create();
            Require(fortified.Stage(side, Kind.Sandbags, site) == null, "Sandsäcke");
            int Health(Battle battle) => battle.Observe(side).Own.Single(p => p.Kind == Kind.HQ).Health;
            foreach (var game in new[] { simple, fortified })
            {
                Attack(game, side.Other(), field.Base(side));
                Until(game, 11);
            }
            Require(Health(simple) == Health(fortified), "Unfertige Deckung wirkt");
            Until(simple, 40);
            Until(fortified, 40);
            Require(Health(simple) < Health(fortified), "Befestigung ohne Effekt");
            Until(simple, 600);
            Require(simple.Observe(side).Outcome == "Niederlage" && simple.Observe(side.Other()).Outcome == "Sieg",
                "Siegbedingung auf beiden Seiten");

            var runway = field.Create();
            Require(runway.Build(side, Kind.Airfield, site) == null, "Flugplatz fehlt");
            Attack(runway, side.Other(), site);
            Until(runway, 80);
            Require(runway.Build(side, Kind.Biplane, site) == null, "Flugauftrag");
            Until(runway, 100);
            Require(runway.Observe(side).Own.All(p => p.Kind is not (Kind.Biplane or Kind.Airfield)),
                "Produktion nach Zerstörung");
            Require(runway.Build(side, Kind.Airfield, site) == null, "Wiederaufbau gesperrt");
        }
    }
}
