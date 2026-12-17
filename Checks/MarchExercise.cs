using Redoubt;
using static Redoubt.LessonBook;

internal static partial class ExerciseChecks
{
    private static void MarchExercise(Side side)
    {
        var lesson=OpenCase(Passage,side);
        var old=Open(lesson.Start with { Version=1 });
        Check(lesson.Start.Version==2 && old.RecordKey!=lesson.RecordKey &&
            lesson.Units.SequenceEqual(old.Units) && Play(new(old),false).March==null,"Alter Marsch und Bestzeit");
        var layouts=Enumerable.Range(0,40).Select(n=>OpenCase(Passage,side,LessonMode.Challenge,n)).ToArray();
        Check(layouts.Select(l=>string.Join("|",l.Units)).Distinct().Count()==40 &&
            layouts.All(l=>l.Plan!.First.Distance(l.Units[2].Cell)==23) &&
            layouts.Count(l=>l.Units.Any(p=>p.Kind==Kind.Nest))==10,"Vier Gruppen mit zehn Marschlagen");
        for (int i=0;i<10;i++)
        {
            var original=Open(layouts[i].Start with { Version=1 });
            Check(original.Units.SequenceEqual(layouts[i*4].Units),"Ursprüngliche Marschbahn "+i);
        }

        var actions=new List<MarchAction>();
        var approach=MarchReport.Reference(layouts[3],MarchTactic.Flexible,view=>
        {
            var group=view.Platoons.Single();
            Check(group.Order?.Goal==layouts[3].Plan!.First && group.Tactic==MarchTactic.Flexible &&
                (group.Bound==null || group is { Screen:null,Contact:null }),"Überlagerte Aufträge am verteidigten Ziel");
            if (group.Decision is { Choice.Action:var action } && (actions.Count==0 || actions[^1]!=action))
                actions.Add(action);
        });
        Check(approach is { State:AttemptState.Solved,Inputs:1,March: { Sent:1,Returned:1,Bounds:>0 } } &&
            actions.IndexOf(MarchAction.Screen)>=0 && actions.IndexOf(MarchAction.Bypass)>actions.IndexOf(MarchAction.Screen) &&
            actions.IndexOf(MarchAction.Regroup)>actions.IndexOf(MarchAction.Bypass) &&
            actions.IndexOf(MarchAction.Bounding)>actions.IndexOf(MarchAction.Regroup),
            "Neubewertung beim Marsch zu Punkt 1 · "+string.Join(", ",actions));

        var player=lesson with { Start=lesson.Start with { Source=RunSource.Player } };
        var game=new Session(player);
        var closed=MarchReport.Reference(player,MarchTactic.Closed);
        var flexible=MarchReport.Reference(player,MarchTactic.Flexible);
        Check(closed is { State:AttemptState.Solved,Inputs:1,March: { Sent:0,Returned:0,ReturnLabel:"–",AtGoal:>=6 } } &&
            flexible is { State:AttemptState.Solved,Inputs:1,March: { Sent:1,Returned:1,Screens:1,Detours:1,Strength:>0 and <1 } } &&
            closed.Start==lesson.Start && flexible.Start==lesson.Start && flexible.Set==SampleSet.Regression &&
            flexible==MarchReport.Reference(player,MarchTactic.Flexible) &&
            game.Match.Tick==0 && game.Attempt!.Inputs==0 && game.Result!.Set==SampleSet.Human,
            "Unabhängige Referenzen aus derselben Lage");
        var goal=lesson.Plan!.First;
        void March() => game.Order([2],OrderKind.Advance,point:goal);
        Steps(game,4);
        Check(game.Attempt!.March is { OrderTicks:null,Strength:1 },"Warten vor dem Auftrag");
        March();
        game.Step();
        March();
        game.Step();
        Check(game.Attempt.March!.OrderTicks==2,"Erneuter Befehl setzt die Uhr zurück");
        game.Restart();
        Check(game.Attempt!.March==null,"Alte Marschwertung nach Neustart");
        March();
        for (int i=0;i<32 && game.View.Platoons.Single().Screen==null;i++) game.Step();
        var detail=game.View.Platoons.Single().Screen!.Detail.Single();
        Check(game.Attempt.March is { Sent:1,Returned:0 },"Sicherung eingeteilt");
        game.Order([detail],OrderKind.Stop);
        game.Step();
        Check(game.View.Platoons.Single().Screen==null && game.Attempt.March is { Sent:1,Returned:0 },
            "Einzelbefehl als Wiederanschluss gewertet");
        Check(game.Match.SetTactic(side,1,MarchTactic.Closed)==null,"Taktik wechseln");
        game.Step();
        Check(game.Attempt.March!.Tactic=="Gewechselt","Wechsel im Einsatz");
        game.Restart();
        March();
        Steps(game,lesson.Limit);
        Check(game.Result!.March==flexible.March &&
            game.Result.March!.Health==game.View.Own.Where(p=>p.Kind==Kind.Infantry).Sum(p=>p.Health),
            "Kampfkraft und Wiederanschluss im Spiel");
        game.Restart();
        var post=lesson.Units.Single(p=>p.Side!=side && p.Kind==Kind.Infantry).Cell;
        var behind=post with { X=post.X+(side==Side.Blue ? 3 : -3) };
        game.Order([2],OrderKind.Advance,point:behind);
        for (int i=0;i<32 && game.View.Platoons.Single().Bound==null;i++) game.Step();
        Check(game.View.Platoons.Single() is { Tactic:MarchTactic.Flexible, Bound.Number:1,
            Decision.Reason:"Verteidigtes Ziel" } && game.Attempt!.March is { Bounds:1,Sent:0 },
            "Übung mit verteidigtem Zwischenziel · "+game.View.Platoons.Single());
        March();
        Steps(game,lesson.Limit);
        Check(game.Result!.March is { Tactic:"Flexibel",Bounds:>=1 },"Automatischer Sprung als Taktikwechsel gezählt");
        game.Restart();
        game.Match.Add(side,Kind.Infantry,goal,0);
        int extra=game.View.Own.Single(p=>p.Cell==goal).Id;
        Check(game.Match.Detach(side,1,[3,4,5])==null && game.Match.Enlist(side,[2,extra])==null,"Ersatz im Zug");
        game.Step();
        Check(game.Result is { State:AttemptState.Failed,March: { AtGoal:0,Strength:1,OrderTicks:null } },
            "Zusätzlicher Trupp ersetzt ein Übungsziel");
    }
}
