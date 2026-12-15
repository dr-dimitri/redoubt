using System.Text.Json;
using System.Text.Json.Serialization;
using Redoubt;
using static Redoubt.LessonBook;

internal static partial class ExerciseChecks
{
    private static Lesson Sample(string id,Side side,int n) =>
        OpenCase(id,side,LessonMode.Challenge,n,id==Mass,Autonomy.Independent,
            id==Route ? null : Difficulty.Normal,RunSource.Simulation);

    private static readonly JsonSerializerOptions json=new() { Converters={new JsonStringEnumConverter()} };

    // The series reports virtual elapsed time and actual changes of objective.
    // No learning, human records or future exercise state enter the planner.
    internal static void Series(string[] args)
    {
        if (args.Length!=2 || !int.TryParse(args[1],out int seed) || seed<FirstSample || seed>=FirstVariant+40)
        {
            Console.Error.WriteLine("--spielserie Startwert (10008 bis 10039)");
            Environment.ExitCode=2;
            return;
        }
        foreach (var id in new[]{Mass,Race,Route})
        foreach (var side in Enum.GetValues<Side>())
        {
            var lesson=Sample(id,side,seed-FirstVariant);
            var game=new Session(lesson);
            var last=new Dictionary<int,int>();
            var reached=new Dictionary<int,int>();
            int changes=0, idle=0, kept=0;
            var options=lesson.Choices(game.View);
            var units=options.Select(o=>o.Unit).ToHashSet();
            while (!game.Ended)
            {
                game.StepLesson();
                var view=game.View;
                foreach (var p in view.Own.Where(p=>units.Contains(p.Id)))
                {
                    if (p.Duty is { Kind:DutyKind.Zone } duty)
                    {
                        if (last.TryGetValue(p.Id,out int previous))
                        {
                            if (previous!=duty.Zone) changes++;
                            else if (view.Tick%Battle.TicksPerSecond==0) kept++;
                        }
                        last[p.Id]=duty.Zone;
                        if (view.Map.Zones[duty.Zone].Contains(p.Cell)) reached.TryAdd(p.Id,view.Tick);
                    }
                    else if (!p.Directed && p.Target==null) idle++;
                }
            }
            Console.WriteLine(JsonSerializer.Serialize(new { Result=game.Result, Planner="Klassisch",
                ModelDecisions=0, Alternatives=options.Count, Changes=changes, IdleTicks=idle,
                Retained=kept, ArrivalTicks=reached },json));
        }
    }

