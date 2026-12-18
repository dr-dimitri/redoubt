using Redoubt;

if (args.FirstOrDefault()=="--netzwerk")
{
    DuelChecks.Run();
    DuelNetwork.Run().GetAwaiter().GetResult();
    return;
}

if (args.FirstOrDefault()=="--zugtaktik")
{
    ExerciseChecks.CompareTactics(args.Contains("--entscheidungen"),args.Contains("--sprungwechsel"));
    return;
}

if (args.FirstOrDefault()=="--grabenangriff")
{
    TrafficChecks.Assaults(details:true);
    return;
}

if (args.FirstOrDefault()=="--marsch")
{
    TrafficChecks.Run();
    return;
}

if (args.FirstOrDefault()=="--sommetest")
{
    SommeChecks.Run();
    return;
}

if (args.FirstOrDefault()=="--selfplay")
{
    SelfPlay.Run(args.Contains("--stream"));
    return;
}

if (args.FirstOrDefault()=="--zielwahl")
{
    TargetChecks.Run();
    return;
}

if (args.FirstOrDefault()=="--regelvergleich")
{
    RuleComparison.Run(args);
    return;
}

if (args.FirstOrDefault()=="--spielserie")
{
    ExerciseChecks.Series(args);
    return;
}

if (args.FirstOrDefault()=="--la-boisselle")
{
    LaBoisselleChecks.Run();
    PracticeChecks.Run();
    return;
}

if (args.FirstOrDefault()=="--uebungsheft")
{
    LessonChecks.Run();
    return;
}

if (args.FirstOrDefault()=="--uebungslauf")
{
    LessonChecks.Series(args);
    return;
}

if (args.FirstOrDefault() == "--zuege")
{
    PlatoonChecks.Run();
    return;
}

if (args.FirstOrDefault() == "--kasernen")
{
    PostingChecks.CheckExits();
    return;
}

if (args.FirstOrDefault() is "--liga" or "--spiegel" or "--autonomie" or "--eingriffe" or "--wechsel" or "--spiele")
{
    var options=args.AsSpan(1);
    int number=args[0]=="--wechsel" ? 12 : 10;
    if (args[0]!="--spiele" && !options.IsEmpty && options[0]!="--modell")
    {
        number=int.Parse(options[0]);
        options=options[1..];
    }
    IReadOnlySet<OpponentGroup>? groups=null;
    TargetEvaluator? model=options switch
    {
        []=>null,
        ["--modell",var path]=>SelfPlay.LoadEvaluator(path,null,out groups),
        ["--modell",var path,"--manifest",var manifest]=>SelfPlay.LoadEvaluator(path,manifest,out groups),
        _=>throw new ArgumentException("Optional --modell <weights.json> [--manifest <candidate.json>] angeben.")
    };
    switch (args[0])
    {
        case "--spiele": ExerciseChecks.Run(model,Console.Out); break;
        case "--eingriffe": Interventions.Run(number,model); break;
        case "--wechsel": CommandChanges.Run(number,model); break;
        default: League.Run(number,args[0],model,groups); break;
    }
    return;
}

bool withExercises = args is ["--mit-spielen"];
int seed = args.Length == 0 || withExercises ? 1916 : int.Parse(args[0]);
var difficulty = args.Length > 1 ? Enum.Parse<Difficulty>(args[1], true) : Difficulty.Normal;
var ai = args.Length > 2 ? Enum.Parse<Side>(args[2], true) : Side.Blue;
Console.WriteLine($"Startwert {seed}, {difficulty}, {ai}");

// Each suite owns its battles. Keep the report in the same order on every run.
using var reactions = new StringWriter();
using var scenarios = new StringWriter();
using var exercises = new StringWriter();
Parallel.Invoke(
    CheckRulesAndLessons,
    () => Reaction.Run(reactions),
    () => Scenarios.Check(scenarios),
    () => { if (withExercises) ExerciseChecks.Run(null,exercises); });
Console.Write(reactions.ToString());
InitiativeChecks.Run();
BunkerChecks.Run();
ControlChecks.Check();
SommeChecks.Run();
HeadquartersChecks.Run();
ReliefChecks.Run();
AutonomyChecks.Run();
Console.Write(scenarios.ToString());
Combat.Check();
Trenches.Check();
Fieldcraft.Check();
Balloons.Check();
Airfields.Check();
BuildingRules.Check();
Garrison.Check();
Orders.Check();
PositionOrders.Check();
TrafficChecks.Run();
TrafficChecks.Assaults();
var first = Run(seed, difficulty, ai);
Require(first == Run(seed, difficulty, ai), "Wiederholung weicht ab");
Console.Write(first);
Console.Write(exercises.ToString());
Console.WriteLine("Alle Prüfungen bestanden.");

