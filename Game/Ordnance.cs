using Godot;
using Redoubt;
using System;
using System.Collections.Generic;
using Side = Redoubt.Side;

// Visual dimensions in cells. Keep this table aligned with art/ordnance.py.
// Combat, navigation, AI and production continue to use Roster and Scenario.
internal readonly record struct Ordnance(string Title, string Model,
    float Radius=0, float Height=0, float Length=0, float Elevation=0)
{
    internal static Ordnance For(Kind kind, Side side) => (kind,side) switch
    {
        (Kind.Nest,Side.Blue) => new("MG-Nest · Vickers Mk I","Vickers Mk I"),
        (Kind.Nest,Side.Gold) => new("MG-Nest · Maxim MG 08","Maxim MG 08"),
        (Kind.Light,Side.Blue) => new("QF 18-Pounder","QF 18-Pounder",.144f,.254f,.431f,.131f),
        (Kind.Light,Side.Gold) => new("7,7 cm FK 96 n.A.","FK 96 n.A.",.144f,.254f,.391f,.112f),
        (Kind.Field,Side.Blue) => new("QF 4.5-inch Howitzer Mk I","4.5-inch Mk I",.171f,.302f,.314f,.314f),
        (Kind.Field,Side.Gold) => new("10,5 cm lFH 98/09","lFH 98/09",.171f,.302f,.284f,.265f),
        (Kind.Heavy,Side.Blue) => new("BL 6-inch 26 cwt Howitzer","6-inch 26 cwt",.194f,.353f,.401f,.412f),
        (Kind.Heavy,Side.Gold) => new("15 cm sFH 13 L/14","sFH 13 L/14",.194f,.353f,.354f,.373f),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    internal static string Name(Kind kind,Side side) =>
        kind.Outpost() ? For(kind,side).Title : kind.Info().Name;

    internal static string Role(Kind kind) => kind switch
    {
        Kind.Light => "Feldkanone", Kind.Field => "Feldhaubitze", Kind.Heavy => "Schwere Haubitze",
        _ => kind.Info().Name
    };

    internal Vector3 Muzzle() =>
        new(0,Height+(Length+.002f)*Mathf.Sin(Elevation),-.033f-(Length+.002f)*Mathf.Cos(Elevation));
}

internal sealed partial class Troops
{
    private static readonly StringName Firing = "firing", Bore = "bore";
    private readonly List<(MeshInstance3D Node,float Age)> gunWrecks = [];

    private void Operate(Model model, Piece p, int tick, bool running, bool moving,
        float distance, float delta, FigureMesh.Quality detail)
    {
        var root = model.Root;
        var body = model.Bodies[0];
        float age = (tick-p.LastAttack)*(float)Session.StepSeconds+betweenTicks;
        bool nest = p.Kind==Kind.Nest;
        float duration = nest ? 4f/9 : Math.Min(3,p.Stats.Cooldown*(float)Session.StepSeconds);
        bool firing = !moving && age<duration;
        bool shot = firing && model.Attack!=p.LastAttack;
        if (!moving && ((p.Assignment is FireOrder && !firing ? p.Target : null) ?? p.LastAim) is Cell aim)
            model.Yaw = Mathf.Atan2(p.Cell.X-aim.X,p.Cell.Y-aim.Y);
        float angle = model.Yaw-root.Rotation.Y;
        if (shot) model.Turn = angle;
        else if (running) model.Turn = Mathf.LerpAngle(model.Turn,angle,1-Mathf.Exp(-13*delta));
        body.SetInstanceShaderParameter(Swivel,model.Turn);

        float elevation = 0;
        if (nest)
        {
            if (shot)
            {
                model.BurstCount = p.LastAttack-model.Attack<=p.Stats.Cooldown ? model.BurstCount+1 : 1;
                if (model.BurstCount>=6 && detail!=FigureMesh.Quality.Distant)
                    Emit(root.Position+new Vector3(0,.27f,-.27f).Rotated(Vector3.Up,model.Yaw),.079f);
            }
        }
        else
        {
            var gun = Ordnance.For(p.Kind,p.Side);
            if (running && distance<.5f)
                model.Step = (model.Step+distance/gun.Radius)%Mathf.Tau;
            body.SetInstanceShaderParameter(Drift,new Vector3(model.Step,gun.Radius,gun.Height));
            body.SetInstanceShaderParameter(Bore,gun.Muzzle());
            // Lower for transport and for the loader, then return to the sights.
            float load = age/duration;
            elevation = moving ? .055f-gun.Elevation : firing ?
                (.134f-gun.Elevation)*(Mathf.SmoothStep(.15f,.45f,load)-Mathf.SmoothStep(.74f,1,load)) : 0;
            if (shot && age<.25f)
            {
                Emit(root.Position+gun.Muzzle().Rotated(Vector3.Up,model.Yaw),gun.Radius*1.52f);
                if (detail!=FigureMesh.Quality.Distant) Emit(root.Position,gun.Radius*.58f);
            }
        }
        if (shot) model.Attack=p.LastAttack;
        body.SetInstanceShaderParameter(Firing,new Vector4(firing ? 1+age : 0,elevation,
            moving ? 1 : 0,firing ? age/duration : 0));
        if (!VisibleMotion && (firing || Mathf.Abs(Mathf.AngleDifference(model.Turn,angle))>.005f))
            VisibleMotion=camera.IsPositionInFrustum(root.Position);
    }

    // Only fixed MG positions leave persistent cover in the simulation.
    // Use visible destruction events, never the disappearance of a contact.
    private void ShatterGun(BattleView view,Impact hit,Side side,FigureMesh.Quality detail)
    {
        var node = new MeshInstance3D
        {
            Position=Point(view,hit.At), Rotation=new(0,side==Side.Blue ? -Mathf.Pi/2 : Mathf.Pi/2,0),
            Mesh=meshes.Get(hit.Kind,side,detail,damage:Condition.Ruin)
        };
        holder.AddChild(node);
        node.SetInstanceShaderParameter(Damage,.83f);
        gunWrecks.Add((node,0));
    }

    private void FadeGuns(float dt)
    {
        for (int i=gunWrecks.Count-1;i>=0;i--)
        {
            var (node,age)=gunWrecks[i];
            age+=dt;
            if (age>=2.4f)
            {
                node.QueueFree();
                gunWrecks.RemoveAt(i);
            }
            else
            {
                node.Transparency=Mathf.SmoothStep(1.3f,2.4f,age);
                gunWrecks[i]=(node,age);
            }
        }
    }
}
