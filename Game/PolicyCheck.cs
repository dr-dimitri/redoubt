using Godot;
using Redoubt;
using Redoubt.Inference;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class Lobby
{
    private async Task CheckPolicy()
    {
        try
        {
            await CheckStartSize();
            await TestWindow();
            bool present=OS.GetCmdlineUserArgs().Contains("--modell");
            void Check(bool ok,string reason)
            {
                if (!ok) throw new Exception($"KI-Test · {reason} · {policy.Status}");
            }
            await Capture("KI-Menue");
            Check(LicenseText().Contains("ONNX Runtime 1.23.2"),"Lizenz fehlt");
            Press(Key.F1);
            await Capture("KI-Hilfe");
            Press(Key.F1);
            Check(!policy.Enabled && policy.Reads+policy.Sessions+policy.GpuStarts+policy.Evaluations==0,"Start");
            Click(policyMenu.Toggle.GetGlobalRect().GetCenter());
            await Frame();
            Check(policy.Enabled && (present ? policy.Actual=="CPU" : policy.Actual=="Klassisch" &&
                policy.Reason!=""),"Einschalten");
            policyMenu.DeviceMenu.EmitSignal(OptionButton.SignalName.ItemSelected,(int)Device.Cpu);
            await Capture("KI-Geraet");
            SetMode(1);
            Start();
            await Frame();
            var active=game!;
            active.SetProcess(false);
            Press(Key.Enter);
            if (present) active.Current.Match.SetAutonomy(active.Current.Player,Autonomy.Independent);
            active._Process(Session.StepSeconds);
            var run=active.Current;
            var troop=run.View.Own.First(p=>p.Kind.GroundTroop());
            run.Select([troop.Id],false);
            run.Order([troop.Id],OrderKind.Stop);
            Press(Key.Escape);
            await Frame();
            int tick=run.View.Tick, score=run.View.Score, count=policy.Evaluations;
            Check(run.Match.Paused && active.PausePolicy.Root.Visible && (present ? count>0 : count==0),"Pause");
            await Capture("KI-Pause");
            Click(active.PausePolicy.Toggle.GetGlobalRect().GetCenter());
            Check(!policy.Enabled && active.PausePolicy.DeviceMenu.Disabled && run.View.Tick==tick &&
                run.View.Score==score && run.Selection.SetEquals([troop.Id]) &&
                run.View.Own.Single(p=>p.Id==troop.Id).Halted,"Abschalten");
            Press(Key.Escape);
            for (int i=0;i<20;i++) active._Process(Session.StepSeconds);
            Check(run.View.Tick==tick+20 && policy.Evaluations==count,"Fortsetzung");
            RestartGame();
            Check(run.View.Tick==0 && !policy.Enabled,"Neustart");
            Return();
            await Frame();
            Choose(1);
            Click(policyMenu.Toggle.GetGlobalRect().GetCenter());
            await Frame();
            using var restored=new Policy(typeof(Lobby).Assembly);
            PolicyControls.Load(restored,preferences!);
            Check(restored.Enabled && restored.Preference==Device.Cpu && restored.Actual==policy.Actual,"Speichern");
            Start();
            await Frame();
            Check(game!.PausePolicy.Toggle.Text.EndsWith("Ein"),"Kartenwechsel");
            Return();
            GD.Print($"KI-TEST OK · {policy.Status} · {count} Bewertungen");
            GetTree().Quit();
        }
        catch (Exception e)
        {
            GD.PrintErr(e);
            GetTree().Quit(1);
        }
    }
}
