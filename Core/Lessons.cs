using System.Collections.Immutable;

namespace Redoubt;

public enum LessonMode { Guided, Independent, Challenge }
public enum RunSource { Player, Check, Simulation }
public enum SampleSet { Human, Regression, Training, Validation, Test }
public enum AttemptState { Running, Solved, Failed, Restarted, Aborted }

// This key is portable. The layout and the evaluation stay outside BattleView.
public sealed record LessonStart(string Id, int Version, Side Side, int Seed, LessonMode Mode,
    Difficulty? Opponent = null, Autonomy Level = Autonomy.Support, int Part = 0,
    RunSource Source = RunSource.Player, bool Unbound = false);

public sealed record SectionState(Side? Owner = null, int Blue = 0, int Gold = 0);
public sealed record TimedOrder(int Tick, Side Side, int Unit, int Zone);
public abstract record LessonGoal(string Title, string Hint)
{
    public abstract bool Met(BattleView view, int stage);
}

public sealed record SectionGoal(int Zone, string Title, string Hint) : LessonGoal(Title,Hint)
{
    public override bool Met(BattleView view, int stage) => view.Control[Zone]==view.Side;
}

public sealed record VictoryGoal(string Title, string Hint) : LessonGoal(Title,Hint)
{
    public override bool Met(BattleView view, int stage) => view.Finished && view.Outcome=="Sieg";
}

