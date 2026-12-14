using Godot;
using Redoubt;
using System;
using System.Linq;
using System.Threading.Tasks;

internal sealed partial class Landscape
{
    // Measure the imported geometry after placement, including the downhill
    // side of each tuft. Test both moving layers even when currently hidden.
    internal void CheckGrass()
    {
        int clumps = 0, fine = 0, ears = 0;
        float bladeHeight = 0, earHeight = 0;
        // Check both gust directions at the full extension of Meadow.gdshader,
        // including the largest horizontal scale factor.
        var wind = new Vector3(.91f,0,.38f)*Troops.Centimetre*1.04f;
        var forward = wind*1.81f;
        var backward = wind*.89f;
        foreach (var node in meadow.GetChildren().Concat(herbs.GetChildren()).OfType<MultiMeshInstance3D>())
        {
            var batch = node.Multimesh;
            var material = (ShaderMaterial)batch.Mesh.SurfaceGetMaterial(0);
            bool seeds = material.GetShaderParameter("seeds").AsBool();
            if (seeds) ears += batch.InstanceCount;
            else if (node.GetParent()==meadow) clumps += batch.InstanceCount;
            else fine += batch.InstanceCount;
            using var arrays = batch.Mesh.SurfaceGetArrays(0);
            var points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            for (int i=0; i<batch.InstanceCount; i++)
            {
                var placed = batch.GetInstanceTransform(i);
                foreach (var vertex in points)
                {
                    var tip = placed*vertex;
                    float floor = Math.Min(FloorAt(tip),Math.Min(FloorAt(tip+forward),FloorAt(tip-backward)));
                    float cm = (tip.Y-floor)/Troops.Centimetre;
                    if (!float.IsFinite(cm) || cm>(seeds ? 28 : 20))
                        throw new Exception($"Grashöhe {cm:F2} cm bei {tip}");
                    if (seeds) earHeight = Math.Max(earHeight,cm);
                    else bladeHeight = Math.Max(bladeHeight,cm);
                }
            }
        }
        if (bladeHeight<12 || earHeight<20 || ears==0 || clumps==0 || fine!=clumps)
            throw new Exception("Gras oder Fruchtstände fehlen");
        GD.Print($"GRAS OK · {clumps} Büschel bis {bladeHeight:F1} cm, {ears} mit Ähren bis {earHeight:F1} cm");
    }
}

public partial class Main
{
    private Cell TreeSample => Location.IsVillage ? new(23,14) : new(23,17);

    // Round-trip the projected cells on both slopes and both banks, then
    // check the near corners of the building overlay independently.
    private void CheckRelief()
    {
        landscape.CheckGrass();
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

    private async Task CaptureLandscape(string output)
    {
        SetProcess(false);
        hud.Hide();
        camera.Near = 1;
        camera.Far = 24;
        var soldier = view.Own.First(p=>p.Kind==Kind.Infantry);
        async Task Shot(string title, Cell cell, float height, float zoom, Vector3 offset, bool occupied)
        {
            var center = new Vector3(cell.X,Location.Elevation(cell)+height,cell.Y);
            camera.Size = zoom;
            camera.Position = center+offset;
            camera.LookAt(center);
            landscape.Detail(zoom);
            view = session.View with { Own=occupied ? [soldier with { Cell=cell }] : [], Contacts=[] };
            troops.Reset();
            troops.Update(view,false,0,zoom);
            await SaveFigures(output,$"{Location.Name}-{title}");
        }
        var tree = TreeSample;
        var crater = Location.IsVillage ? new Cell(22,15) : new Cell(24,17);
        if (Location.Terrain(tree)!='T' || !Location.Crater(crater))
            throw new Exception($"Geländeaufnahme für {Location.Name} an die Karte anpassen");
        await Shot("Baum",tree,.78f,2.4f,new(3,3,7),false);
        await Shot("Trichter",crater,.13f,1.35f,new(1,8,4),false);
        await Shot("Böschung",crater,.26f,2.1f,new(3,4,7),true);
        await Shot("Wiese",Location.IsVillage ? new(19,10) : new(18,12),.23f,.84f,new(4,2,7),true);
        await Shot("Bewuchs",tree,.45f,5,new(2,7,5),false);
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
