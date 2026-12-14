using Godot;
using Redoubt;

internal sealed partial class Troops
{
    // Geometry and effects share the same facade coordinates. The two
    // front openings on the barn sit in its timber double doors.
    private readonly record struct Opening(Vector3 Sill, Vector3 Normal);
    private static Opening Window(Cell cell, Vector3 facing, int index)
    {
        float x = Buildings.Style(cell) == 2 ? .113f : .244f;
        bool front = facing.Z >= Mathf.Abs(facing.X);
        bool side = Mathf.Abs(facing.X) > Mathf.Abs(facing.Z);
        float sign = facing.X > 0 ? 1 : -1;
        if (index == 0 && !front)
            return side ? new(new(.402f*sign,0,0), Vector3.Right*sign) :
                new(new(0,0,-.308f), Vector3.Forward);
        if (index == 2 && front)
            return new(new(.402f*sign,0,0), Vector3.Right*sign);
        return new(new(x*sign*(index == 1 ? -1 : 1),0,.308f),Vector3.Back);
    }

    private static Vector3 Look(Cell from, Cell at) =>
        new Vector3(at.X-from.X,0,at.Y-from.Y).Rotated(Vector3.Up,-HouseAngle(from));

    internal static Vector3 WindowPoint(BattleView view, Cell from, Cell at)
    {
        var window = Window(from,Look(from,at),0);
        var point = window.Sill + .164f*window.Normal + .328f*Vector3.Up;
        return Point(view,from) + point.Rotated(Vector3.Up,HouseAngle(from));
    }

    private static void Formation(Model model, Piece p, int i, int count)
    {
        var body = model.Bodies[i];
        body.Position = count == 1 ? Vector3.Zero : count == 3 && i == 0 ? new(0, 0, -.206f) :
            new(i % 2 == 0 ? -.182f : .182f, 0, count == 2 ? .114f * i : .153f);
        float stature = 1 + .022f * (((p.Id + i) % 3) - 1);
        body.Scale = Vector3.One * ((count == 3 ? .73f : .86f) * stature);
    }

    private readonly QuadMesh light = new()
    {
        Size = new(.238f,.238f),
        Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://WindowLight.gdshader") }
    };

    private void AtWindows(Model model, Piece p, BattleView view, float dt, float clock)
    {
        var root = model.Root;
        root.Position = Point(view,p.Cell);
        root.Scale = Vector3.One;
        root.Rotation = new(0,HouseAngle(p.Cell),0);
        model.Travel = model.Duration;
        model.Walk = model.Prone = 0;
        bool firing = p.Firing(view.Tick) && p.Repairing == null;
        if (firing && model.Attack != p.LastAttack)
        {
            model.Attack = p.LastAttack;
            model.Pulse = 1;
        }
        model.Pulse = Mathf.MoveToward(model.Pulse,0,dt*4.5f);
        model.Raise = Mathf.MoveToward(model.Raise,firing ? 1 : 0,dt*8);
        float flash = 1-Mathf.Abs(model.Pulse-.55f)*3.3f;
        if (firing && model.WindowTarget is Cell at && flash > 0)
        {
            if (model.Light == null)
            {
                model.Light = new MeshInstance3D
                {
                    Mesh = light, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                };
                root.AddChild(model.Light);
            }
            model.Light.Visible = true;
            model.Light.GlobalPosition = WindowPoint(view,p.Cell,at);
            model.Light.Scale = Vector3.One*flash;
        }
        else
            model.Light?.Hide();
        var facing = model.WindowTarget is Cell target ? Look(p.Cell,target) : Vector3.Back;
        for (int i = 0; i < model.Bodies.Count; i++)
        {
            var body = model.Bodies[i];
            var slot = Window(p.Cell,facing,i);
            float raise = i == 0 ? model.Raise : 0;
            float phase = clock*1.7f + 2.5f*i;
            float bend = .78f-.54f*raise;
            float lean = .21f + .022f*Mathf.Sin(phase);
            float scale = Buildings.Style(p.Cell) == 2 ? .443f : .493f;
            float floor = .053f-42f*FigureMesh.Scale*scale*bend;
            var normal = slot.Normal;
            var place = slot.Sill - normal*(.105f-.057f*raise) + Vector3.Up*floor;
            float yaw = Mathf.Atan2(-normal.X,-normal.Z);
            if (i == 0)
                yaw += Mathf.Clamp(normal.SignedAngleTo(facing,Vector3.Up),-.31f,.31f)*raise;
            body.Position = place;
            body.Scale = Vector3.One*scale;
            body.Rotation = new(0,yaw,0);
            float left = PoseLeg(model.Legs[i*2],-1,0,0,bend,0,0);
            float right = PoseLeg(model.Legs[i*2+1],1,0,0,bend,0,0);
            float gaze = .18f*Mathf.Sin(phase)*(1-raise);
            body.SetInstanceShaderParameter(Pose,new Vector4(left,right,gaze,lean));
            body.SetInstanceShaderParameter(Motion,new Vector4(bend,0,raise,raise*model.Pulse));
        }
        model.Inside = true;
    }
}
