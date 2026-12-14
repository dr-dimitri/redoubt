using Godot;
using Redoubt;

public partial class Main
{
    private void UpdateRings()
    {
        bool show = hud.Visible && !Inspecting;
        troops.UpdateRingFrame(1 / Pixels);
        foreach (var piece in view.Contacts)
            troops.UpdateRing(piece, false, Enemy, show);
        foreach (var piece in view.Own)
        {
            bool selected = session.Selection.Contains(piece.Id);
            bool alert = piece.Response is { Shell: true } ||
                selected && TrenchHover && SelectedAttacker(piece) && InTrenchRange(piece);
            troops.UpdateRing(piece, selected, alert ? Enemy : selected ? Ivory : Mine, show);
        }
    }
}

internal sealed partial class Troops
{
    private readonly ShaderMaterial ringMaterial = new() { Shader = GD.Load<Shader>("res://Ring.gdshader") };
    private readonly TorusMesh ringMesh = new() { Rings = 96, RingSegments = 10 };
    private static readonly StringName RingStyle = "ring_style", RingFrame = "ring_frame";

    public void UpdateRingFrame(float pixelSize) =>
        ringMaterial.SetShaderParameter(RingFrame, new Vector2(pixelSize, (float)phase));

    public void UpdateRing(Piece piece, bool selected, Color color, bool show)
    {
        var model = figures[piece.Id];
        if (!show || !model.Root.Visible || piece.Garrisoned || !selected && !piece.Kind.GroundTroop())
        {
            model.Ring?.Hide();
            return;
        }
        if (model.Ring == null)
        {
            // Share the lifetime of the model, but keep the ring level when
            // a plane banks or a structure changes scale during construction.
            model.Ring = new MeshInstance3D
            {
                Mesh = ringMesh, TopLevel = true, ExtraCullMargin = .6f,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            model.Root.AddChild(model.Ring);
            if (piece.Opposite!=null)
                model.Ring.SetInstanceShaderParameter("footprint",2f);
        }
        var ring = model.Ring;
        if (!ring.Visible)
            ring.Show();
        if (ring.Position != model.Root.Position)
            ring.Position = model.Root.Position;
        var style = new Vector4(color.R, color.G, color.B, selected ? 1 : 0);
        if (model.RingStyle != style)
        {
            model.RingStyle = style;
            var linear = color.SrgbToLinear();
            ring.SetInstanceShaderParameter(RingStyle, new Vector4(linear.R, linear.G, linear.B, style.W));
        }
    }
}
