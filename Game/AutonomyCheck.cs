using Godot;
using Redoubt;
using System;
using System.Linq;
using System.Threading.Tasks;
using Side = Redoubt.Side;

public partial class Lobby
{
    private async Task CheckTrenchMatch(int mapIndex, Side player, Difficulty level)
    {
        await Frame();
        Click(places[mapIndex].GetGlobalRect().GetCenter());
        Click(sides[(int)player].GetGlobalRect().GetCenter());
        Click(levels[(int)level].GetGlobalRect().GetCenter());
        Click(modes[1].GetGlobalRect().GetCenter());
        Click(autonomy[(int)Autonomy.Independent].GetGlobalRect().GetCenter());
        bool capture = player == Side.Blue && level == Difficulty.Leicht;
        if (capture) await Capture($"{Map.Name}-Grabenmenü");
        Click(start.GetGlobalRect().GetCenter());
        await Frame();
        var active = game ?? throw new Exception("Grabenherrschaft fehlt");
        active.SetProcess(false);
        var match = active.Current;
        var map = Somme.TrenchMaps[mapIndex];
        if (active.Location!=map || match.Player!=player || match.Difficulty!=level ||
            match.View.DefaultAutonomy!=Autonomy.Independent || !match.Match.Paused)
            throw new Exception("Grabenherrschaft mit falschen Einstellungen");
        if (capture) await Capture($"{map.Name}-Grabenstart");
        Press(Key.Enter);
        await Frame();
        bool recruit = level == Difficulty.Leicht;
        if (recruit)
        {
            CheckInfantrySwitch(active);
            await CheckAutonomy(active,capture);
            var args = OS.GetCmdlineUserArgs();
            if (capture && map.IsVillage && args.Contains("--grabenfilm") &&
                args.FirstOrDefault(a=>a.StartsWith("--aufnahme=")) is string path)
                await RecordTakeover(active,path.Split('=',2)[1]+"/Einnahme");
            OrderReinforcements(active);
        }

        // Check a player-managed queue as well as an unattended economy.
        // Neither headquarters may fall, even if left entirely undefended.
        bool progress = false, simultaneous=false;
        var owners=match.View.Control;
        for (int second=0; second<600 && !match.Match.Finished; second++)
        {
            active._Process(1);
            var current=match.View;
            for (int i=0;i<current.Control.Length;i++)
            {
                var state=current.Captures[i];
                string seconds=state.Contested || state.Claimant==null ? "" :
                    $"{(state.Claimant==player ? "Du" : "Gegner")} {10-state.Ticks/Battle.TicksPerSecond} s";
                Require(active.Countdown(i)==seconds,"Kopfleiste "+map.Name+" "+i);
                if (current.Control[i]!=owners[i])
                    GD.Print($"BESITZ {map.Name} {player} {level} {(char)('A'+i)} {current.Control[i]} {current.Tick}");
            }
            owners=current.Control;
            if (recruit && !simultaneous && active.Countdown(0)!="" && active.Countdown(2)!="")
            {
                simultaneous=true;
                await Capture($"{map.Name}-{player}-AC",true);
            }
            if (capture && !progress)
            {
                int index = Array.FindIndex(match.View.Captures,c=>c.Ticks>=16);
                if (index>=0)
                {
                    progress = true;
                    await Capture($"{map.Name}-Grabenziele",true);
                    Click(active.ZoneBadge(index));
                    active._Process(.25);
                    await Capture($"{map.Name}-Einnahme",true);
                }
            }
            if (second%20==0) await Frame();
        }
        await Frame();
        var end = match.View;
        if (!end.Finished || Math.Max(end.Score,end.RivalScore)<Battle.VictoryScore ||
            end.Own.Concat(end.Contacts).Count(p=>p.Kind==Kind.HQ && p.Health==p.Stats.Health)!=2 ||
            recruit && end.Outcome!="Sieg" || !recruit && (end.Outcome!="Niederlage" ||
            end.Own.Any(p=>p.Kind!=Kind.HQ && !p.Kind.GroundTroop()) || end.Training.Count>0))
            throw new Exception($"Fehler im Punktespiel {map.Name} {player} {level} {end.Score}/{end.RivalScore}");
        GD.Print($"GRABENHERRSCHAFT {map.Name} {player} {level} {end.Outcome} {end.Score}/{end.RivalScore}");
        if (capture) await Capture($"{map.Name}-Punkte");
        Press(Key.Enter);
        await Frame();
        if (match.View.Score!=0 || match.View.RivalScore!=0 || match.View.Control.Any(side=>side!=null) ||
            match.View.DefaultAutonomy!=Autonomy.Independent || match.View.Tick!=0)
            throw new Exception("Neustart der Grabenherrschaft");
        Press(Key.Escape);
        await Frame();
        Press(Key.Tab);
        Press(Key.Tab);
        Press(Key.Enter);
        await Frame();
        if (game!=null || !trenches || defaultAutonomy!=Autonomy.Independent)
            throw new Exception("Rückkehr zur Grabenherrschaft");
    }