static void CheckRulesAndLessons()
{
    ProductionChecks.Run();
    CheckRules();
    DuelChecks.Run();
    Planning.Check();
    Play.Check();
    Profiles.Check(TestField);
    TrainingChecks.Check();
    PlatoonChecks.Run();
    PostingChecks.Run();
    ExplosionChecks.Check();
    FireOrderChecks.Check();
    AmbushChecks.Run();
    AmbushPlannerChecks.Run();
    PracticeChecks.Run();
    LaBoisselleChecks.Run();
    LessonChecks.Run();
}

static void Require(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

static Match TestField(int seed)
{
    var random = new Random(seed);
    var walls = Enumerable.Range(1, 7).Select(y => new Cell(random.Next(5, 10), y));
    return new Match(new Board(15, 9, walls),
        [new Zone(new(4, 1)), new Zone(new(10, 7))],
        [new Squad(1, Side.Blue, new(0, random.Next(9))),
         new Squad(2, Side.Blue, new(0, random.Next(9))),
         new Squad(3, Side.Gold, new(14, random.Next(9))),
         new Squad(4, Side.Gold, new(14, random.Next(9)))], 30);
}

static string Run(int seed, Difficulty difficulty, Side ai)
{
    var log = new System.Text.StringBuilder();
    var match = TestField(seed);
    while (!match.Finished)
    {
        foreach (var side in Enum.GetValues<Side>())
        {
            var view = match.Observe(side);
            var zones = string.Join(", ", view.Zones.Select(z => z.Cell));
            var decisions = side == ai ? Planner.Decide(view, difficulty) : Nearest.Plan(view);
            foreach (var decision in decisions)
            {
                var error = match.Submit(side, decision.Order);
                log.AppendLine($"{view.Tick} {side} Ziele {zones} {decision.Order} {decision.Reason} → {error ?? "OK"}");
                Require(error == null, $"Startwert {seed}, Schritt {view.Tick}, {error}");
            }
        }
        match.Advance();
    }
    var end = match.Observe(Side.Blue);
    log.AppendLine($"Endstand {end.Score} zu {end.RivalScore} nach {end.Tick} Schritten");
    return log.ToString();
}

static void CheckRules()
{
    var field = new Board(9, 3, [new(2, 0), new(2, 1), new(2, 2)]);
    Match Create(int rivalX) => new(field, [new Zone(new(3, 0)), new Zone(new(0, 2))],
        [new Squad(0, Side.Blue, new(1, 0)), new Squad(1, Side.Gold, new(rivalX, 0))], 4);
    var game = Create(7);
    var before = game.Observe(Side.Blue);
    var other = Create(8).Observe(Side.Blue);
    Require(before.Contacts.Length == 0 && other.Contacts.Length == 0 &&
        Nearest.Plan(before).SequenceEqual(Nearest.Plan(other)) &&
        Planner.Plan(before).SequenceEqual(Planner.Plan(other)), "Verborgene Informationen");
    var move = Nearest.Plan(before).Single().Order;
    Require(move.Destination == new Cell(0, 2), "Unerreichbare Zone gewählt");
    Require(game.Submit(Side.Blue, move) == null, "Gültiger Befehl abgelehnt");
    Require(game.Submit(Side.Blue, new Order(1, new(3, 0))) != null, "Fremder Trupp");
    Require(game.Submit(Side.Blue, new Order(0, new(3, 0))) != null, "Ziel hinter Wand");
    Require(game.Observe(Side.Blue).Own.Single().Target == move.Destination, "Auftrag überschrieben");
    for (int step = 0; step < 6; step++)
        game.Advance();
    var end = game.Observe(Side.Blue);
    // One diagonal and one straight step reach the zone on tick 2.
    Require(end.Tick == 4 && end.Score == 3 && game.Submit(Side.Blue, move) != null, "Zeitlimit");
    Require(Nearest.Plan(before with { Zones = [before.Zones[0]] }).Single().Order.Destination == null,
        "Kein gültiges Ziel");
}
