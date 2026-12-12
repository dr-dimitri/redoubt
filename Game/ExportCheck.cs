using Godot;
using Redoubt;
using System;
using System.Linq;
using System.Threading.Tasks;
using Side = Redoubt.Side;

// The --abnahme run uses viewport input and advances the same fixed-step clock
// as interactive play. Disable automatic processing only while driving the clock.
public partial class Lobby
{
    private async Task VerifyExport()
    {
        try
        {
            var licenses = LicenseText();
            if (!licenses.Contains("dr-dimitri") || !licenses.Contains("Godot Engine") ||
                !licenses.Contains(".NET 10.0.16") || !licenses.Contains("Microsoft"))
                throw new Exception("Lizenztexte fehlen");
            await Frame();
            for (int mapIndex = 0; mapIndex < Somme.Maps.Count; mapIndex++)
            foreach (var player in Enum.GetValues<Side>())
            foreach (var level in Enum.GetValues<Difficulty>())
                await CheckMatch(mapIndex, player, level);
            GD.Print("ABNAHME OK");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PrintErr(error);
            GetTree().Quit(1);
        }
    }

    private async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

    private void Click(Vector2 position, MouseButton button = MouseButton.Left)
    {
        foreach (bool pressed in new[] { true, false })
        {
            using var input = new InputEventMouseButton
            {
                ButtonIndex = button, Pressed = pressed, Position = position, GlobalPosition = position
            };
            GetViewport().PushInput(input, true);
        }
    }

    private void Press(Key key)
    {
        foreach (bool pressed in new[] { true, false })
        {
            using var input = new InputEventKey { Keycode = key, Pressed = pressed };
            GetViewport().PushInput(input, true);
        }
    }

    private async Task CheckMatch(int mapIndex, Side player, Difficulty level)
    {
        Click(places[mapIndex].GetGlobalRect().GetCenter());
        Click(sides[(int)player].GetGlobalRect().GetCenter());
        Click(levels[(int)level].GetGlobalRect().GetCenter());
        Click(start.GetGlobalRect().GetCenter());
        await Frame();
        var active = game ?? throw new Exception("Start fehlgeschlagen");
        active.SetProcess(false);
        var match = active.Current;
        if (active.Location != Somme.Maps[mapIndex] || match.Player != player || match.Difficulty != level ||
            !match.Match.Paused || match.View.Tick != 0 || match.View.Score + match.View.RivalScore != 0)
            throw new Exception("Falscher Startzustand");

        Press(Key.Enter);
        await Frame();
        var units = match.View.Own;
        for (int i = 0; i < units.Length; i++)
        {
            Click(active.Screen(units[i].Cell));
            var target = match.View.Zones[i % 2].Cell;
            Click(active.Screen(target), MouseButton.Right);
            if (match.View.Own[i].Target != target)
                throw new Exception($"Befehl für {units[i]} abgelehnt");
        }

        active._Process(1);
        if (match.View.Tick != 4 || units[0].Cell == match.View.Own[0].Cell)
            throw new Exception("Bewegung fehlt");
        Press(Key.Escape);
        active._Process(1);
        if (!match.Match.Paused || match.View.Tick != 4)
            throw new Exception("Pause fehlgeschlagen");
        await Frame();
        Press(Key.Enter);
        await Frame();
        for (int second = 1; second < 90; second++)
        {
            // Repeat the player's orders after recovery, using the same UI as the first move.
            foreach (var squad in match.View.Own.Where(s => s.Rest == 0 && s.Target == null))
            {
                var zone = match.View.Zones.OrderBy(z =>
                    match.View.Own.Count(s => s.Target == z.Cell))
                    .ThenBy(z => squad.Cell.Distance(z.Cell)).First();
                Click(active.Screen(squad.Cell));
                Click(active.Screen(zone.Cell), MouseButton.Right);
            }
            active._Process(1);
            if (second % 10 == 0)
                await Frame();
        }
        await Frame();
        var end = match.View;
        if (!match.Match.Finished || end.Score + end.RivalScore == 0)
            throw new Exception("Partie blieb stehen");
        GD.Print($"ERGEBNIS {active.Location.Name} {player} {match.Difficulty} {end.Score} zu {end.RivalScore} {end.Outcome}");
        Press(Key.Enter);
        await Frame();
        if (match.View.Tick != 0 || match.View.Own.Any(s => s.Target != null) || match.Match.Finished)
            throw new Exception("Neustart fehlgeschlagen");
        Press(Key.Escape);
        await Frame();
        Press(Key.Tab);
        Press(Key.Tab);
        Press(Key.Enter);
        await Frame();
        if (game != null || !Visible || location != mapIndex || side != player || difficulty != level)
            throw new Exception("Rückkehr zur Auswahl fehlgeschlagen");
    }
}
