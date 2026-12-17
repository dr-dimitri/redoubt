using Redoubt;
using static Redoubt.LessonBook;

internal static partial class ExerciseChecks
{
    private static void BoundingExercise(Side side)
    {
        var lesson=OpenCase(Bounds,side);
        var variants=Enumerable.Range(0,40).Select(n=>OpenCase(Bounds,side,LessonMode.Challenge,n)).ToArray();
        Check(lesson.RecordKey!=OpenCase(Passage,side).RecordKey &&
            variants.Select(l=>string.Join("|",l.Units)).Distinct().Count()==40 &&
            variants.GroupBy(l=>MarchName(l.Start)).Count(g=>g.Count()==8)==5,
            "Fünf unterschiedliche Lagen für den Sprungwechsel");
        for (int i=0;i<40;i+=5)
        {
            var early=variants[i];
            var late=variants[i+4];
            Check(OtherBalloonSetup(early.Start)==late.Start && OtherBalloonSetup(late.Start)==early.Start &&
                OtherBalloonSetup(variants[i+1].Start)==null && early.Plan!.First==late.Plan!.First &&
                early.Units.Where(u=>u.Kind!=Kind.Balloon).SequenceEqual(late.Units) &&
                early.Create().Observe(side).Contacts.Count(p=>p.Kind==Kind.Infantry)==2 &&
                !late.Create().Observe(side).Contacts.Any(p=>p.Kind==Kind.Infantry),
                "Frühe und späte Sicht auf dieselben Posten");
        }
        Check(OtherBalloonSetup(lesson.Start)==variants[4].Start,"Vergleich nach der geführten Übung");
        foreach (var level in Enum.GetValues<Autonomy>())
        {
            var late=OpenCase(Bounds,side,LessonMode.Challenge,34,level:level);
            foreach (var tactic in new[]{MarchTactic.Flexible,MarchTactic.Objective})
            {
                var result=MarchReport.Reference(late,tactic);
                Check(result is { State:AttemptState.Solved,Inputs:1,
                    March: { Detours:>0,AutomaticBounds:>0,Handoffs:0 } },
                    $"Später Kontakt am schrägen Anmarsch · {side} · {level} · {tactic}");
            }
        }

        foreach (var tactic in new[]{MarchTactic.Flexible,MarchTactic.Objective,MarchTactic.Bounding})
        {
            int steps=0, jumps=0, exchanges=0;
            MarchBound? previous=null;
            void Record(BattleView view)
            {
                var group=view.Platoons.Single();
                Check(group.Tactic==tactic && group.Order?.Goal==lesson.Plan!.First,"Marschauftrag geändert");
                if (group.Bound is { } current)
                {
                    steps++;
                    if (current.Started==view.Tick)
                    {
                        jumps++;
                        if (previous!=null)
                        {
                            exchanges++;
                            Check(current.Moving.SequenceEqual(previous.Covering) &&
                                current.Covering.SequenceEqual(previous.Moving),"Wechsel ohne Ablösung");
                        }
                    }
                }
                previous=group.Bound;
            }
            var trial=MarchReport.Reference(lesson,tactic,Record);
            bool automatic=tactic!=MarchTactic.Bounding;
            Check(trial is { State:AttemptState.Solved,Inputs:1,March: { Handoffs:>=2 } m } &&
                m.Bounds==jumps && m.Handoffs==exchanges && m.BoundTicks==steps &&
                m.CompletedBounds>=exchanges && m.CompletedBounds<=jumps &&
                m.AutomaticBounds==(automatic ? jumps : 0) &&
                m.FirstBoundReason==(automatic ? "Verteidigtes Ziel" : null) &&
                trial==MarchReport.Reference(lesson,tactic),"Sprungfolge und unabhängige Wertung · "+trial);
        }

        var game=new Session(lesson);
        game.Order([2],OrderKind.Advance,point:lesson.Plan!.First);
        game.Step();
        var bound=game.View.Platoons.Single().Bound!;
        game.Order([bound.Moving[0]],OrderKind.Stop);
        game.Step();
        Check(game.Attempt!.March is { CompletedBounds:0,Handoffs:0 } &&
            game.View.Own.Single(p=>p.Id==bound.Moving[0]).Halted,
            "Ein abgebrochener Sprung gilt nicht als angekommen");
        game.Restart();
        Steps(game,lesson.Limit);
        Check(game.Result is { State:AttemptState.Failed,March: { OrderTicks:null,Bounds:0,BoundTicks:0 } },
            "Neustart ohne Marschbefehl");
    }
}
