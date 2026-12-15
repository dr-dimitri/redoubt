using System.Text.Json;
using System.Text.Json.Serialization;
using Redoubt;

internal static class LessonChecks
{
    private static readonly JsonSerializerOptions json = new() { Converters = {new JsonStringEnumConverter()} };

    private static void Check(bool ok,string message)
    {
        if (!ok) throw new Exception("Übungsheft · "+message);
    }

    private static void Reject(Lesson lesson)
    {
        try { _ = new Session(lesson); }
        catch (ArgumentException) { return; }
        throw new Exception("Widersprüchliche Übung angenommen");
    }

    private static Lesson Example(Side side,LessonMode mode=LessonMode.Guided,Difficulty? opponent=null) =>
        LessonBook.Open(new(LessonBook.Sections,1,side,
            mode==LessonMode.Challenge ? LessonBook.FirstVariant : LessonBook.ReferenceSeed,
            mode,opponent,Source:RunSource.Check));

    // Only for automatic runs that expect the clock to advance on every step.
    internal static void StepLesson(this Session session)
    {
        int tick = session.Match.Tick;
        var lesson = session.Attempt!.Lesson;
        session.Step();
        if (session.Match.Tick!=tick+1 || !session.Ended && session.Match.Tick>=lesson.Limit)
            throw new InvalidOperationException($"Übung {lesson.Start} · Stillstand oder Zeitlimit in Schritt {tick}");
    }

    private static LessonResult RunToEnd(Session session)
    {
        while (!session.Ended) session.StepLesson();
        return session.Result!;
    }

    private static Lesson Simulation(Side side,int seed,Difficulty opponent) =>
        LessonBook.Open(new(LessonBook.Sections,1,side,seed,LessonMode.Challenge,opponent,
            Autonomy.Independent,Source:RunSource.Simulation));

    internal static void Series(string[] args)
    {
        int seed = LessonBook.FirstSample;
        var level = Difficulty.Normal;
        if (args.Length>3 || args.Length>1 && (!int.TryParse(args[1],out seed) || seed<LessonBook.FirstSample) ||
            args.Length>2 && (!Enum.TryParse(args[2],true,out level) || !Enum.IsDefined(level)))
        {
            Console.Error.WriteLine($"--uebungslauf [Startwert ab {LessonBook.FirstSample}] [Leicht|Normal|Schwer]");
            Environment.ExitCode = 2;
            return;
        }
        foreach (var side in Enum.GetValues<Side>())
            Console.WriteLine(JsonSerializer.Serialize(RunToEnd(new(Simulation(side,seed,level))),json));
    }

