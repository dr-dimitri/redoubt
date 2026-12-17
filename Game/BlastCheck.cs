using Godot;
using Redoubt;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class Main
{
    // Read the nodes only in this test. Simulate lost instance parameters on
    // a mesh change or after hiding, while the requested pose stays the same.
    private void CheckPoses(BattleView start, Piece soldier)
    {
        void Show(Piece unit, float zoom, bool running = false) =>
            troops.Update(start with { Own=[unit], Contacts=[] },running,1f/60,zoom);

        var kneeling = soldier with { Preference=Posture.Kneel };
        for (int i=0; i<36; i++) Show(kneeling,2,true);
        var body = troops.InspectionModel(soldier.Id);
        var root = body.GetParent<Node3D>();
        var hip = body.GetChild<Node3D>(0);
        var knee = hip.GetChild<Node3D>(0);
        Vector4 Pose() => body.GetInstanceShaderParameter("posture").AsVector4();
        Vector4 Motion() => body.GetInstanceShaderParameter("motion").AsVector4();
        var before = Pose();
        Show(kneeling,2,true);
        if (before.Z==Pose().Z || before.W==Pose().W || Motion().X!=1)
            throw new Exception($"Blick, Atmung oder Knien {soldier.Side}");
        var pose = Pose();
        var scale = body.Scale;
        var formation = new Vector2(body.Position.X,body.Position.Z);
        var leg = (hip.Rotation,knee.Rotation);
        void Check(string state)
        {
            if (!root.Visible || body.Scale!=scale || new Vector2(body.Position.X,body.Position.Z)!=formation ||
                Pose()!=pose || Motion()!=new Vector4(1,0,0,0) || leg!=(hip.Rotation,knee.Rotation))
                throw new Exception($"Figurenhaltung {soldier.Side} bei {state}");
        }

        float previousZoom = 2;
        foreach (float zoom in new[]{5f,10f,overview,2f})
        {
            if (FigureMesh.Detail(zoom)!=FigureMesh.Detail(previousZoom))
                body.SetInstanceShaderParameter("motion",Vector4.Zero);
            Show(kneeling,zoom);
            Check($"Zoom {zoom}");
            previousZoom = zoom;
        }
        Show(kneeling with { Garrisoned=true },2);
        if (body.Scale==scale || Motion().X!=.78f)
            throw new Exception($"Fensterstellung {soldier.Side}");
        Show(kneeling,2);
        Check("Rückkehr aus Haus");
        var visit = new ShelterVisit(soldier.Cell,[soldier.Cell],start.Tick);
        Show(kneeling with { Response=new(null,start.Tick+2,true,Visit:visit) },2);
        if (root.Visible) throw new Exception($"Unterstand {soldier.Side}");
        body.SetInstanceShaderParameter("posture",Vector4.Zero);
        knee.Rotation = Vector3.Zero;
        Show(kneeling,2);
        Check("Rückkehr aus Unterstand");

        var aiming = kneeling with { LastAttack=start.Tick };
        for (int i=0; i<11; i++) Show(aiming,2,true);
        var steady = Pose();
        float kick = Motion().W;
        Show(aiming,2,true);
        if (Motion().Z!=1 || Motion().W>=kick || Pose()!=steady)
            throw new Exception($"Zielen und Rückstoß {soldier.Side}");
        for (int i=0; i<24; i++) Show(kneeling,2,true);
        if (Motion().Z!=0 || Pose().W==steady.W)
            throw new Exception($"Absetzen {soldier.Side}");
        troops.Reset();
    }

    // Test a change of equipment without advancing the simulation or rebuilding
    // the scene. The same geometry must appear automatically in a trench.
    private async Task CheckEffects(string? output)
    {
        SetProcess(false);
        hud.Hide();
        if (output!=null) System.IO.Directory.CreateDirectory(output);
        camera.Near = 1;
        camera.Far = 35;
        foreach (var side in new[]{Player,Player.Other()})
        {
            troops.Reset();
            var start = session.Match.Observe(side);
            var soldier = start.Own.First(p=>p.Kind==Kind.Infantry) with { Cell=new(22,12) };
            CheckPoses(start,soldier);
            foreach (float zoom in new[]{12f,6f,.92f})
            {
                camera.Size = zoom;
                var target = new Vector3(soldier.Cell.X,start.Ground(soldier.Cell)+.23f,soldier.Cell.Y);
                camera.Position = target+new Vector3(side==Redoubt.Side.Blue ? 6 : -6,2.4f,3.8f);
                camera.LookAt(target);
                Mesh? plain = null, equipped = null;
                foreach (bool on in new[]{false,true,false})
                {
                    view = start with { Own=[soldier with { ManualBayonet=on }], Contacts=[] };
                    troops.Update(view,false,0,zoom);
                    var mesh = troops.InspectionModel(soldier.Id).Mesh;
                    if (plain!=null && (on ? mesh.GetAabb().End.X<=plain.GetAabb().End.X+.1f : mesh!=plain))
                        throw new Exception($"Bajonettwechsel {side} bei Zoom {zoom}");
                    if (on) equipped = mesh;
                    if (zoom<1 && output!=null && (plain==null || on))
                        await SaveFigures(output,$"Bajonett-{side}-{(on ? "An" : "Aus")}");
                    plain ??= mesh;
                }
                var inside = soldier with { Cell=start.Board.Trenches.First() };
                troops.Update(start with { Own=[inside], Contacts=[] },false,0,zoom);
                if (troops.InspectionModel(soldier.Id).Mesh!=equipped)
                    throw new Exception($"Automatisches Bajonett {side} bei Zoom {zoom}");
                troops.Reset();
            }
        }

        var empty = session.View with { Own=[], Contacts=[], Tick=1 };
        int frame=0;
        foreach (var kind in Troops.BurstKinds)
        {
            // Same orientation and age for each shape in a comparison row.
            var impacts = Enumerable.Range(0,Explosion.Variants).Select(i =>
                Explosion.Create(new(17+i*5,12),default,kind,0,7) with { Variant=i }).ToArray();
            view = empty with { Explosions=impacts };
            foreach (float zoom in new[]{13.5f,4.2f})
            {
                float height = zoom<10 && kind==Kind.Heavy ? 1.12f : .69f;
                var target = new Vector3(zoom>10 ? 24.5f : 22,view.Ground(impacts[1].At)+height,12);
                camera.Size = zoom;
                camera.Position = target+new Vector3(0,8,12);
                camera.LookAt(target);
                troops.Update(view,false,0,zoom);
                float size = kind switch { Kind.Infantry=>.52f, Kind.Flame=>.88f, Kind.Light=>1, Kind.Field=>1.5f, _=>2 };
                foreach (var hit in impacts)
                    if (!troops.BurstModels.Any(b=>b.Visible && b.Mesh==Workshop.Get($"Burst{kind}{hit.Variant}L{(zoom<10 ? 1 : 0)}") &&
                        b.Scale.IsEqualApprox(Vector3.One*size)))
                        throw new Exception($"Explosionsmodell oder Größe {kind} {hit.Variant} Zoom {zoom}");
                if (output!=null)
                    await SaveFilmFrame($"{output}/Explosion-{kind}-{(zoom>10 ? "Reihe" : "Nah")}.jpg");
                if (zoom>10 && output!=null && OS.GetCmdlineUserArgs().Contains("--effektfilm"))
                {
                    for (int i=-6;i<60;i++)
                    {
                        var sample = i<0 ? empty : view with { Tick=i/6 };
                        troops.Update(sample,true,1f/24,zoom);
                        await SaveFilmFrame($"{output}/Varianten-{frame++:D4}.jpg");
                    }
                }
                if (zoom<10 && output!=null && kind==Kind.Field)
                {
                    for (int tick=2;tick<=6;tick+=2)
                    {
                        troops.Update(view with { Tick=tick },false,0,zoom);
                        await SaveFilmFrame($"{output}/Rauch-{tick}.jpg");
                    }
                }
            }
        }
        troops.Update(empty,false,0,camera.Size);
        if (troops.BurstModels.Any(b=>b.Visible))
            throw new Exception("Explosion nach Ende sichtbar");
        GD.Print("FIGURENHALTUNGEN OK");
        GD.Print("BAJONETT UND EXPLOSIONSVARIANTEN OK");
    }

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
        // Respect the full HQ footprint when picking the fixture's building site.
        var factory = view.Board.Cells().First(c=>Battle.PlacementError(view,Kind.Factory,c)==null &&
            Battle.Exits(Footprint.Site(Kind.Factory,c)).All(n=>Battle.PlacementError(view,Kind.Nest,n)==null &&
                Location.Info(Kind.Field).Reaches(n,site)));
        if (match.Build(Player,Kind.Factory,factory) is string buildError)
            throw new Exception($"Testaufbau für Einschlag bei {factory} · {buildError}");
        for (int i=0;i<Kind.Factory.Info().BuildTicks;i++) match.Advance();
        if (match.Build(Player,Kind.Field,factory) is string productionError)
            throw new Exception(productionError);
        if (match.Command(Player,[squad],new(7,12)) is string moveError)
            throw new Exception($"Testtrupp für Einschlag · {moveError}");
        for (int i=0;i<Kind.Field.Info().BuildTicks;i++)
            match.Advance();
        view = session.View;
        var gun = view.Own.Single(p=>p.Kind==Kind.Field);
        var plot = gun.Cell;
        int post = gun.Id;
        match.Command(Player,[post],null);
        for (int i=0;i<Battle.RollTicks;i++) match.Advance();
        view = session.View;
        troops.Reset();
        camera.Size = 9;
        focus = new((plot.X+site.X)*.5f,0,(plot.Y+site.Y)*.5f);
        Aim();
        troops.Update(view,false,0,camera.Size);
        if (match.Command(Player,[post],site) is string failure)
            throw new Exception(failure);
        const int impact = Battle.WarningTicks*6;
        for (int frame=0;frame<impact+294;frame++)
        {
            if (frame%6==0)
            {
                match.Advance();
                view = session.View;
                landscape.Update(view);
                if (frame==impact)
                    match.StopBarrage(Player);
            }
            if (frame==impact && view.Explosions.Single().At!=site ||
                frame==impact+282 && (view.Explosions.Count!=0 || !landscape.Scarred(site)))
                throw new Exception("Lebensdauer der Rauchwolke");
            troops.Update(view,true,1f/24,camera.Size);
            if (troops.ShownShots!=(frame<impact ? 1 : 0))
                throw new Exception($"Flugbahn fehlt oder zu lange sichtbar, Bild {frame}");
            await SaveFilmFrame($"{folder}/Einschlag-{frame:D4}.jpg");
        }
        GD.Print("EXPLOSION OK");
    }
}
