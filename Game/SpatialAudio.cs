using Godot;
using Redoubt;
using System.Collections.Generic;
using System.Linq;

public partial class Main
{
    private readonly List<Source> sources=[];
    private AudioListener3D? listener;
    internal bool WarningPlaying => sources.Any(s=>s.Id==Sound.Warning && s.Player.Playing);

    private sealed record Source(Sound Id,AudioStreamPlayer3D Player);

    private void SetupSpatial()
    {
        listener=new AudioListener3D();
        AddChild(listener);
        listener.MakeCurrent();

        // Separate budgets keep bursts of impacts from cutting off speech or
        // warnings. The distance values are measured in map cells.
        void Pool(Sound id,int count,float unit,float reach)
        {
            for (int i=0;i<count;i++)
            {
                var player=new AudioStreamPlayer3D
                {
                    AttenuationModel=AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance,
                    Bus=SoundBank.Bus(id), UnitSize=unit, MaxDistance=reach, MaxDb=0, PanningStrength=1.35f,
                    AttenuationFilterCutoffHz=5200, AttenuationFilterDb=-16
                };
                AddChild(player);
                sources.Add(new(id,player));
            }
        }
        Pool(Sound.Blast,8,11,115);
        Pool(Sound.Distance,5,10,90);
        Pool(Sound.Steps,4,3.8f,19);
        Pool(Sound.Gear,2,4.2f,20);
        Pool(Sound.Capture,3,26,0);
        Pool(Sound.Loss,3,26,0);
        Pool(Sound.Order,1,25,0);
        Pool(Sound.Move,1,25,0);
        Pool(Sound.Warning,2,25,0);
    }

    private void AimListener()
    {
        if (listener==null) return;
        // The orthographic camera always sits 50 units away. Listen above
        // the centre of the playing area, independent of the UI margins.
        float height=Mathf.Max(1.2f,camera.Size*.39f);
        listener.Transform=new(camera.Transform.Basis,focus+Vector3.Up*height);
    }

    private void EmitAt(Sound id,Cell cell,AudioStream? report=null)
    {
        if (Stopped || Sounds.Gain(id)<=0 || !view.Board.Contains(cell)) return;
        var source=sources.FirstOrDefault(s=>s.Id==id && !s.Player.Playing && !s.Player.StreamPaused);
        if (source==null) return;
        var player=source.Player;
        player.Position=new(cell.X,view.Ground(cell)+.2f,cell.Y);
        player.Stream=report ?? Sounds.Next(id,Location.Terrain(cell));
        player.StreamPaused=false;
        player.Play();
    }

    private void UpdateSpatial()
    {
        foreach (var (id,player) in sources)
        {
            // Godot reports Playing=false for a suspended 3D stream.
            if (!player.Playing && !player.StreamPaused) continue;
            if (Sounds.Gain(id)<=0) { player.Stop(); continue; }
            if (player.StreamPaused!=Stopped) player.StreamPaused=Stopped;
        }
    }
}