    internal static void Run()
    {
        foreach (var side in Enum.GetValues<Side>())
        {
            var guided = Example(side);
            var session = new Session(guided);
            var run = session.Attempt!;
            Check(run.Hint(side)!="" && run.Hint(side.Other())=="" && session.View.Own.Length==4 &&
                session.View.Own.All(p=>p.Ready(0)) && !session.View.UnlimitedSupply,"Einweisung");
            var ids = session.View.Own.Where(p=>p.Kind==Kind.Infantry).Select(p=>p.Id).ToArray();
            session.Select(ids,false);
            Check(session.StoreGroup(0) && session.SwitchSide() && session.Selection.Count==0 &&
                session.Group(0).Count==0 && session.SwitchSide() && session.RecallGroup(0) &&
                session.Selection.SetEquals(ids) && run.Assisted,"Seitenwechsel");
            session.Match.Paused = true;
            session.Step();
            Check(session.Match.Tick==0 && !session.SwitchSide(),"Pause");
            session.Restart();
            Check(run.State==AttemptState.Restarted && session.Match.Tick==0 && !session.Attempt!.Assisted &&
                session.Group(0).Count==0 && session.Match.Seed==guided.Start.Seed,"Wiederholung");

            var solo = new Session(Example(side,LessonMode.Independent));
            Check(solo.Attempt!.Hint(side)=="" && solo.View.Own.SequenceEqual(session.View.Own),"Start ohne Hilfen");
            foreach (var game in new[]{session,solo})
            {
                game.Order([ids[0]],OrderKind.Capture,1);
                for (int i=0;i<120;i++) game.Step();
                Check(game.Attempt!.Completed==1 && !game.Ended && game.View.Score>0,"Teilerfolg");
                game.Order([ids[1]],OrderKind.Capture,0);
                var result = RunToEnd(game);
                Check(result.State==AttemptState.Solved && result.Completed==2 && result.Inputs==2 &&
                    result.Set==SampleSet.Regression && game.Attempt.Comparable,"Abschluss");
                game.Step();
                Check(game.Result==result && !game.SwitchSide(),"Ende stabil");
            }
            Check(session.View.Own.SequenceEqual(solo.View.Own) && session.View.Tick==solo.View.Tick &&
                session.View.Points.SequenceEqual(solo.View.Points),"unterschiedliche Abläufe");
            Check(guided.RecordKey!=solo.Attempt.Lesson.RecordKey,"Bestzeiten beider Übungsarten vermischt");
            Console.WriteLine($"ÜBUNG {side} · {session.View.Tick} Schritte · {session.View.Score} Punkte");

            session.Restart();
            Check(RunToEnd(session).State==AttemptState.Failed && session.View.Tick==guided.Limit,"Zeitablauf");
            session.Restart();
            session.Abort();
            Check(session.Result!.State==AttemptState.Aborted && session.Ended,"Abbruch");
            var part = new Session(LessonBook.Open(guided.Start with { Part=1 }));
            Check(part.View.Control[1]==side && part.Attempt!.Required==1,"Teilaufgabe");
            part.Order([ids[1]],OrderKind.Capture,0);
            Check(RunToEnd(part).State==AttemptState.Solved && !part.Attempt!.Comparable,"Teilwiederholung");

            var scripted = new Session(guided with { Events=[new(2,side,ids[0],1)] });
            scripted.Step();
            scripted.Step();
            Check(scripted.View.Own.Single(p=>p.Id==ids[0]).Assignment==null,"verfrühtes Ereignis");
            var failed = RunToEnd(scripted);
            Check(failed.State==AttemptState.Failed && failed.Completed==1 && failed.Inputs==0,"Teilziel bei Ablauf");

            var noBot = new Session(Example(side,LessonMode.Challenge));
            Check(noBot.SwitchSide(),"Herausforderung ohne Gegner");
            foreach (var level in Enum.GetValues<Difficulty>())
            {
                var challenge = new Session(Example(side,LessonMode.Challenge,level));
                Check(!challenge.SwitchSide(),"Gegner übernommen");
                challenge.Step();
                Check(challenge.Match.Observe(side.Other()).Own.Any(p=>p.Duty!=null),"Gegner fehlt");
            }
        }

        var fixedCase = Example(Side.Blue);
        var starts = fixedCase.Units;
        Reject(fixedCase with { Units=starts.Add(starts[0]) });
        Reject(fixedCase with { Units=starts.Add(new(Side.Blue,new(-1,5),Kind.Infantry)) });
        Reject(fixedCase with { Units=starts.Add(new(Side.Blue,fixedCase.Map.Headquarters(Side.Blue).Opposite,Kind.Infantry)) });
        Reject(fixedCase with { Units=starts.RemoveAll(u=>u.Side==Side.Blue && u.Kind.Captures()) });
        var corridor = new Scenario("Test","1916","Übung","Blau","Gold",
            "H.A.T...D.Q",
            "..A...*.D..",
            "..A.T.*.D..");
        var open = fixedCase with {Map=corridor,Sections=[],Units=[..corridor.Starts]};
        _ = new Session(open);
        Reject(open with {Units=open.Units.Add(new(Side.Blue,new(4,1),Kind.Barracks))});
        Reject(fixedCase with { Goals=[new SectionGoal(3,"Unbekannt","")] });
        Reject(fixedCase with { Units=starts.Add(new(Side.Blue,starts[2].Cell,Kind.Biplane)) });
        Reject(fixedCase with { Rules=BattleRules.Regular });
        Reject(fixedCase with { Sections=[new(null,300),new(),new()] });
        Reject(fixedCase with { Events=[new(1,Side.Blue,6,0)] });
        Reject(fixedCase with { Events=[new(1,Side.Blue,2,0),new(1,Side.Blue,2,1)] });
        Reject(fixedCase with { Start=fixedCase.Start with {Source=RunSource.Simulation} });
        Reject(Simulation(Side.Blue,LessonBook.FirstVariant,Difficulty.Normal));
        var endgame = new Session(fixedCase with {
            Sections=[new(Side.Blue,299),new(Side.Gold,0,299),new()],
            Rules=new(false,true,true,true)
        });
        var end = RunToEnd(endgame);
        Check(end.Ticks==4 && end.Score==300 && end.RivalScore==300 && end.Outcome=="Unentschieden" &&
            endgame.View.UnlimitedSupply,"vorbereitetes Endspiel");
        var winning = fixedCase with { Sections=[new(Side.Blue,299),new(),new()],
            Goals=[new VictoryGoal("Partie gewinnen","")] };
        Reject(winning with {Rules=BattleRules.FreePractice});
        Check(RunToEnd(new(winning)) is {State:AttemptState.Solved,Outcome:"Sieg",Score:300,Ticks:4},
            "Reguläres Siegziel");

        var sets = new HashSet<SampleSet>();
        for (int i=0;i<40;i++)
        {
            int seed=LessonBook.FirstSample+i;
            var lesson = Simulation(Side.Blue,seed,Difficulty.Normal);
            var mirror = Simulation(Side.Gold,seed,Difficulty.Normal);
            Check(lesson.Set==mirror.Set && lesson.Set==Simulation(Side.Blue,seed^1,Difficulty.Normal).Set &&
                lesson.Set is SampleSet.Training or SampleSet.Validation or SampleSet.Test,"Aufteilung");
            sets.Add(lesson.Set);
            Check(lesson.Set==Simulation(Side.Blue,seed+32,Difficulty.Schwer).Set,"Wiederkehrende Lage");
            var game = new Session(lesson);
            var available = lesson.Choices(game.View);
            Check(available.Count>=4,"Zielauswahl");
            int id = available[0].Unit;
            Check(lesson.Choices(game.View,new HashSet<int>{id}).All(c=>c.Unit!=id),"Gebundener Trupp");
            game.Order([id],OrderKind.Stop);
            Check(lesson.Choices(game.View).All(c=>c.Unit!=id),"Halt übergangen");
            game.Match.SetAutonomy(Side.Blue,Autonomy.Support);
            Check(!lesson.Choices(game.View).Any(),"Delegation unter Stufe 4");
        }
        Check(sets.SetEquals([SampleSet.Training,SampleSet.Validation,SampleSet.Test]),"Fehlende Teilmenge");
        var simulation = Simulation(Side.Gold,LessonBook.FirstSample,Difficulty.Normal);
        Reject(simulation with {Start=simulation.Start with {Level=Autonomy.Support}});
        Reject(simulation with {Start=simulation.Start with {Source=RunSource.Check}});
        Reject(simulation with {Events=[new(0,Side.Gold,6,0),new(0,Side.Gold,7,1)]});
        var battle = new Session(simulation).Match;
        var rival = battle.Observe(Side.Blue);
        Check(simulation.Choices(rival).Any(),"Gegner an F2 gebunden");
        battle.Order(Side.Blue,[2],OrderKind.Capture,1);
        Check(simulation.Choices(battle.Observe(Side.Blue)).All(c=>c.Unit!=2),"Auftrag des Gegners übergangen");
        var own = battle.Observe(Side.Gold);
        var before = simulation.Choices(own);
        Check(before.SequenceEqual(simulation.Choices(new Session(simulation).View)),"Verborgener Auftrag");
        var free = own.Own.First(p=>p.Kind==Kind.Infantry);
        foreach (var bound in new[]{free with {PlatoonNumber=1},free with {Kind=Kind.Officer},
            free with {Kind=Kind.Medic},free with {RepairOrder=5},free with {Assignment=new(OrderKind.Hold)}})
        {
            var view = own with {Own=own.Own.Select(p=>p.Id==free.Id ? bound : p).ToArray()};
            Check(simulation.Choices(view).All(c=>c.Unit!=free.Id),"Gebundener Trupp oder Unterstützer");
        }
        var first = RunToEnd(new(simulation));
        Check(first==RunToEnd(new(simulation)),"Verlauf nicht wiederholbar");
        var player = fixedCase.Start with {Source=RunSource.Player};
        var assisted = new Session(LessonBook.Open(player));
        assisted.Attempt!.Assist();
        assisted.Order([2],OrderKind.Capture,1);
        assisted.Order([3],OrderKind.Capture,0);
        Check(RunToEnd(assisted) is {Set:SampleSet.Human,State:AttemptState.Solved,Assisted:true} &&
            !assisted.Attempt.Comparable,"Versuch mit Hilfe als Bestzeit oder Trainingslauf behandelt");
        var variants = new HashSet<int>();
        int variant = LessonBook.FirstVariant;
        do
        {
            Check(variants.Add(variant),"Schleife bei der Variantenwahl");
            var start = player with {Mode=LessonMode.Challenge,Seed=variant};
            var game = new Session(LessonBook.Open(start));
            Check(game.Result!.Set==SampleSet.Human,"Menschliche Herausforderung als Trainingslauf behandelt");
            var part = new Session(LessonBook.Open(start with {Part=1}));
            Check(part.View.Control[1]==start.Side,"Vorbereiteter Abschnitt fehlt");
            variant = LessonBook.NextVariant(variant);
        } while (variant!=LessonBook.FirstVariant);
        Check(variants.Count==40,"Nicht alle Startwerte im Menü erreichbar");
        Console.WriteLine("Übungsheft, Zielwahl, Wertung und getrennte Serien bestanden.");
    }
}
