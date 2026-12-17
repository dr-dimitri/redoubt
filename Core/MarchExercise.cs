namespace Redoubt;

public sealed record MarchReport(string Tactic,int? OrderTicks,int AtGoal,int Health,int Detours,int Screens,int Sent,int Returned)
{
    public const int Squads=8;
    public static int FullHealth => Squads*Kind.Infantry.Info().Health;
    public double Strength => (double)Health/FullHealth;
    public string ReturnLabel => Sent==0 ? "–" : $"{Returned}/{Sent}";
    public int Bounds { get; init; }
    public int Handoffs { get; init; }
    public int AutomaticBounds { get; init; }
    public int CompletedBounds { get; init; }
    public int BoundTicks { get; init; }
    public string? FirstBoundReason { get; init; }

    public string Maneuvers()
    {
        string contacts=$"Umwege {Detours} · Sicherungen {Screens}";
        string jumps=$"Sprünge {Bounds} · Wechsel {Handoffs}";
        if (Bounds==0) return contacts;
        return Detours+Screens==0 ? jumps : $"{contacts} · {jumps}";
    }

    // Both the results screen and the balance series use the same single
    // order from tick zero. Each trial owns its clock, formation and RNG.
    public static LessonResult Reference(Lesson lesson,MarchTactic tactic,Action<BattleView>? observe=null)
    {
        if (lesson.Start is not ({ Id:LessonBook.Passage,Version:2 } or { Id:LessonBook.Bounds,Version:1 }) ||
            lesson.Plan==null)
            throw new ArgumentException("Der Zugvergleich benötigt die Marschübung.",nameof(lesson));
        var game=new Session(lesson with { Start=lesson.Start with { Source=RunSource.Check } });
        if (game.Match.SetTactic(game.Player,1,tactic) is string error)
            throw new ArgumentException(error,nameof(tactic));
        game.Order([2],OrderKind.Advance,point:lesson.Plan.First);
        while (!game.Ended)
        {
            game.Step();
            observe?.Invoke(game.View);
        }
        return game.Result!;
    }
}

public sealed partial class Attempt
{
    public MarchReport? March { get; private set; }
    private int? orderedAt;
    private string? marchTactic;
    private int detours, screens, sent, returned, bounds, handoffs;
    private int automaticBounds, completedBounds, boundTicks, lastArrival;
    private string? firstBoundReason;

    private bool MarchOrdered(Platoon group) =>
        group.Order is { Task:Mission.Position } job && job.Goal==Plan.First;

    private void ObserveMarch(int tick,Side side,Platoon before,Platoon after)
    {
        if (side!=Start.Side || after.Leader!=2) return;
        if (MarchOrdered(after)) orderedAt??=tick-1;
        if (orderedAt!=null)
        {
            marchTactic??=after.TacticLabel;
            if (marchTactic!=after.TacticLabel) marchTactic="Gewechselt";
        }
        if (after.Contact is { } contact && contact.Started==tick)
        {
            if (contact.Bypass) detours++;
            else
            {
                screens++;
                sent+=contact.Detail.Length;
            }
        }
        if (before.Screen is { } previous)
            returned+=previous.Detail.Length-(after.Screen?.Detail.Length ?? 0);
        if (after.Bound is { } bound)
        {
            boundTicks++;
            if (bound.Started!=tick) return;
            bounds++;
            if (bound.Number>1) handoffs++;
            if (after.Decision is { Choice.Action:MarchAction.Bounding } choice)
            {
                automaticBounds++;
                firstBoundReason??=choice.Reason;
            }
        }
    }

    private void MarchPast(BattleView view)
    {
        var platoon=view.Platoons.FirstOrDefault(g=>g.Leader==2);
        bool legacy=Start is { Id:LessonBook.Passage,Version:1 };
        // Only the original infantry contributes. A new recruit does not
        // restore lost health or take a missing squad's place at the marker.
        int health=0, members=0, near=0;
        foreach (var p in view.Own)
        {
            if (p.Id==2 || !p.Kind.GroundTroop() || !legacy && p.Id>=3+MarchReport.Squads) continue;
            health+=p.Health;
            if (p.PlatoonNumber!=(platoon?.Number ?? 1)) continue;
            members++;
            if (p.Cell.Within(Plan.First,Platoon.Radius)) near++;
        }
        if (!legacy)
        {
            // Count arrival after movement, even if a new order cancels
            // the handoff before the next tick. A casualty is no arrival.
            if (platoon?.Bound is { } bound && bound.Started!=lastArrival &&
                bound.AtPosts(view.Own.Single(p=>p.Id==2),view.Members(platoon.Number)))
            {
                completedBounds++;
                lastArrival=bound.Started;
            }
            March=new(marchTactic ?? "Kein Auftrag",view.Tick-orderedAt,near,health,detours,screens,sent,returned)
            {
                Bounds=bounds,Handoffs=handoffs,AutomaticBounds=automaticBounds,
                CompletedBounds=completedBounds,BoundTicks=boundTicks,FirstBoundReason=firstBoundReason
            };
            string detail=March.Maneuvers()+(sent>0 ? $" · Zurück {March.ReturnLabel}" : "");
            Report=$"{March.Tactic} · {near}/8 am Ziel · Kampfkraft {March.Strength:P1}\n{detail}";
        }
        if (platoon==null || members<6)
        {
            Fail(platoon==null ? "Der Offizier fehlt." : "Weniger als sechs Trupps im Zug.");
            return;
        }
        bool arrived=near>=6 && platoon.Screen==null && view.Own.Single(p=>p.Id==2).Cell==Plan.First;
        stage=!MarchOrdered(platoon) ? 0 : arrived ? 2 : 1;
        Status=$"{platoon.Status(view)} · {near}/8 am Ziel";
        if (legacy)
            Report=$"{platoon.TacticLabel} · {near}/8 am Ziel\nUmgangen {detours} · Sicherungen {screens}";
    }
}
