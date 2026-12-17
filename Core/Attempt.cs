using System.Text.Json.Serialization;

namespace Redoubt;

public sealed record LessonResult(LessonStart Start, string Map, string Rules, string Opening,
    SampleSet Set, AttemptState State, int Ticks, int Completed, int Required,
    int Losses, int Inputs, bool Assisted, int Score, int RivalScore, string Outcome)
{
    public string Report { get; init; }="";
    public InputCounts Counts { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public MarchReport? March { get; init; }
}

public readonly record struct InputCounts(int Single,int Group,int Platoon,int Management,int Training,int Rejected);

// A run belongs to the starting side, even when the player inspects the other side.
// Never pass goals, scripted orders, evaluation or future events to Strategy.
public sealed partial class Attempt(Lesson lesson)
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
    public void Input(bool training=false,bool rejected=false)
    {
        if (Ended) return;
        Inputs++;
        Counts=rejected ? Counts with { Rejected=Counts.Rejected+1 } :
            training ? Counts with { Training=Counts.Training+1 } :
            Counts with { Management=Counts.Management+1 };
    }
    internal void Stop(AttemptState reason)
    {
        if (!Ended) State = reason;
    }

    internal void Prepare(Battle battle)
    {
        if (Lesson.Plan!=null) PrepareStep(battle);
        foreach (var e in Lesson.Events)
            if (e.Tick==battle.Tick && battle.Observe(e.Side).Own.Any(p=>p.Id==e.Unit && p.Ready(battle.Tick)))
                battle.Order(e.Side,[e.Unit],OrderKind.Capture,zone:e.Zone);
    }

    internal void Evaluate(BattleView view,Battle battle)
    {
        Losses += view.Impacts.Count(i=>i.Loss==view.Side && i.Victim is Kind kind && kind.GroundTroop());
        if (Lesson.Plan!=null)
        {
            ObserveExercise(view,battle);
            if (Failure!="") { State=AttemptState.Failed; return; }
            Completed=0; // A lost section or cancelled booking can reopen a milestone.
        }
        while (Completed<Required && Lesson.Goals[Current].Met(view,stage))
            Completed++;
        if (Completed==Required)
            State = AttemptState.Solved;
        else if (view.Tick>=Lesson.Limit || view.Finished)
            State = AttemptState.Failed;
    }

    internal LessonResult Result(BattleView view) => new(Lesson.Start,view.Map.Name,Lesson.RuleName,
        view.EarlySpecialists ? "Früh" : "Spät",Lesson.Set,State,view.Tick,Completed,Required,
        Losses,Inputs,Assisted,view.Score,view.RivalScore,view.Outcome) { Report=Report, Counts=Counts, March=March };
}