    private static void DecisionChecks(Side side,TargetEvaluator? model,TextWriter log)
    {
        foreach (var id in new[]{Route,Race})
        {
            var inputs=new List<TargetChoice>();
            foreach (int n in new[]{8,9})
            {
                var round=Sample(id,side,n).Create();
                round.SetTargetEvaluator(side,c=>{ inputs.Add(c); return [..c.Options.Select(o=>0f)]; });
                round.Advance();
            }
            if (id==Route)
                Check(inputs.Count==2 && inputs.All(c=>c.Options[0].TravelTicks!=c.Options[1].TravelTicks),
                    "Longueval · Wegzeiten");
            else
                Check(inputs.Select(c=>c.Options[0].Input[TargetChoice.Features.IndexOf("rival_seconds_left")])
                    .Distinct().Count()==2,"Wettlauf · Restzeit bei geändertem Punktetempo");
        }
        foreach (var id in new[]{Mass,Race,Route})
        {
            var seen=new Dictionary<string,SampleSet>();
            for (int n=0;n<40;n++)
            {
                var lesson=n<8 ? OpenCase(id,side,LessonMode.Challenge,n,id==Mass) : Sample(id,side,n);
                var view=lesson.Create().Observe(side);
                var key=string.Join("/",lesson.Units)+string.Join("/",lesson.Sections)+lesson.Map.Terrain(new(36,13));
                Check(!seen.TryGetValue(key,out var old) || old==lesson.Set,$"Aufteilung {id} {n}");
                seen[key]=lesson.Set;
                if (n<8) continue;
                var choices=lesson.Choices(view);
                Check(choices.All(c=>view.Own.Single(p=>p.Id==c.Unit) is {Kind:Kind.Infantry,PlatoonNumber:null}) &&
                    choices.GroupBy(c=>c.Unit).Any(g=>g.Count()>=2),"Freie Alternativen "+id);
            }
            // Audit the split by layout, without playing or scoring a test case.
            for (int n=0;n<32;n++)
            {
                var lesson=Open(new(id,2,side,11000+n,LessonMode.Challenge,
                    id==Route ? null : Difficulty.Normal,Autonomy.Independent,
                    Source:RunSource.Simulation,Unbound:id==Mass));
                var key=string.Join("/",lesson.Units)+string.Join("/",lesson.Sections)+lesson.Map.Terrain(new(36,13));
                Check(seen.TryAdd(key,lesson.Set) && lesson.Set==(n<24 ? SampleSet.Training :
                    n<28 ? SampleSet.Validation : SampleSet.Test),$"Neue Übungsvarianten {id} {n}");
            }
            Check(seen.Values.Distinct().Count()==4,"Vier Teilmengen");
        }
        foreach (var id in new[]{Drum,Line,Hide,Leader,Release,Aid})
        {
            bool refused=false;
            try { Sample(id,side,8).Create(); } catch (ArgumentException) { refused=true; }
            Check(refused,"Fester Prüffall für Training zugelassen");
        }
        var support=OpenCase(Aid,side,LessonMode.Challenge);
        var medical=support.Create();
        medical.SetAutonomy(side,Autonomy.Independent);
        medical.SetTargetEvaluator(side,_=>throw new Exception("Sanitätsdienst umgeleitet"));
        medical.Advance();
        Check(support.Choices(medical.Observe(side)).Count==0,"Sanitäter oder gebundene Patienten frei");
        var bound=OpenCase(Leader,side,level:Autonomy.Independent);
        var group=bound.Create();
        group.SetTargetEvaluator(side,_=>throw new Exception("Zugmitglied umgeleitet"));
        group.ReplaceOfficer(side,1,6);
        for (int t=0;t<45;t++)
        {
            Check(bound.Choices(group.Observe(side)).Count==0,"Freie Wahl während Übergabe");
            group.Advance();
        }

        // A previous proposal loses its participant on binding, on F2 changes
        // and on restart. Reuse the current session and observation only.
        var orders=OpenCase(Release,side,level:Autonomy.Independent);
        var session=new Session(orders);
        var match=session.Match;
        match.SetTargetEvaluator(side,c=>c.Unit==2 ? throw new Exception("Halt übergangen") :
            model?.Invoke(c) ?? [..c.Options.Select(o=>0f)]);
        var proposal=orders.Choices(session.View).First(c=>c.Unit==2);
        foreach (var level in Enum.GetValues<Autonomy>())
        {
            session.Order([2],OrderKind.Stop);
            match.SetAutonomy(side,level);
            Steps(session,5);
            Check(!orders.Choices(session.View).Contains(proposal) && session.View.Own.Single(p=>p.Id==2).Halted,
                $"Schritt {match.Tick} · Trupp 2 · Stufe {level}");
        }
        session.Restart();
        Check(match!=session.Match && session.View.Tick==0 && orders.Choices(session.View).Contains(proposal),"Neue Sitzung");
        var field=OpenCase(Hide,side);
        var visibleTo=side.Other();
        var hidden=new Session(field);
        hidden.Order([2],OrderKind.Ambush,point:field.Plan!.First);
        Steps(hidden,50);
        Check(hidden.View.Own.Single(p=>p.Id==2).Concealed,"Verborgener Trupp fehlt");
        var original=hidden.Match.Observe(visibleTo);
        // Keep the same IDs and the same observer. Remove the placeholder
        // before tick 1 in the second, otherwise identical world.
        var absent=new Battle(field.Map,field.Start.Seed,field.Rules,
            field.Units.SetItem(2,new(side,new(10,12),Kind.Sandbags)));
        absent.Dismantle(side,2);
        absent.Order(visibleTo,[3],OrderKind.Hold);
        while (absent.Tick<original.Tick)
        {
            if (absent.Tick==9) absent.Order(visibleTo,[3],OrderKind.Advance,point:field.Plan.Second);
            absent.Advance();
        }
        var control=absent.Observe(visibleTo);
        Check(control.Own.SequenceEqual(original.Own) && control.Contacts.SequenceEqual(original.Contacts) &&
            control.Control.SequenceEqual(original.Control) && control.Income==original.Income &&
            control.Tick==original.Tick && control.Supply==original.Supply,"Gleiche öffentliche Ansicht");
        foreach (var game in new[]{absent,hidden.Match})
        {
            game.Add(visibleTo,Kind.Infantry,new(15,13),0);
            game.SetAutonomy(visibleTo,Autonomy.Independent);
        }
        var left=absent.Observe(visibleTo);
        var right=hidden.Match.Observe(visibleTo);
        Check(TargetChecks.Snapshot(left,model:model)==TargetChecks.Snapshot(right,model:model) &&
            field.Choices(left).Count>=2 && field.Choices(left).SequenceEqual(field.Choices(right)) &&
            new Strategy(left,Difficulty.Schwer,true).Plan().SequenceEqual(new Strategy(right,Difficulty.Schwer,true).Plan()),
            "Verborgene Information in der Zielwahl");

        foreach (string id in new[]{Drum,Line})
        {
            var lesson=OpenCase(id,side,level:Autonomy.Independent);
            var variant=lesson with {
                Units=[..lesson.Units,new(side,new(28,16),Kind.Infantry),new(side,new(30,25),Kind.Infantry)],
                Events=[new(8,side,4,0)], Goals=[..lesson.Goals,new Milestone(5,"Serie","")]
            };
            var game=new Session(variant);
            var before=variant.Choices(game.View);
            int calls=0;
            game.Match.SetTargetEvaluator(side,c=>
            {
                Check(c.Unit!=2 && (c.Tick<8 || c.Unit!=4),"Gebundener Trupp im Modell");
                calls++;
                return model?.Invoke(c) ?? [..c.Options.Select(o=>o.Zone==0 ? 1f : 0f)];
            });
            var first=lesson.Plan!.First;
            game.Order([2],id==Drum ? OrderKind.Assault : OrderKind.FireLine,point:first,end:lesson.Plan.Second);
            var accepted=(FireOrder)game.View.Own.Single(p=>p.Id==2).Assignment!;
            game.Attempt!.PreviewStarted();
            game.Select([3],false);
            game.Attempt.PreviewCancelled();
            Steps(game,8);
            int? initial=game.View.Own.Single(p=>p.Id==3).Duty?.Zone;
            Steps(game,1);
            var after=variant.Choices(game.View);
            Check(calls>0 && before.Count==4 && after.Count==2 && after.All(c=>c.Unit==3) &&
                game.View.Own.Single(p=>p.Id==2).Assignment is FireOrder f && f.Group==accepted.Group,"Spezialauftrag geschützt");
            game.Match.SetTargetEvaluator(side,model);
            Steps(game,160);
            var unit=game.View.Own.Single(p=>p.Id==3);
            log.WriteLine($"{id} {side} · Alternativen {before.Count}/{after.Count} · Wechsel {initial!=unit.Duty?.Zone} · Ziel erreicht {game.View.Map.Zones.Any(z=>z.Contains(unit.Cell))}");
        }
    }
}
