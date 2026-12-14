using Godot;
using Redoubt;
using System;
using System.Threading.Tasks;

public partial class Main
{
    // Round-trip the projected cells on both slopes and both banks, then
    // check the near corners of the building overlay independently.
    private void CheckRelief()
    {
        var saved = (focus, yaw, overhead, camera.Size, blueprint);
        int centres = 0, corners = 0;
        foreach (var cell in view.Board.Cells())
        {
            float floor = landscape.FloorAt(new(cell.X,0,cell.Y));
            if (Math.Abs(floor-view.Ground(cell))>.0001f)
                throw new Exception($"Gelände und Spielfeld bei {cell} versetzt");
        }
        // On diagonal stretches the ravine also crosses cells without a
        // valley marker. Snapping those centres to the grade creates spikes.
        for (int j=0; j<view.Board.Height*8; j++)
        for (int i=0; i<view.Board.Width*8; i++)
        {
            float x = i/8f, z = j/8f;
            float weight = Location.ValleyWeight(x,z);
            if (weight<.3f) continue;
            float bank = Location.Grade(x,z)-Scenario.ValleyDepth*weight;
            if (Math.Abs(landscape.FloorAt(new(x,0,z))-bank)>.13f)
                throw new Exception($"Unstetiger Schluchthang bei {x}/{z}");
        }
        foreach (var (angle,vertical,size) in new[]
                 { (InitialYaw,false,overview), (.83f,false,10f), (2.37f,false,5f), (-1.68f,false,2f), (.67f,true,10f) })
        {
            yaw = angle;
            overhead = vertical;
            camera.Size = size;
            blueprint = null;
            Aim();
            foreach (var cell in view.Board.Cells())
            {
                var hit = Pick(Screen(cell));
                if (hit!=cell)
                    throw new Exception($"Kartenwahl bei {angle}/{size} · {cell} ergibt {hit}");
                centres++;
            }
            blueprint = Kind.Barracks;
            foreach (var cell in view.Board.Cells())
            {
                if (cell.X%6!=0 || cell.Y%4!=0) continue;
                foreach (float dx in new[] { -.46f,.46f })
                foreach (float dz in new[] { -.46f,.46f })
                {
                    float x = cell.X+dx, z = cell.Y+dz;
                    var hit = Pick(camera.UnprojectPosition(new(x,Location.Grade(x,z),z)));
                    if (hit!=cell)
                        throw new Exception($"Bauecke bei {angle}/{size} · {cell} ergibt {hit}");
                    corners++;
                }
            }
        }
        (focus,yaw,overhead,camera.Size,blueprint) = saved;
        Aim();
        GD.Print($"HÖHENPROFIL OK {Location.Name} · {centres} Feldmitten, {corners} Bauecken");
    }

    private async Task CaptureRelief(string output)
    {
        var saved = (focus,yaw,camera.Size);
        hud.Hide();
        focus = Location.IsVillage ? new(38,0,13) : new(67,0,15);
        yaw = Location.IsVillage ? .6f : -1.08f;
        foreach (int zoom in new[] { 10,5,2 })
        {
            camera.Size = zoom;
            Aim();
            troops.Update(view,false,0,zoom);
            await SaveFigures(output,$"{Location.Name}-Profil-{zoom}");
        }
        (focus,yaw,camera.Size) = saved;
        Aim();
        troops.Update(view,false,0,camera.Size);
        hud.Show();
    }
}
