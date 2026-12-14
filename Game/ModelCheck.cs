using Godot;
using Redoubt;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class Main
{
    private static readonly Kind[] Positions = [Kind.Light, Kind.Field, Kind.Heavy, Kind.Nest, Kind.Balloon];

    private static void CheckModels()
    {
        var shapes = new Models();
        foreach (var side in Enum.GetValues<Redoubt.Side>())
        foreach (var kind in Positions.Concat(new[] { Kind.Biplane, Kind.Airfield, Kind.Factory, Kind.Wire, Kind.Sandbags }))
        {
            int previous = 0;
            foreach (var level in Enum.GetValues<FigureMesh.Quality>())
            {
                var mesh = shapes.Get(kind, side, level);
                using var arrays = mesh.SurfaceGetArrays(0);
                var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                var normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
                var indices = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
                if (vertices.Length == 0 || normals.Length != vertices.Length ||
                    vertices.Any(v => !v.IsFinite()) || normals.Any(v => !v.IsFinite() || v.LengthSquared() < .9f) ||
                    indices.Length % 3 != 0 || indices.Any(i => i < 0 || i >= vertices.Length) ||
                    indices.Length <= previous || mesh.GetAabb().End.Y < (kind == Kind.Balloon ? 2.6f : kind == Kind.Biplane ? .23f : kind.Barrier() ? .29f : kind.Artillery() ? .28f : .35f))
                    throw new Exception($"Ungültiges Modell {kind} {side} {level}");
                previous = indices.Length;
            }
        }
        // The extra post on a free end stops short of the border. All
        // connected edges must reach it, also at bends and junctions.
        foreach (var kind in new[]{Kind.Wire,Kind.Sandbags})
        foreach (var level in Enum.GetValues<FigureMesh.Quality>())
        for (int mask=0;mask<16;mask++)
        {
            var box = shapes.Get(kind,Redoubt.Side.Blue,level,mask).GetAabb();
            int edges = (box.End.X>=.497f ? 1 : 0) | (box.End.Z>=.497f ? 2 : 0) |
                (box.Position.X<=-.497f ? 4 : 0) | (box.Position.Z<=-.497f ? 8 : 0);
            if (edges!=mask)
                throw new Exception($"Anschlüsse von {kind} bei {level} sind {edges}, erwartet {mask}");
        }
        GD.Print("STELLUNGEN UND BALLONE OK");
        GD.Print("FLUGMODELLE UND BEFESTIGUNGEN OK");
    }

    private async Task CaptureModels(string output)
    {
        hud.Hide();
        camera.Near = 1;
        camera.Far = 18;
        var cell = new Cell(18, 12);
        foreach (var side in Enum.GetValues<Redoubt.Side>())
        {
            bool blue = side == Redoubt.Side.Blue;
            string name = blue ? "Alliierte" : "Deutsches-Reich";
            view = session.Match.Observe(side);
            foreach (var type in Positions)
            {
                troops.Reset();
                var piece = new Piece(21, side, type, cell, type.Info().Health);
                view = view with { Own = [piece], Contacts = [] };
                troops.Update(view, false, 0, 1);
                bool balloon = type == Kind.Balloon;
                var center = troops.Position(piece, view) + Vector3.Up * (balloon ? -.279f : .208f);
                camera.Size = balloon ? 1.77f : type == Kind.Heavy ? 1.17f : 1.03f;
                camera.Position = center + (balloon ? new Vector3(1.3f, 3.75f, 7.5f) :
                    new Vector3(blue ? 3.97f : -3.97f, 3.35f, 6.18f));
                camera.LookAt(center);
                await SaveFigures(output, $"{name}-{type}");
                if (balloon)
                {
                    camera.Size = 3.36f;
                    camera.LookAt(center - Vector3.Up * .724f);
                    await SaveFigures(output, $"{name}-Standort");
                }
            }
        }
        GD.Print("MODELLANSICHTEN OK");
    }

    // Reproducible camera pass using the same mesh cache and loss animation as a match.
    private async Task CaptureModelFilm(string output)
    {
        SetProcess(false);
        hud.Hide();
        camera.Near = 1;
        camera.Far = 22;
        int frameNumber = 0;
        var cell = new Cell(18, 12);
        var ground = new Vector3(cell.X, Location.Elevation(cell), cell.Y);
        foreach (var (type, side) in new[] {
            (Kind.Light, Player), (Kind.Field, Player.Other()), (Kind.Heavy, Player),
            (Kind.Nest, Player.Other()), (Kind.Balloon, Player), (Kind.Balloon, Player.Other()) })
        {
            troops.Reset();
            var observer = session.Match.Observe(side);
            bool balloon = type == Kind.Balloon;
            bool crash = balloon && side != Player;
            int frames = balloon ? 108 : 66;
            var piece = new Piece(21, side, type, cell, type.Info().Health);
            for (int i = 0; i < frames; i++)
            {
                float t = i / (frames - 1f);
                bool gone = crash && i >= 65;
                view = observer with
                {
                    Own = gone ? [] : [piece], Contacts = [], Tick = i,
                    Impacts = crash && i == 65 ? [new Impact(cell, cell, type, true, type, side)] : []
                };
                troops.Update(view, true, 1f / 30, 1);
                var center = ground + Vector3.Up * (type == Kind.Heavy ? .311f : .224f);
                float horizontal = (.98f - .92f * t) * (side == Player ? 1 : -1);
                camera.Size = (type == Kind.Heavy ? 1.16f : 1.11f) - .08f * t;
                if (balloon)
                {
                    float pull = crash ? Mathf.SmoothStep(.25f, .72f, t) : .93f - Mathf.SmoothStep(0, 1, t) * .93f;
                    camera.Size = Mathf.Lerp(1.82f, 3.53f, pull);
                    horizontal = -.21f + .56f * t;
                    center = ground + Vector3.Up * Mathf.Lerp(2.07f, 1.385f, pull);
                }
                camera.Position = center + new Vector3(Mathf.Sin(horizontal) * 7.5f,
                    balloon ? 4.12f : 3.62f - t * .83f, Mathf.Cos(horizontal) * 7.5f);
                camera.LookAt(center);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var frame = GetViewport().GetTexture().GetImage();
                if (frame.GetWidth() > 1920)
                    frame.Resize(1920, 1920 * frame.GetHeight() / frame.GetWidth(), Image.Interpolation.Bilinear);
                if (frame.SaveJpg($"{output}/Modell-{frameNumber++:D3}.jpg", .97f) != Error.Ok)
                    throw new Exception("Modellaufnahme fehlgeschlagen");
            }
        }
        GD.Print($"MODELLFILM OK {frameNumber}");
    }
}
