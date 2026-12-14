using Godot;
using Redoubt;
using System.Collections.Generic;
using System.Linq;
using Side = Redoubt.Side;

internal sealed partial class Troops
{
    private static readonly StringName Damage = "damage";
    private readonly Dictionary<Cell, (MeshInstance3D Node, Condition Stage)> structures = [];
    private BattleView? lastBuildings;
    private FigureMesh.Quality? previousQuality;

    private readonly List<(MeshInstance3D Node, Vector3 Velocity, float Floor, float Spin)> debris = [];
    private readonly BoxMesh plank = Chip("5c4131", new(.126f,.015f,.031f));
    private readonly BoxMesh brick = Chip("995941", new(.07f,.031f,.038f));

    private static BoxMesh Chip(string color,Vector3 size) => new()
    {
        Size = size, Material = new StandardMaterial3D { AlbedoColor = new(color), Roughness = .93f }
    };

    private void BreakApart(Vector3 origin, Condition state, bool timber, FigureMesh.Quality quality)
    {
        if (quality == FigureMesh.Quality.Distant)
            return;
        // The break travels from the nearest eave to the far corner.
        var start = new Vector3(.35f-.143f*(int)state, .632f-.081f*(int)state, .215f);
        int count = 4+2*(int)state;
        for (int i = 0; i < count && debris.Count < 72; i++)
        {
            var direction = new Vector3(Mathf.Cos(i*2.4f),0,Mathf.Sin(i*2.4f));
            var part = new MeshInstance3D
            {
                Position = origin + start + direction*.102f,
                Mesh = timber || i%3 == 0 ? plank : brick,
                Scale = Vector3.One*(.63f+.28f*(i%3)), Rotation = direction*2.4f
            };
            holder.AddChild(part);
            var speed = direction*(.47f+.25f*Mathf.Sin(3.1f*i)) + Vector3.Up*(.24f+.19f*(i%5));
            debris.Add((part,speed,origin.Y+.035f,6f*Mathf.Cos(5*i)));
        }
    }

    private void Settle(float dt)
    {
        var gravity = 5.32f*Vector3.Down;
        for (int i = debris.Count-1; i >= 0; i--)
        {
            var (part,velocity,floor,spin) = debris[i];
            part.Position += dt*(velocity + .5f*dt*gravity);
            part.Rotation += new Vector3(.64f,1,-.28f)*spin*dt;
            if (part.Position.Y > floor)
                debris[i] = (part,velocity+gravity*dt,floor,spin);
            else
            {
                part.QueueFree();
                debris.RemoveAt(i);
            }
        }
    }

    private static float HouseAngle(Cell cell) => -.064f + .043f*Buildings.Style(cell);

    private void UpdateBuildings(BattleView view, FigureMesh.Quality quality)
    {
        if (ReferenceEquals(view,lastBuildings) && quality == previousQuality)
            return;
        lastBuildings = view;
        previousQuality = quality;
        foreach (var cell in structures.Keys.Where(c =>
            !view.Houses.ContainsKey(c) && !view.Wrecks.ContainsKey(c)).ToArray())
        {
            structures[cell].Node.QueueFree();
            structures.Remove(cell);
        }
        foreach (var (cell,hp) in view.Houses)
            Show(cell, null, view.Side, Buildings.State(hp, Buildings.HouseHealth));
        foreach (var (cell,wreck) in view.Wrecks)
            Show(cell, wreck.Kind, wreck.Side, Condition.Ruin);

        void Show(Cell cell, Kind? type, Side side, Condition state)
        {
            int style = type == null ? Buildings.Style(cell) : 0;
            bool open = type == null && state != Condition.Ruin && view.Occupant(cell) != null;
            var mesh = meshes.Get(type,side,quality,style,state,open);
            if (!structures.TryGetValue(cell,out var item))
            {
                var area = view.Map.Headquarters(side);
                var center = type==Kind.HQ && cell==area.Anchor ? Foundation(view,area) : Point(view,cell);
                item = (new MeshInstance3D { Position = center },state);
                holder.AddChild(item.Node);
            }
            if (item.Node.Mesh == mesh)
                return;
            if (state > item.Stage)
            {
                Emit(item.Node.Position+Vector3.Up*.203f, state == Condition.Ruin ? .71f : .415f);
                BreakApart(item.Node.Position,state,false,quality);
            }
            var node = item.Node;
            node.Mesh = mesh;
            node.Rotation = new(0,type == null ? HouseAngle(cell) : 0,0);
            node.SetInstanceShaderParameter(Damage,state == Condition.Ruin ? .73f : .25f*(float)state);
            structures[cell] = (node,state);
        }
    }
}
