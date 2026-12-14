using Godot;
using Redoubt;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Side = Redoubt.Side;

public partial class Main
{
    private static void CheckBuildings()
    {
        var shapes = new Models();
        foreach (var state in Enum.GetValues<Condition>())
        foreach (var style in Enumerable.Range(0,6))
        foreach (bool occupied in new[] { false, true })
        {
            bool hq = style < 2;
            if (occupied && (hq || state == Condition.Ruin))
                continue;
            var side = style == 0 ? Side.Blue : Side.Gold;
            int previous = 0;
            foreach (var level in Enum.GetValues<FigureMesh.Quality>())
            {
                var mesh = shapes.Get(hq ? Kind.HQ : null,side,level,hq ? 0 : style-2,state,occupied);
                using var arrays = mesh.SurfaceGetArrays(0);
                var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                var normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
                var indices = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
                var bounds = mesh.GetAabb();
                if (vertices.Length == 0 || normals.Length != vertices.Length ||
                    vertices.Any(v => !v.IsFinite()) || normals.Any(n => !n.IsFinite() || n.LengthSquared() < .9f) ||
                    indices.Length%3 != 0 || indices.Any(i => i < 0 || i >= vertices.Length) ||
                    indices.Length <= previous ||
                    (hq ? bounds.Position.X< -1 || bounds.Position.Z< -1 || bounds.End.X>1 || bounds.End.Z>1 :
                        bounds.Size.X>1.26f || bounds.Size.Z>1.23f) ||
                    bounds.End.Y < .15f || state == Condition.Ruin && bounds.End.Y > .49f)
                    throw new Exception($"Gebäude {style} {state} {level} {bounds} {indices.Length} / {previous}");
                previous = indices.Length;
            }
        }
        foreach (var kind in Roster.Menu.Where(k => !k.Mobile()))
        foreach (var level in Enum.GetValues<FigureMesh.Quality>())
        foreach (var state in Enum.GetValues<Condition>())
        {
            if (state != Condition.Ruin && kind is not (Kind.Airfield or Kind.Barracks))
                continue;
            var bounds = shapes.Get(kind,Side.Blue,level,0,state).GetAabb();
            if (!bounds.IsFinite() || !bounds.HasVolume() || state == Condition.Ruin && bounds.End.Y > .49f)
                throw new Exception($"Trümmer {kind} {state} {level} {bounds}");
        }
        GD.Print("GEBÄUDE UND RUINEN OK");
    }

    private async Task CaptureBuildings(string output, bool film)
    {
        SetProcess(false);
        hud.Hide();
        camera.Near = 1;
        camera.Far = 19;
        int frames = 0;
        Cell cell = new(18,12);
        foreach (var side in new[] { Side.Blue, Side.Gold })
        foreach (bool hq in new[] { true, false })
        {
            bool blue = side == Side.Blue;
            if (film && !hq && !blue)
                continue;
            troops.Reset();
            var at = hq ? cell : blue ? new Cell(17,12) : new Cell(19,12);
            string name = hq ? blue ? "Alliierte-HQ" : "Deutsches-Reich-HQ" : blue ? "Dorfhaus" : "Wohnhaus";
            foreach (var state in Enum.GetValues<Condition>())
            {
                if (!film)
                    troops.Reset();
                int hp = state switch { Condition.Intact => Buildings.HouseHealth, Condition.Damaged => 125,
                    Condition.Broken => 91, Condition.Gutted => 37, _ => 0 };
                var piece = new Piece(37,side,Kind.HQ,at,hp * Kind.HQ.Info().Health / Buildings.HouseHealth);
                view = session.Match.Observe(side) with
                {
                    Tick = (int)state, Own = hq && hp>0 ? [piece] : [], Contacts = [],
                    Impacts = film && hq && hp == 0 ? [new(at,at,Kind.HQ,true,Kind.HQ,side)] : [],
                    Houses = hq ? new Dictionary<Cell,int>() : new Dictionary<Cell,int> { [at]=hp },
                    Wrecks = hq && hp==0 ? new Dictionary<Cell,Wreck> { [at]=new(side,Kind.HQ) } :
                        new Dictionary<Cell,Wreck>()
                };
                // A fixed comparison view for the stills. The film lets the dust settle.
                int samples = film ? state == Condition.Ruin ? 48 : 27 : 1;
                for (int i = 0; i < samples; i++)
                {
                    float t = film ? (27*(int)state+i)/155f : .5f;
                    float drop = film ? Mathf.SmoothStep(.49f,1,t) : state == Condition.Ruin ? 1 : 0;
                    float yaw = (blue ? 1 : -1) * (.13f+.55f*t);
                    var center = new Vector3(at.X,view.Ground(at)+.446f-.219f*drop,at.Y);
                    camera.Size = (hq ? 2.18f : 1.43f)-.21f*drop;
                    camera.Position = center + new Vector3(Mathf.Sin(yaw)*8,3.98f+drop,Mathf.Cos(yaw)*8);
                    camera.LookAt(center);
                    troops.Update(view,film,film ? 1f/24 : 0,1);
                    if (film)
                        await SaveFilmFrame($"{output}/Haus-{frames++:D4}.jpg");
                    else
                        await SaveFigures(output,$"{name}-{state}");
                }
            }
        }
        GD.Print($"HAUSANSICHTEN OK   {frames} Filmbilder");
    }
}
