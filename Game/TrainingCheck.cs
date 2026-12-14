using Godot;
using Redoubt;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class Lobby
{
    private async Task CheckTraining(Main active, Cell site, bool capture)
    {
        var match = active.Current;
        Press(Key.N);
        Click(active.Screen(site));
        active._Process(Kind.Barracks.Info().Seconds);
        int id = match.View.Own.Single(p=>p.Kind==Kind.Barracks && p.Cell==site).Id;
        Click(active.Screen(site));
        int supply = match.View.Supply;
        void Add(int row, int column) => Click(active.RecruitButton(row,column).GetCenter());
        Add(0,2);
        Add(1,1);
        Add(2,1);
        Add(3,0);
        Add(3,0);
        if (!match.View.Training.TryGetValue(id,out var line) || !line.Batches.SequenceEqual(
            [new Batch(Kind.Infantry,10),new Batch(Kind.Sniper,5),new Batch(Kind.Flame,5),new Batch(Kind.Pioneer,2)]) ||
            match.View.Supply!=supply-Kind.Infantry.Info().Cost)
            throw new Exception("Ausbildung über die Kasernenleiste fehlgeschlagen");
        active._Process(1.5);
        if (capture)
        {
            Press(Key.C);
            ScrollMap(active,site,MouseButton.WheelUp,10);
            active._Process(0);
            await Frame();
            await Capture($"{active.Location.Name}-Kaserne");
        }
        Click(active.BatchRect(3).GetCenter(),MouseButton.Right);
        if (match.View.Training[id].Count!=21)
            throw new Exception("Einzelstorno");
        Click(active.BatchRect(1).GetCenter()+Vector2.Right*36);
        if (match.View.Training[id].Count!=16)
            throw new Exception("Sammelstorno");
        Press(Key.Escape);
        Press(Key.Key2);
        if (match.View.Training[id].Batches[^1]!=new Batch(Kind.Sniper,1))
            throw new Exception("Scharfschütze über Kurztaste");
        Press(Key.Escape);
        GD.Print($"KASERNE OK {active.Location.Name} {match.Player}");
    }
}