public sealed record Lesson(LessonStart Start, string Title, Scenario Map, BattleRules Rules,
    ImmutableArray<Deployment> Units, ImmutableArray<SectionState> Sections,
    ImmutableArray<TimedOrder> Events, ImmutableArray<LessonGoal> Goals, int Limit,
    SampleSet Partition = SampleSet.Regression)
{
    public ExercisePlan? Plan { get; init; }
    public string RuleName => Map.TrenchVictory ? "Grabenherrschaft" : "HQ-Gefecht";
    public string Profile => Start.Id is LessonBook.Passage or LessonBook.Bounds ? "Feste Gegner" :
        Start.Opponent?.ToString() ?? "Ohne Gegner";
    public string ModeName => Start.Mode switch
    {
        LessonMode.Guided => "Geführt", LessonMode.Independent => "Selbstständig", _ => "Herausforderung"
    };
    public string Assignment => string.Join("   →   ",Goals.Skip(Start.Part).Select(g=>g.Title));
    public string RecordKey => FormattableString.Invariant(
        $"{Start.Id}/{Start.Version}/{Start.Seed}/{Start.Side}/{Start.Mode}/{Start.Opponent}/{Start.Level}/{Start.Part}")+(Start.Unbound ? "/frei" : "");

    public SampleSet Set => Start.Source==RunSource.Player ? SampleSet.Human : Partition;

    internal Battle Create()
    {
        var s = Start;
        if (string.IsNullOrWhiteSpace(s.Id) || s.Version<1 || !Enum.IsDefined(s.Side) ||
            !Enum.IsDefined(s.Mode) || !Enum.IsDefined(s.Level) || !Enum.IsDefined(s.Source) ||
            s.Seed<0 || Limit<1 || Units.IsDefaultOrEmpty || Sections.IsDefault || Events.IsDefault ||
            Goals.IsDefaultOrEmpty || (uint)s.Part>=Goals.Length ||
            s.Source==RunSource.Check && Partition!=SampleSet.Regression ||
            Rules.Computer!=(s.Opponent!=null) || s.Opponent is Difficulty d &&
            (!Enum.IsDefined(d) || s.Mode!=LessonMode.Challenge))
            throw new ArgumentException("Ungültige Übung, Teilaufgabe oder Gegnerwahl.");
        if (s.Source==RunSource.Simulation && (Partition is not (SampleSet.Training or SampleSet.Validation or SampleSet.Test) ||
            s.Mode!=LessonMode.Challenge || s.Level!=Autonomy.Independent || s.Part!=0))
            throw new ArgumentException("Nur variable, freigegebene Lagen mit freien Trupps auf Stufe 4 simulieren.");

        var occupied = new HashSet<Cell>();
        var buildings = new HashSet<Cell>();
        foreach (var unit in Units)
        {
            if (!Enum.IsDefined(unit.Kind) || !Enum.IsDefined(unit.Side))
                throw new ArgumentException("Unbekannte Einheit in der Aufstellung.");
            if (unit.Kind==Kind.Biplane)
            {
                if (!Units.Contains(unit with {Kind=Kind.Airfield}) || Units.Count(u=>u==unit)!=1)
                    throw new ArgumentException("Ein Doppeldecker benötigt einen eigenen freien Flugplatz.");
                continue;
            }
            bool hq = unit.Kind==Kind.HQ;
            var area = hq ? Map.Headquarters(unit.Side) : Footprint.Site(unit.Kind,unit.Cell);
            if (unit.Cell!=area.Anchor)
                throw new ArgumentException("Ungültiger Startplatz in der Aufstellung.");
            foreach (var cell in area.Cells())
            {
                if (!Map.Board.Open(cell) || !occupied.Add(cell) ||
                    !hq && !unit.Kind.Mobile() && (Map.RoughGround.Contains(cell) || Map.Zones.Any(z=>z.Cell==cell)))
                    throw new ArgumentException($"Startplatz {cell} gesperrt oder doppelt belegt.");
                if (!unit.Kind.Mobile()) buildings.Add(cell);
            }
        }
        foreach (var side in Enum.GetValues<Side>())
            if (Units.Count(u=>u.Side==side && u.Kind==Kind.HQ)!=1)
                throw new ArgumentException("Jede Seite benötigt genau ein Hauptquartier.");

        bool Reachable(Deployment unit,int zone) => (uint)zone<Map.Zones.Count && unit.Kind.Captures() &&
            Map.Zones[zone].Sites().Any(cell=>!buildings.Contains(cell) &&
                Map.Board.Route(unit.Cell,cell,buildings)!=null);
        foreach (var goal in Goals.OfType<SectionGoal>())
            if (!Units.Any(u=>u.Side==s.Side && Reachable(u,goal.Zone)))
                throw new ArgumentException($"Ziel „{goal.Title}“ ist nicht erreichbar.");
        if (!Rules.Score && Goals.Any(g=>g is VictoryGoal))
            throw new ArgumentException("Ein Siegziel benötigt die reguläre Wertung.");
        foreach (var e in Events)
            if (e.Tick<0 || e.Tick>=Limit || (uint)e.Unit>=Units.Length || Units[e.Unit].Side!=e.Side ||
                !Reachable(Units[e.Unit],e.Zone) || Events.Count(a=>a.Tick==e.Tick && a.Unit==e.Unit)!=1)
                throw new ArgumentException($"Ungültiger Übungsauftrag in Schritt {e.Tick}.");

        var battle = new Battle(Map,s.Seed,Rules,Units);
        battle.PrepareSections(Sections);
        battle.SetAutonomy(s.Side,s.Level);
        if (Plan!=null) battle.PrepareExercise(this);
        if (s.Source==RunSource.Simulation)
        {
            var scripted = Events.Where(e=>e.Side==s.Side && e.Tick==0).Select(e=>e.Unit).ToHashSet();
            if (!Choices(battle.Observe(s.Side),scripted).GroupBy(c=>c.Unit).Any(g=>g.Count()>1))
                throw new ArgumentException("Keine freie Einheit mit mindestens zwei erreichbaren Zielen.");
        }
        return battle;
    }

    public IReadOnlyList<(int Unit,int Zone)> Choices(BattleView view, IReadOnlySet<int>? busy=null)
    {
        bool delegated = !Rules.Computer || view.Side==Start.Side;
        return new Strategy(view,Start.Opponent ?? Difficulty.Schwer,delegated).Choices(busy).ToArray();
    }
}

public sealed record LessonEntry(string Id, int Version, Func<LessonStart,Lesson> Build, bool AllowsOpponent=true);

public static partial class LessonBook
{
    public const int ReferenceSeed = 1916;
    public const int FirstVariant = 10000;
    public const int FirstSample = FirstVariant+8;
    public static int NextVariant(int seed) => FirstVariant+((seed-FirstVariant)%40+3)%40;
    public const string Sections = "beaumont-abschnitte";
    public static ImmutableArray<LessonEntry> Entries { get; } = [
        new(Sections,1,TwoSections),
        new(Drum,1,Fire,false), new(Line,1,Fire,false), new(Hide,1,Ambush),
        new(Mass,3,Platoons), new(Race,1,Score), new(Route,1,Detour,false),
        new(Leader,1,Relief,false), new(Release,1,Orders,false), new(Aid,1,Medics,false),
        new(Passage,2,MarchPast,false), new(Bounds,1,Leapfrog,false)
    ];