    // Record an actual capture from the first moment of occupation. F2
    // must freeze the countdown while the menu is on screen.
    private async Task RecordTakeover(Main active,string output)
    {
        System.IO.Directory.CreateDirectory(output);
        OrderReinforcements(active);
        var match = active.Current;
        int zone = -1;
        for (int tick=0; tick<80*Battle.TicksPerSecond && zone<0; tick++)
        {
            active._Process(Session.StepSeconds);
            zone = Array.FindIndex(match.View.Captures,c=>c.Claimant==match.Player);
        }
        if (zone<0) throw new Exception("Keine laufende Einnahme für die Aufnahme");
        int pausedAt = 0;
        for (int frame=0; frame<540; frame++)
        {
            if (frame==30)
            {
                Press(Key.F2);
                pausedAt = match.View.Tick;
            }
            if (frame==150)
            {
                if (!active.AutonomyOpen || match.View.Tick!=pausedAt)
                    throw new Exception("Einnahme läuft bei geöffnetem Autonomiemenü");
                Press(Key.Key4);
            }
            if (frame==172) Click(active.MiniBadge(zone));
            if (frame is 216 or 220 or 224) Click(active.FieldArea.GetCenter(),MouseButton.WheelUp);
            active._Process(1d/30);
            await active.SaveFilmFrame($"{output}/Einnahme-{frame:D4}.jpg");
        }
        if (match.View.Points[zone]==0)
            throw new Exception("Einnahme ohne Punktgewinn");
        RestartGame();
        GD.Print("EINNAHMEFILM OK");
    }

    private void OrderReinforcements(Main active)
    {
        var match = active.Current;
        var view = match.View;
        var home = active.Location.Base(match.Player);
        var site = view.Board.Cells().Where(c=>Battle.PlacementError(view,Kind.Barracks,c)==null)
            .MinBy(c=>c.Distance(home with { Y=home.Y+2 }));
        Press(Key.H);
        Press(Key.N);
        Click(active.Screen(site));
        active._Process(Kind.Barracks.Info().Seconds);
        var school = match.View.Own.Single(p=>p.Kind==Kind.Barracks);
        Click(active.Screen(site));
        foreach (int row in new[] {0,1,0,2})
        {
            if (row==0)
                Click(active.RecruitButton(row,1).GetCenter());
            else
                for (int i=0; i<3; i++)
                    Click(active.RecruitButton(row,0).GetCenter());
        }
        if (!match.View.Training.TryGetValue(school.Id,out var orders) || orders.Count!=16)
            throw new Exception("Ausbildung in der Grabenherrschaft fehlt");
        Press(Key.Escape);
        ScrollMap(active,home,MouseButton.WheelDown,42);
    }

