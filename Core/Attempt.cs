namespace Redoubt;

public sealed record LessonResult(LessonStart Start, string Map, string Rules, string Opening,
    SampleSet Set, AttemptState State, int Ticks, int Completed, int Required,
    int Losses, int Inputs, bool Assisted, int Score, int RivalScore, string Outcome);

// A run belongs to the starting side, even when the player inspects the other side.
// Never pass goals, scripted orders, evaluation or future events to Strategy.
public sealed class Attempt(Lesson lesson)
{
    public Lesson Lesson { get; } = lesson;
    public AttemptState State { get; private set; }
    public int Completed { get; private set; }
    public int Required => Lesson.Goals.Length-Lesson.Start.Part;
    public int Current => Math.Min(Lesson.Start.Part+Completed,Lesson.Goals.Length-1);
    public int Losses { get; private set; }
    public int Inputs { get; private set; }
    public bool Assisted { get; private set; }
    public bool Ended => State!=AttemptState.Running;
    public bool Comparable => State==AttemptState.Solved && !Assisted && Lesson.Start.Part==0;
    public string Hint(Side side) => !Ended && side==Lesson.Start.Side &&
        Lesson.Start.Mode==LessonMode.Guided ? Lesson.Goals[Current].Hint : "";

    public void Assist() { if (!Ended) Assisted=true; }
    public void Input() { if (!Ended) Inputs++; }
    internal void Stop(AttemptState reason)
    {
        if (!Ended) State = reason;
    }

    internal void Prepare(Battle battle)
    {
        foreach (var e in Lesson.Events)
            if (e.Tick==battle.Tick && battle.Observe(e.Side).Own.Any(p=>p.Id==e.Unit && p.Ready(battle.Tick)))
                battle.Order(e.Side,[e.Unit],OrderKind.Capture,zone:e.Zone);
    }

    internal void Evaluate(BattleView view)
    {
        Losses += view.Impacts.Count(i=>i.Loss==view.Side && i.Victim is Kind kind && kind.GroundTroop());
        while (Completed<Required && Lesson.Goals[Current].Met(view))
            Completed++;
        if (Completed==Required)
            State = AttemptState.Solved;
        else if (view.Tick>=Lesson.Limit || view.Finished)
            State = AttemptState.Failed;
    }

    internal LessonResult Result(BattleView view) => new(Lesson.Start,view.Map.Name,Lesson.RuleName,
        view.EarlySpecialists ? "Früh" : "Spät",Lesson.Set,State,view.Tick,Completed,Required,
        Losses,Inputs,Assisted,view.Score,view.RivalScore,view.Outcome);
}
