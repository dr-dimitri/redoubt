using Godot;
using Redoubt;
using System;
using System.Linq;
using System.Threading.Tasks;
using Side = Redoubt.Side;

public partial class Main
{
    internal Vector2 DialogButton(string title) =>
        actions.GetChildren().OfType<Button>().Single(b=>b.Text==title).GetGlobalRect().GetCenter();
}

public partial class Lobby
{
    private async Task CheckLessonBook()
    {
        void Pick(Button button) => Click(button.GetGlobalRect().GetCenter());
        void Check(bool ok,string what)
        {
            if (!ok) throw new Exception($"Übungsheft · {what} · {lessonMode} · {side}");
        }
        async Task<Main> Begin()
        {
            Pick(start);
            await Frame();
            var active = game ?? throw new Exception("Übungsheft nicht gestartet");
            active.SetProcess(false);
            Check(active.Current.Attempt!=null && active.Current.Match.Paused,"Einweisung");
            Press(Key.Enter);
            Check(!active.Current.Match.Paused,"Start");
            return active;
        }
        async Task Leave(Main active)
        {
            if (!active.Current.Ended) Press(Key.Escape);
            await Frame();
            Click(active.DialogButton("Zur Auswahl"));
            await Frame();
            Check(game==null && book,"Rückkehr");
        }

        Pick(exercise);
        Pick(practiceModes[1]);
        Pick(autonomy[(int)Autonomy.Support]);
        Pick(sides[0]);
        await Frame();
        if (OS.GetCmdlineUserArgs().Contains("--bestzeit-pruefen"))
            Check(bestTicks==187,"Gespeicherte Zeit beim erneuten Start");
        await Capture("Heft");
        foreach (var mode in new[]{LessonMode.Guided,LessonMode.Independent})
        {
            Pick(lessonModes[(int)mode]);
            Pick(sides[(int)mode]);
            var active = await Begin();
            var session = active.Current;
            var run = session.Attempt!;
            Check((run.Hint(side)!="")==(mode==LessonMode.Guided),"Hinweise");
            Press(Key.F1);
            active._Process(1);
            Check(reference.Visible && session.Match.Tick==0,"Hilfe");
            Press(Key.Escape);
            Press(Key.F2);
            active._Process(1);
            Check(active.AutonomyOpen && session.Match.Tick==0,"Autonomie");
            Press(Key.Key2);
            Check(!active.AutonomyOpen && run.Assisted && session.View.DefaultAutonomy==Autonomy.Protection,
                "Vorgabe ändern");
            Press(Key.F3);
            Check(session.Player!=side && run.Hint(session.Player)=="","Perspektive");
            Click(active.SideButton.GetCenter());
            Click(active.SlowButton.GetCenter());
            active._Process(1);
            Check(session.Player==side && session.Match.Tick==2 && run.Assisted,"Zeitlupe");
            Press(Key.Space);
            active._Process(1);
            Check(session.Match.Tick==2,"Pause");
            Press(Key.R);
            Check(run.State==AttemptState.Restarted && session.Match.Tick==0 &&
                session.View.DefaultAutonomy==Autonomy.Support && !session.Attempt!.Assisted,"Neustart");
            await Frame();

            // Use real selections and the objective buttons. A second session
            // receives the same commands without rendering or input events.
            var referenceRun = new Session(SelectedLesson);
            var ids = session.View.Own.Where(p=>p.Kind==Kind.Infantry).Select(p=>p.Id).ToArray();
            for (int step=0;step<2;step++)
            {
                var cell = session.View.Own.Single(p=>p.Id==ids[step]).Cell;
                Click(active.Screen(cell));
                Check(session.Selection.SetEquals([ids[step]]),$"Auswahl {cell}");
                Click(active.ZoneBadge(1-step),MouseButton.Right);
                referenceRun.Order([ids[step]],OrderKind.Capture,1-step);
                active._Process(30);
                for (int i=0;i<120;i++) referenceRun.Step();
                Check(session.Result==referenceRun.Result && session.View.Own.SequenceEqual(referenceRun.View.Own) &&
                    session.View.Control.SequenceEqual(referenceRun.View.Control) &&
                    session.View.Points.SequenceEqual(referenceRun.View.Points),$"Abweichung nach Ziel {step+1}");
                if (step==0)
                {
                    Check(session.Attempt!.Completed==1 && !session.Ended,"Zwischenstand");
                    await Capture("Heft-"+mode);
                }
            }
            Check(session.Attempt!.State==AttemptState.Solved && session.Attempt.Inputs==2 &&
                LessonRecords.Read(SelectedLesson)==session.View.Tick,"Ergebnis und Speicherung");
            GD.Print($"HEFT {side} · {session.View.Tick} Schritte · {session.View.Score} Punkte");
            await Frame();
            await Capture("Heft-Ergebnis-"+mode);
            Click(active.DialogButton("Nur Ziel 2"));
            await Frame();
            Check(active.Current.Attempt!.Required==1 && active.Current.View.Control[1]==side,"Teilaufgabe");
            Press(Key.Enter);
            active._Process(46);
            Check(active.Current.Attempt.State==AttemptState.Failed,"Zeitablauf");
            await Leave(active);
        }
        Pick(lessonModes[2]);
        Pick(nextVariant);
        await Frame();
        await Capture("Heft-Herausforderung");
        for (int i=0;i<opponents.Length;i++)
        {
            // Compare the opponent profiles on the same regression layout.
            variant = LessonBook.NextVariant(LessonBook.FirstVariant);
            Pick(opponents[i]);
            var active = await Begin();
            var session = active.Current;
            Press(Key.F3);
            Check((session.Player!=side)==(i==0),"Seitenwechsel in Herausforderung");
            if (i>0)
            {
                Press(Key.F2);
                Press(Key.Key4);
                Check(session.Difficulty==(Difficulty)(i-1) && session.View.DefaultAutonomy==Autonomy.Independent,
                    "Gegnerprofil und eigene Stufe");
            }
            active._Process(1);
            Press(Key.Escape);
            await Frame();
            Click(active.DialogButton("Neue Lage"));
            await Frame();
            Check(active.Current.Match.Seed!=session.Match.Seed && active.Current.Match.Paused,"Variante");
            Press(Key.Enter);
            await Leave(active);
        }
        Pick(practiceModes[0]);
        Pick(sides[0]);
        Pick(modes[0]);
        GD.Print("ÜBUNGSHEFT OK");
    }
}