    private async Task CheckAutonomy(Main active, bool capture)
    {
        var match = active.Current;
        var soldier = match.View.Own.First(p=>p.Kind.GroundTroop());
        Piece Squad() => match.View.Own.Single(p=>p.Id==soldier.Id);
        Click(active.Screen(soldier.Cell));
        Click(active.AutonomyButton.GetCenter());
        active._Process(2);
        if (!active.AutonomyOpen || match.View.Tick!=0)
            throw new Exception("Autonomiemenü oder Zeitstopp fehlt");
        if (capture) await Capture($"{active.Location.Name}-Autonomie");
        Click(active.LevelButton(Autonomy.Manual).GetCenter());
        Press(Key.F2);
        Press(Key.Tab);
        Press(Key.Key2);
        if (active.AutonomyOpen || match.View.DefaultAutonomy!=Autonomy.Protection ||
            Squad().Override!=Autonomy.Manual)
            throw new Exception("Vorgabe überschreibt Einzelauswahl");
        if (capture)
        {
            Press(Key.Space);
            await Capture($"{active.Location.Name}-HinweisVerstärkung");
            Press(Key.Space);
        }
        Press(Key.Q);
        Press(Key.F2);
        if (capture) await Capture($"{active.Location.Name}-Ausnahmen");
        Press(Key.Key0);
        if (active.AutonomyOpen || match.Selection.Count!=3 || match.View.DefaultAutonomy!=Autonomy.Protection ||
            match.View.Own.Any(p=>p.Override!=null))
            throw new Exception("Vorgabe in gemischter Auswahl nicht übernommen");
        Click(active.Screen(soldier.Cell));
        Press(Key.S);
        Press(Key.F2);
        Click(active.ScopeButton(false).GetCenter());
        Click(active.LevelButton(Autonomy.Independent).GetCenter());
        active._Process(2);
        if (!Squad().Halted || Squad().Cell!=soldier.Cell || match.View.Own.Count(p=>p.Duty!=null)!=2)
            throw new Exception("Halt nach Stufenwechsel");
        Press(Key.J);
        active._Process(2);
        if (Squad().Halted || Squad().Duty==null)
            throw new Exception("Freigabe der Auswahl");
        Click(active.ZoneBadge(0),MouseButton.Right);
        if (Squad().Assignment is not { Kind:OrderKind.Capture, ReferenceId:0 } || Squad().Duty!=null)
            throw new Exception("Direktes Ziel A");
        Click(active.ListButton(Main.OrderMenu.General).GetCenter());
        if (capture) await Capture($"{active.Location.Name}-Grabenauswahl");
        Click(active.ZoneButton(2).GetCenter());
        active._Process(1);
        if (Squad().Assignment is not { Kind:OrderKind.Capture, ReferenceId:2 } || Squad().Duty!=null)
            throw new Exception("Direktes Ziel C");
        Click(active.MiniBadge(0),MouseButton.Right);
        if (Squad().Assignment is not { Kind:OrderKind.Capture, ReferenceId:0 })
            throw new Exception("Ziel A auf der Minikarte");
        Click(active.MapBadge(1),MouseButton.Right);
        if (Squad().Assignment is not { Kind:OrderKind.Capture, ReferenceId:1 })
            throw new Exception("Ziel B auf dem Spielfeld");
        // One active capture order, one halt, one explicit hold. Neither a
        // per-unit override nor release of the group may cancel the order.
        var others=match.View.Own.Where(p=>p.Kind.GroundTroop() && p.Id!=soldier.Id).ToArray();
        Click(active.Marker(others[0]));
        Press(Key.S);
        Click(active.Marker(others[1]));
        Press(Key.V);
        Press(Key.Q);
        Press(Key.F2);
        Press(Key.Key3);
        if (match.View.Own.Count(p=>p.CanRelease)!=2 || match.View.Own.Count(p=>p.Override==Autonomy.Support)!=3)
            throw new Exception("Gemischte Gruppe vor Freigabe");
        Press(Key.F2);
        if (capture) await Capture($"{active.Location.Name}-Freigabe");
        Press(Key.J);
        if (active.AutonomyOpen || match.View.Own.Any(p=>p.CanRelease) ||
            Squad().Assignment is not { Kind:OrderKind.Capture, ReferenceId:1 } ||
            match.View.Own.Count(p=>p.Override==Autonomy.Support)!=3)
            throw new Exception("J verändert laufende Einnahme oder Ausnahmen");
        Press(Key.F2);
        Click(active.InheritButton.GetCenter());
        active._Process(1);
        if (active.AutonomyOpen || match.View.Own.Any(p=>p.Override!=null) ||
            Squad().Assignment is not { Kind:OrderKind.Capture, ReferenceId:1 } || Squad().Duty!=null)
            throw new Exception("Direktes Ziel B nach Übernahme der Vorgabe");
        RestartGame();
        GD.Print($"AUTONOMIE OK {active.Location.Name} {match.Player}");
    }
}