    public static Lesson Open(LessonStart start)
    {
        // A separate bank of simulation-only layouts. Never change the
        // version, records or available challenges in the player's book.
        if (start.Version==2 && start.Source==RunSource.Simulation &&
            start.Mode==LessonMode.Challenge && start.Seed is >=11000 and <11032 && start.Part==0 &&
            (start.Id==Mass && start.Unbound || !start.Unbound &&
                (start.Id==Race || start.Id==Route && start.Opponent==null)))
            return start.Id switch { Mass=>Platoons(start), Race=>Score(start), _=>Detour(start) };
        // Retain the original Serre deployments for recorded runs and training.
        var entry = start is { Id:Mass, Version:1 } ? new LessonEntry(Mass,1,Platoons) :
            start is { Id:Passage, Version:1 } ? new LessonEntry(Passage,1,MarchPast,false) :
            Entries.SingleOrDefault(e=>e.Id==start.Id && e.Version==start.Version)
            ?? throw new ArgumentException($"Unbekannte Übung {start.Id} in Version {start.Version}.");
        bool variable = start.Mode==LessonMode.Challenge;
        if (variable ? start.Seed<FirstVariant : start.Seed!=ReferenceSeed)
            throw new ArgumentException("Startwert passt nicht zur Variante.");
        if (start.Opponent!=null && !entry.AllowsOpponent || start.Unbound && start.Id!=Mass ||
            start.Id!=Sections && start.Part!=0)
            throw new ArgumentException("Diese Übung unterstützt die gewählte Kombination nicht.");
        return entry.Build(start);
    }

    private static Lesson TwoSections(LessonStart start)
    {
        bool variable = start.Mode==LessonMode.Challenge;
        var map = Somme.TrenchMaps[0];
        // Keep both sides and openings together. Never re-use a regression
        // layout in a series, even when the seed wraps to the same geometry.
        int layout = !variable ? 0 : start.Seed<FirstSample
            ? (start.Seed-FirstVariant)/2 : 4+(start.Seed-FirstSample)/2%16;
        int next = variable && layout%2==1 ? 2 : 0;
        int offset = variable ? 1+layout/2 : 0;
        var partition = offset switch
        {
            <=2 => SampleSet.Regression, 9 => SampleSet.Validation, 10 => SampleSet.Test, _ => SampleSet.Training
        };
        var units = ImmutableArray.CreateBuilder<Deployment>();
        foreach (var side in Enum.GetValues<Side>())
        {
            var home = map.Base(side);
            int direction = side==Side.Blue ? 1 : -1;
            units.Add(new(side,home,Kind.HQ));
            units.Add(new(side,home with { Y=home.Y-3 },Kind.Barracks));
            foreach (int i in new[]{1,next})
            {
                var goal = map.Zones[i].Cell;
                var cell = goal with { X=goal.X-direction*(10+offset) };
                if (start.Part==1 && i==1 && side==start.Side)
                    cell = goal;
                units.Add(new(side,cell,Kind.Infantry));
            }
        }
        LessonGoal Goal(int i)
        {
            char label = (char)('A'+i);
            return new SectionGoal(i,$"Graben {label} sichern",
                $"Infanterie wählen, dann Rechtsklick auf {label} oben. Zehn Sekunden allein im Abschnitt bleiben.");
        }
        bool opponent = start.Opponent!=null;
        return new(start,"Zwei Abschnitte",map,new(opponent,!opponent,false,true),units.ToImmutable(),
            [new(),new(start.Part==1 ? start.Side : null),new()],[],[Goal(1),Goal(next)],
            (start.Part==0 ? 90 : 45)*Battle.TicksPerSecond,partition);
    }
}

public sealed partial class Battle
{
    internal void PrepareSections(IReadOnlyList<SectionState> states)
    {
        if (states.Count==0) return;
        if (!Map.TrenchVictory || states.Count!=control.Length ||
            states.Any(s=>s.Blue<0 || s.Gold<0 || s.Owner is Side side && !Enum.IsDefined(side)) ||
            states.Sum(s=>(long)s.Blue)>=VictoryScore || states.Sum(s=>(long)s.Gold)>=VictoryScore)
            throw new ArgumentException("Ungültiger Besitz oder Punktestand der Übung.");
        for (int i=0;i<states.Count;i++)
        {
            control[i] = states[i].Owner;
            points[(int)Side.Blue][i] = states[i].Blue;
            points[(int)Side.Gold][i] = states[i].Gold;
        }
    }
}
