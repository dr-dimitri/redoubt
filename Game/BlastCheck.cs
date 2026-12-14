using Godot;
using Redoubt;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class Main
{
    // Use real simulation steps and interpolate six frames per step.
    private async Task CaptureBlast(string folder)
    {
        SetProcess(false);
        hud.Hide();
        System.IO.Directory.CreateDirectory(folder);
        var match = session.Match;
        match.Paused = false;
        Cell site = new(6,11);
        int squad = view.Own.Single(p=>p.Kind==Kind.Infantry).Id;
        if (match.Build(Player,Kind.Field,new(2,10))!=null ||
            match.Command(Player,[squad],new(7,12))!=null)
            throw new Exception("Testaufbau für Einschlag fehlgeschlagen");
        for (int i=0;i<Kind.Field.Info().BuildTicks;i++)
            match.Advance();
        view = session.View;
        int post = view.Own.Single(p=>p.Kind==Kind.Field).Id;
        troops.Reset();
        camera.Size = 4.5f;
        focus = new(7.1f,0,9.3f);
        Aim();
        troops.Update(view,false,0,camera.Size);
        if (match.Command(Player,[post],site) is string failure)
            throw new Exception(failure);
        for (int i=0;i<Battle.WarningTicks-3;i++)
            match.Advance();
        for (int frame=0;frame<312;frame++)
        {
            if (frame%6==0)
            {
                match.Advance();
                view = session.View;
                landscape.Update(view);
                if (frame==18)
                    match.StopBarrage(Player);
            }
            if (frame==18 && view.Explosions.Single().At!=site ||
                frame==300 && (view.Explosions.Count!=0 || !landscape.Scarred(site)))
                throw new Exception("Lebensdauer der Rauchwolke");
            troops.Update(view,true,1f/24,camera.Size);
            await SaveFilmFrame($"{folder}/Einschlag-{frame:D4}.jpg");
        }
        GD.Print("EXPLOSION OK");
    }
}
