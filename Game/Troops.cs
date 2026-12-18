using Godot;
using Redoubt;
using System;
using System.Collections.Generic;
using System.Linq;
using Side = Redoubt.Side;

internal sealed partial class Troops
{
    private const float FigureScale = .74f;
    internal const float Centimetre = FigureScale * FigureMesh.Scale;
    private static readonly StringName Portrait = "portrait", Pose = "posture", Motion = "motion";

    private static readonly StringName Swivel = "swivel", Drift = "drift", Collapse = "collapse";

    private struct Leg
    {
        public readonly MeshInstance3D Hip, Knee;
        public Vector3 Rotation;
        public float Flex;

        public Leg(MeshInstance3D body, int side)
        {
            Hip = new() { Position = new Vector3(9.14f * side, FigureMesh.Hip, 0) * FigureMesh.Scale };
            Knee = new() { Position = Vector3.Down * ((FigureMesh.Hip - FigureMesh.Knee) * FigureMesh.Scale) };
            body.AddChild(Hip);
            Hip.AddChild(Knee);
        }
    }

    // Both field and window animation own the same nodes. Keep the last
    // values sent to Godot with those nodes and compare without a tolerance.
    private struct SoldierPose(MeshInstance3D body)
    {
        private Leg left = new(body, -1), right = new(body, 1);
        private Vector3 rotation;
        private Vector4 posture, motion;
        public Vector3 Position { get; private set; }
        public float Scale { get; private set; }
        private bool valid;
        private (float Walk, float Swing, float Bend, float Prone, float Bob) legs;

        public void Invalidate() => valid = false;

        public void SetMeshes(Mesh thigh, Mesh shin)
        {
            left.Hip.Mesh = right.Hip.Mesh = thigh;
            left.Knee.Mesh = right.Knee.Mesh = shin;
            Invalidate();
        }

        public void Form(Vector3 position, float scale)
        {
            // The first terrain sample needs the new global position.
            body.Position = Position = position;
            Scale = scale;
            Invalidate();
        }

        public void PoseLegs(float walk, float swing, float bend, float prone, float bob)
        {
            // Breathing and looking around do not move the legs.
            var next = (walk, walk==0 ? 0 : swing, bend, prone, bob);
            if (valid && legs==next) return;
            legs = next;
            PoseLeg(ref left, !valid, -1, walk, swing + Mathf.Pi, bend, prone, bob);
            PoseLeg(ref right, !valid, 1, walk, swing, bend, prone, bob);
        }

        public void Apply(Vector3 position, Vector3 turn, float scale, float gaze, float lean, Vector4 movement)
        {
            var pose = new Vector4(left.Rotation.X, right.Rotation.X, gaze, lean);
            if (!valid || Position != position) body.Position = position;
            if (!valid || Scale != scale) body.Scale = Vector3.One * scale;
            if (!valid || rotation != turn) body.Rotation = turn;
            if (!valid || posture != pose) body.SetInstanceShaderParameter(Pose, pose);
            if (!valid || motion != movement) body.SetInstanceShaderParameter(Motion, movement);
            Position = position;
            Scale = scale;
            rotation = turn;
            posture = pose;
            motion = movement;
            valid = true;
        }
    }

    private sealed class Model
    {
        public readonly Node3D Root = new();
        public readonly List<MeshInstance3D> Bodies = [];
        public SoldierPose[] Soldiers = [];
        private Vector3 troopScale;
        public FigureMesh.Quality? Level;
        public Cell Cell;
        public Vector3 From, Sway;
        public int Links, SampleTick = -1;
        public Condition Condition;
        public Flight? OldPose, Pose;
        public float Blend, Propeller;
        public float Turn, Fall;
        public bool Balloon, Inside, Bayonet;
        public Cell? WindowTarget;
        public MeshInstance3D? Light;
        public MeshInstance3D? Ring;
        public Vector4 RingStyle;
        public Vector3 Envelope => Root.Transform * (Vector3.Up * Models.Altitude + Sway);
        public float Travel, Duration;
        public bool Jump, Climb, Scramble, Descend;
        public float Step, Walk, Kneel, Prone, Raise, Yaw, Pulse;
        public int Attack = -100, BurstCount;

        public void ScaleTroop(Vector3 scale)
        {
            if (troopScale != scale)
                Root.Scale = troopScale = scale;
        }
    }

    private readonly Dictionary<int, Model> figures = [];
    private readonly Dictionary<int, Vector3> sidesteps = [];
    private readonly List<Model> falling = [];
    private readonly Models meshes = new();
    private readonly FigureMesh soldiers = new();
    private readonly Landscape landscape;
    private readonly Camera3D camera;
    private readonly Node3D holder = new();
    private readonly List<MeshInstance3D> previews = [];
    private readonly StandardMaterial3D valid = PreviewColor(new("77e8bd98"));
    private readonly StandardMaterial3D invalid = PreviewColor(new("ff684eaa"));
    private readonly List<(MeshInstance3D Puff, float Age, float Size, float Drift)> smoke = [];
    private readonly QuadMesh dust = new() { Size = new(1.69f, 1.69f) };
    private int lastTick = -1;
    private double phase;
    internal bool MarkersMoving { get; private set; }
    internal bool VisibleMotion { get; private set; }
    internal bool EffectsMoving => falling.Count > 0 || gunWrecks.Count > 0 || debris.Count > 0 || smoke.Count > 0;

    public Troops(Node3D parent, Landscape landscape, Camera3D camera)
    {
        this.landscape = landscape;
        this.camera = camera;
        dust.Material = landscape.GrainMaterial("res://Dust.gdshader");
        landscape.BindHeights(ringMaterial);
        ringMesh.Material = ringMaterial;
        parent.AddChild(holder);
        PrepareBlasts();
    }

    private static StandardMaterial3D PreviewColor(Color color) => new()
    {
        AlbedoColor = color, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
    };

    private static Vector3 Point(BattleView view, Cell cell) => new(cell.X, view.Ground(cell) + (view.Map.Board.Trenches.Contains(cell) ? .034f : .002f), cell.Y);

    public void Preview(BattleView view, Kind? kind, Cell cell, Cell? start = null)
    {
        foreach (var old in previews) old.Hide();
        if (kind is not Kind type || !view.Board.Contains(cell)) return;
        var path = Battle.ConstructionPath(type.Barrier() ? start ?? cell : cell,cell);
        for (int i=0;i<path.Length;i++)
        {
            if (i==previews.Count)
            {
                var node = new MeshInstance3D { CastShadow=GeometryInstance3D.ShadowCastingSetting.Off };
                holder.AddChild(node);
                previews.Add(node);
            }
            var ghost = previews[i];
            var site = path[i];
            ghost.Position = type==Kind.Factory ? Foundation(view,Footprint.Site(type,site)) :
                Point(view,site)+Vector3.Up*.03f;
            int links = 0;
            if (type.Barrier())
            {
                links = view.Links(view.Side,type,site);
                if (i>0) links |= BattleView.Link(site,path[i-1]);
                if (i+1<path.Length) links |= BattleView.Link(site,path[i+1]);
            }
            ghost.Mesh = meshes.Get(type,view.Side,FigureMesh.Quality.Distant,links);
            var error = type.Barrier() ? Battle.SectionError(view,type,site) : Battle.PlacementError(view,type,site);
            ghost.MaterialOverride = error==null ? valid : invalid;
            ghost.Rotation = new(0,type==Kind.Nest && view.Side==Side.Gold ? 1.571f :
                type is Kind.Nest or Kind.Balloon ? -1.571f : 0,0);
            ghost.Show();
        }
    }

    private static Vector3 Foundation(BattleView view, Footprint area) =>
        new(area.CenterX, view.Map.Grade(area.CenterX, area.CenterY)+.002f, area.CenterY);

    public Vector3 Position(Piece piece, BattleView view) => figures.TryGetValue(piece.Id, out var model)
        ? model.Balloon ? model.Envelope : piece.Kind == Kind.Biplane ? model.Bodies[0].GlobalPosition :
            model.Root.Position : piece.Opposite!=null ? Foundation(view,piece.Area) : Point(view, piece.Cell);

    internal Vector3 AirPosition(BattleView view, Cell cell, Kind kind)
    {
        foreach (var piece in view.Own)
            if (piece.Cell == cell && piece.Kind == kind)
                return Position(piece, view);
        foreach (var piece in view.Contacts)
            if (piece.Cell == cell && piece.Kind == kind)
                return Position(piece, view);
        if (kind == Kind.Balloon)
            foreach (var lost in falling)
                if (lost.Cell == cell)
                    return lost.Envelope;
        return Point(view, cell) + Vector3.Up * (kind == Kind.Balloon ? Models.Altitude : 2.45f);
    }

    internal MeshInstance3D InspectionModel(int id) => figures[id].Bodies[0];

    public void Reset()
    {
        foreach (var figure in figures.Values)
            figure.Root.QueueFree();
        foreach (var puff in smoke)
            puff.Puff.QueueFree();
        foreach (var loss in falling)
            loss.Root.QueueFree();
        foreach (var structure in structures.Values)
            structure.Node.QueueFree();
        structures.Clear();
        foreach (var part in debris)
            part.Node.QueueFree();
        debris.Clear();
        foreach (var wreck in gunWrecks) wreck.Node.QueueFree();
        gunWrecks.Clear();
        lastBuildings = null;
        falling.Clear();
        smoke.Clear();
        figures.Clear();
        MarkersMoving = VisibleMotion = false;
        phase = 0;
        lastTick = -1;
        foreach (var ghost in previews) ghost.Hide();
    }

    private Model Create(Piece p, Vector3 position)
    {
        var model = new Model { Cell = p.Cell, Balloon = p.Kind == Kind.Balloon };
        holder.AddChild(model.Root);
        model.Root.Position = position;
        model.Root.Rotation = new(0, p.Kind.Barrier() || p.Kind is Kind.HQ or Kind.Airfield or Kind.Barracks or Kind.Factory ? 0 :
            model.Balloon || p.Side == Side.Blue ? -1.571f : 1.571f, 0);
        model.Yaw = model.Root.Rotation.Y;
        int count = p.Kind switch { Kind.Infantry => 3, Kind.Sniper or Kind.Flame or Kind.Pioneer => 2, _ => 1 };
        if (p.Kind.GroundTroop()) model.Soldiers = new SoldierPose[count];
        for (int i = 0; i < count; i++)
        {
            var body = new MeshInstance3D();
            model.Root.AddChild(body);
            model.Bodies.Add(body);
            if (p.Kind.Outpost()) body.ExtraCullMargin = .35f;
            if (model.Balloon)
                body.ExtraCullMargin = 1.5f;
            if (!p.Kind.GroundTroop())
                continue;
            // Allow for the torso extending past its standing bounds when prone.
            body.ExtraCullMargin = .61f;
            model.Soldiers[i] = new SoldierPose(body);
            Formation(model,p,i,count);
        }
        return model;
    }

    public void Update(BattleView view, bool running, float delta, float zoom, double skippedTime = 0)
    {
        // Ambient movement runs continuously. A new action must not start
        // a quarter second into its animation because the previous tick was idle.
        if (running)
            phase += delta + skippedTime;
        if (MarkersMoving || VisibleMotion || EffectsMoving)
            delta += (float)skippedTime;
        MarkersMoving = VisibleMotion = false;
        var detail = FigureMesh.Detail(zoom);
        bool changed = view.Tick != lastTick;
        UpdateBlasts(view, running, changed, delta, zoom);
        if (changed)
        {
            lastTick = view.Tick;
            var visible=view.Own.Concat(view.Contacts);
            var shown = visible.Select(p => p.Id).ToHashSet();
            // Keep the guard at the centre. Split the passing squads across
            // the field so their figures and selection rings remain distinct.
            sidesteps.Clear();
            var squads=visible.Where(p=>p.Kind.GroundTroop() && !p.Underground(view.Tick));
            foreach (var group in squads.GroupBy(p=>p.Cell).Where(g=>g.Count()>1))
            {
                int index=0;
                foreach (var p in group.OrderBy(p=>p.MoveAt>view.Tick).ThenBy(p=>p.Id).Skip(1))
                {
                    float angle=Mathf.Tau*index++/(group.Count()-1);
                    sidesteps[p.Id]=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*.28f;
                }
            }
            foreach (var id in figures.Keys.Where(id => !shown.Contains(id)).ToArray())
            {
                var lost = figures[id];
                lost.Ring?.Hide();
                if (lost.Balloon && view.Impacts.Any(hit => hit.Destroyed && hit.Kind == Kind.Balloon && hit.At == lost.Cell))
                {
                    Emit(lost.Envelope, .74f);
                    falling.Add(lost);
                }
                else
                    lost.Root.QueueFree();
                figures.Remove(id);
            }
            foreach (var hit in view.Impacts)
            {
                if (hit.Destroyed && hit.Kind.Artillery() && hit.Loss is Side owner)
                    ShatterGun(view,hit,owner,detail);
                if (hit.Destroyed && hit.Kind is Kind.HQ or Kind.Airfield or Kind.Barracks or Kind.Factory)
                    BreakApart(hit.Kind==Kind.HQ && hit.Loss is Side lostSide ?
                        Foundation(view,view.Map.Headquarters(lostSide)) : hit.Kind==Kind.Factory ?
                        Foundation(view,Footprint.Site(hit.Kind,hit.At)) : Point(view,hit.At),Condition.Ruin,true,detail);
                if (hit.Destroyed ? hit.Loss != null && hit.Kind is not (Kind.Balloon or Kind.Flame) : hit.Kind == Kind.Flame)
                    Emit(Point(view, hit.At), hit.Destroyed ? .59f : .29f);
                if (hit.Kind.Artillery() || hit.Kind == Kind.Biplane || hit.From == hit.At)
                    continue;
                var actor = view.Own.Concat(view.Contacts).FirstOrDefault(p => p.Cell == hit.From && p.Kind == hit.Kind);
                if (actor != null && figures.TryGetValue(actor.Id, out var model))
                {
                    float yaw = Mathf.Atan2(hit.From.X - hit.At.X, hit.From.Y - hit.At.Y);
                    model.Yaw = yaw;
                    if (!actor.Kind.GroundTroop() && !actor.Kind.Outpost())
                        model.Root.Rotation = new(0, yaw, 0);
                }
            }
        }
        if (running || view.Finished)
        {
            AnimateFalling(delta);
            FadeGuns(delta);
            AnimateSmoke(delta);
            Settle(delta);
        }
        UpdateBuildings(view, detail);
        foreach (var piece in view.Own)
            Place(piece);
        foreach (var piece in view.Contacts)
            Place(piece);

        void Place(Piece p)
        {
            bool plane = p.Kind == Kind.Biplane;
            bool ready = p.Ready(view.Tick);
            var position = p.Opposite!=null ? Foundation(view,p.Area) : Point(view,p.Cell);
            float clock = (float)phase + p.Id;
            if (!figures.TryGetValue(p.Id, out var model))
                figures[p.Id] = model = Create(p, position);
            int links = p.Kind.Barrier() && ready && (changed || model.Level == null)
                ? view.Links(p.Side, p.Kind, p.Cell) : model.Links;
            var state = p.Kind.Mobile() ? Condition.Intact : Buildings.State(p.Health, p.Stats.Health);
            bool bayonet = view.BayonetActive(p);
            if (model.Level != detail || links != model.Links || model.Condition != state || model.Bayonet != bayonet)
            {
                if (state > model.Condition && model.Level != null)
                {
                    Emit(position + Vector3.Up * .344f,.346f);
                    if (p.Kind is Kind.HQ or Kind.Airfield or Kind.Barracks or Kind.Factory)
                        BreakApart(position,state,true,detail);
                }
                model.Condition = state;
                model.Bayonet = bayonet;
                model.Links = links;
                for (int i = 0; i < model.Bodies.Count; i++)
                {
                    var body = model.Bodies[i];
                    if (p.Kind.GroundTroop())
                    {
                        body.Mesh = soldiers.Get(p.Kind, p.Side, detail, grade:p.Grade, bayonet:bayonet);
                        body.SetInstanceShaderParameter(Portrait, (float)((i + p.Id) % 3));
                        model.Soldiers[i].SetMeshes(
                            soldiers.Get(p.Kind, p.Side, detail, FigureMesh.Part.Thigh),
                            soldiers.Get(p.Kind, p.Side, detail, FigureMesh.Part.Shin));
                    }
                    else
                    {
                        body.Mesh = meshes.Get(p.Kind, p.Side, detail, links,
                            p.Kind is Kind.HQ or Kind.Airfield or Kind.Barracks or Kind.Factory ? state : Condition.Intact);
                        if (p.Kind.Outpost() || p.Kind is Kind.HQ or Kind.Airfield or Kind.Barracks or Kind.Factory)
                            body.SetInstanceShaderParameter("ensign",(int)view.Map.Ensign(p.Side));
                        if (!plane)
                            body.SetInstanceShaderParameter(Damage, (float)state * .25f);
                    }
                }
                model.Level = detail;
            }
            var root = model.Root;
            if (p.Kind.GroundTroop())
            {
                bool visible = root.Visible;
                if (p.Underground(view.Tick))
                {
                    if (visible) root.Hide();
                    root.Position = Point(view,p.Shelter!.Door);
                    return;
                }
                position+=sidesteps.GetValueOrDefault(p.Id);
                if (!visible)
                {
                    root.Show();
                    foreach (ref var soldier in model.Soldiers.AsSpan()) soldier.Invalidate();
                    root.Position = position-Vector3.Up*.29f;
                    model.Travel = model.Duration;
                }
                if (p.Shelter is { } visit)
                {
                    MarkersMoving = true;
                    var path = visit.Trail;
                    float walk = Mathf.Clamp(path.Length+view.Tick-visit.InsideAt+
                        betweenTicks*Battle.TicksPerSecond,0,path.Length);
                    int i = Math.Min((int)walk,path.Length-1);
                    var next = Point(view,path[Math.Min(i+1,path.Length-1)]);
                    if (i==path.Length-1)
                        next -= Vector3.Up*.36f;
                    position = Point(view,path[i]).Lerp(next,walk-i);
                    root.Position = position;
                }
            }
            if (plane && p.Flight is Flight flight)
            {
                root.Visible = ready;
                if (ready)
                {
                    AnimateFlight(model, flight, view, running, delta);
                    if (flight.Phase != FlightPhase.Parked || model.Blend < 1 && model.OldPose != flight)
                    {
                        MarkersMoving = true;
                        if (!VisibleMotion) VisibleMotion = camera.IsPositionInFrustum(root.Position);
                    }
                }
                return;
            }
            if (p.Kind is Kind.HQ or Kind.Airfield or Kind.Barracks or Kind.Factory)
                model.Bodies[0].SetInstanceShaderParameter(Drift,
                    new Vector3(clock*2.7f, clock*3.1f, .036f*Mathf.Sin(2.6f*clock)));
            if (model.Inside && !p.Garrisoned)
            {
                model.Inside = false;
                model.WindowTarget = null;
                model.Light?.Hide();
                for (int i = 0; i < model.Bodies.Count; i++)
                    Formation(model,p,i,model.Bodies.Count);
            }
            var previous = root.Position;
            bool rolling = p.RollFrom!=null;
            if (p.RollFrom is Cell factory)
            {
                float t = Mathf.Clamp((view.Tick-p.ReadyAt+betweenTicks*Battle.TicksPerSecond)/Battle.RollTicks,0,1);
                var gate = Foundation(view,Footprint.Site(Kind.Factory,factory));
                var current = gate.Lerp(position,t);
                // Leave the central doorway straight before turning onto one of the two exit cells.
                current.X = Mathf.Lerp(gate.X,position.X,Mathf.SmoothStep(.4f,1,t));
                current.Y += .045f*(1-Mathf.SmoothStep(.55f,.83f,t));
                root.Position = position = current;
                model.Yaw = Mathf.Pi + (p.Cell.X-gate.X)*Mathf.Sin(Mathf.Pi*Mathf.SmoothStep(.4f,1,t));
                model.Turn = model.Yaw-root.Rotation.Y;
                MarkersMoving = true;
            }
            var offset = position - previous;
            bool walking = offset.Length() > .015f;
            if (!VisibleMotion && (walking || rolling || p.Shelter != null))
                VisibleMotion = camera.IsPositionInFrustum(previous);
            MarkersMoving |= walking || model.Balloon;
            if ((p.Kind.GroundTroop() || p.Kind.Artillery()) && p.Cell != model.Cell)
            {
                var trenches = view.Map.Board.Trenches;
                model.Jump = !trenches.Contains(model.Cell) && trenches.Contains(p.Cell) && !view.Breaches.Contains(p.Cell);
                model.Climb = trenches.Contains(model.Cell) && !trenches.Contains(p.Cell) && !view.Breaches.Contains(model.Cell);
                model.Scramble = view.Map.Crater(model.Cell);
                model.Descend = view.Map.Crater(p.Cell);
                model.Duration = view.Map.TravelTicks(model.Cell, p.Cell) * (float)Session.StepSeconds *
                    (p.Kind.Artillery() ? 2 : 1);
                model.From = root.Position;
                model.Cell = p.Cell;
                model.Travel = 0;
            }
            if (walking && running)
            {
                if (model.Travel < model.Duration)
                {
                    model.Travel += delta;
                    float t = Math.Min(1, model.Travel / model.Duration);
                    var current = model.From.Lerp(position, t);
                    if (model.Scramble || model.Descend ||
                        !model.Jump && !model.Climb && !view.Map.Board.Trenches.Contains(p.Cell))
                        current.Y = landscape.FloorAt(current) + .003f;
                    if (model.Jump)
                        current.Y += .31f * Mathf.Sin(Mathf.Pi * t);
                    if (model.Climb)
                        current.Y = Mathf.Lerp(model.From.Y, position.Y + .09f, Mathf.SmoothStep(.06f, .52f, t))
                            - .09f * Mathf.SmoothStep(.52f, .85f, t);
                    root.Position = current;
                }
                else
                    root.Position = root.Position.MoveToward(position, delta * 1.45f);
                if (Mathf.Abs(offset.X) + Mathf.Abs(offset.Z) > .02f)
                {
                    if (view.Tick - p.LastAttack > 2)
                        model.Yaw = Mathf.Atan2(-offset.X, -offset.Z);
                }
            }
            if (p.Garrisoned)
            {
                if (changed)
                    foreach (var hit in view.Impacts)
                        if (!hit.Destroyed && hit.From == p.Cell && hit.Kind == p.Kind && hit.At != hit.From)
                        {
                            model.WindowTarget = hit.At;
                            Emit(WindowPoint(view,p.Cell,hit.At),.094f);
                        }
                if (model.Inside || root.Position.DistanceTo(position) < .42f || p.Firing(view.Tick))
                {
                    AtWindows(model,p,view,running ? delta : 0,clock);
                    return;
                }
            }
            float progress = ready ? 1 : 1f - (p.ReadyAt - view.Tick) / (float)p.Stats.BuildTicks;
            var scale = new Vector3(1, .16f + .84f * progress, 1);
            if (p.Kind.GroundTroop()) model.ScaleTroop(scale * FigureScale);
            else root.Scale = scale;
            if (p.Kind.Barrier())
            {
                var map = view.Map;
                var at = p.Cell;
                float dx = map.Grade(at.X+.5f,at.Y)-map.Grade(at.X-.5f,at.Y);
                float dz = map.Grade(at.X,at.Y+.5f)-map.Grade(at.X,at.Y-.5f);
                root.Basis = new Basis(new(1,dx,0),new(0,.16f+.84f*progress,0),new(0,dz,1));
            }
            if (model.Balloon)
            {
                float ascent = Mathf.SmoothStep(.32f, 1, progress);
                root.Scale = Vector3.One * (.34f + .66f * Mathf.SmoothStep(0, .45f, progress));
                model.Sway = new Vector3(.122f * Mathf.Sin(clock * .72f),
                    -1.18f * (1 - ascent) + .061f * Mathf.Sin(clock * 1.04f), .077f * Mathf.Cos(clock * .57f));
                model.Bodies[0].SetInstanceShaderParameter(Drift, model.Sway);
            }
            if (p.Kind.Outpost())
                Operate(model,p,view.Tick,running,rolling || walking,previous.DistanceTo(root.Position),delta,detail);
            if (!p.Kind.GroundTroop())
                return;

            bool moving = walking && model.Travel < model.Duration;
            float dt = running ? delta : 0;
            if (running)
            {
                var previousRotation = root.Rotation;
                var rotation = new Vector3(0, Mathf.LerpAngle(previousRotation.Y, model.Yaw, 1 - Mathf.Exp(-14 * dt)), 0);
                if (previousRotation != rotation) root.Rotation = rotation;
                model.Step += previous.DistanceTo(root.Position) * 13.45f;
            }
            bool shooting = p.Firing(view.Tick) && p.Repairing == null;
            if (p.Repairing is int id && view.Own.FirstOrDefault(b => b.Id == id) is Piece site)
                model.Yaw = Mathf.Atan2(p.Cell.X - site.Cell.X, p.Cell.Y - site.Cell.Y);
            bool trench = view.Map.Board.Trenches.Contains(p.Cell) && !view.Breaches.Contains(p.Cell);
            if (shooting && model.Attack != p.LastAttack)
            {
                model.Attack = p.LastAttack;
                model.Pulse = 1;
            }
            var stance = moving ? Posture.Stand : view.Stance(p);
            model.Walk = Mathf.MoveToward(model.Walk, moving ? 1 : 0, dt * 7);
            model.Prone = Mathf.MoveToward(model.Prone, stance == Posture.Prone ? 1 : 0, dt * 2.45f);
            model.Kneel = Mathf.MoveToward(model.Kneel, stance == Posture.Kneel ? 1 : 0, dt * 3.15f);
            model.Raise = Mathf.MoveToward(model.Raise, shooting ? 1 : 0, dt * (shooting ? 6 : 3));
            model.Pulse = Mathf.MoveToward(model.Pulse, 0, dt * 4.5f);
            if (!VisibleMotion && (model.Walk > 0 || model.Prone is > 0 and < 1 || model.Kneel is > 0 and < 1 ||
                model.Raise > 0 || p.Repairing != null || p.Treating != null && p.Station == null))
                VisibleMotion = camera.IsPositionInFrustum(root.Position);
            bool crossing = moving && (model.Jump || model.Climb);
            float slope = moving && (model.Scramble || model.Climb) ?
                Mathf.Sin(Mathf.Pi * model.Travel / model.Duration) : 0;
            for (int i = 0; i < model.Bodies.Count; i++)
            {
                var body = model.Bodies[i];
                ref var soldier = ref model.Soldiers[i];
                float time = clock + i * 1.29f;
                float swing = model.Step + i * 2.16f;
                float stagger = i * .054f;
                float prone = Mathf.SmoothStep(.38f + stagger, 1, model.Prone);
                float bend = Mathf.Max(Mathf.SmoothStep(stagger, 1, model.Kneel),
                    Mathf.SmoothStep(stagger, .51f + stagger, model.Prone));
                float kneel = bend * (1 - prone);
                float raise = Mathf.Max(Mathf.SmoothStep(.18f, .74f, model.Prone),
                    Mathf.SmoothStep(stagger, 1, model.Raise));
                float kick = model.Pulse * raise;
                float bob = model.Walk * (4.8f * Mathf.Cos(2 * swing) - 5.4f);
                soldier.PoseLegs(model.Walk, swing, bend, prone, bob);
                // Steady the torso as the weapon comes up. At full aim neither
                // breathing nor looking around needs a new posture each frame.
                float gaze = 0, breath = 0;
                if (raise < 1)
                {
                    gaze = (.19f * Mathf.Sin(time * .77f) + .13f * Mathf.Cos(time * .43f)) * (1 - raise);
                    breath = .012f * Mathf.Sin(2 * time) * (1 - raise);
                }
                float lean = .021f + breath + .19f * slope
                    + model.Walk * ((trench ? .34f : .12f) + Mathf.Sin(2 * swing) * .026f)
                    + kneel * (trench ? .58f - raise * .41f : .23f - raise * .09f) + .068f * raise;
                lean = Mathf.Lerp(lean, 1.29f, prone);
                if (p.Repairing != null || p.Treating!=null && p.Station==null)
                    lean += .24f + .11f * Mathf.Sin(time*5);
                float drop = 42 * kneel + 80 * prone - bob;
                var local = soldier.Position;
                float floor = ready && !trench && !crossing ?
                    Mathf.Clamp(landscape.FloorAt(body.GlobalPosition) - root.Position.Y, -.13f, .13f) : 0;
                local.Y = floor / FigureScale - drop * FigureMesh.Scale * soldier.Scale;
                float spread = i == 0 ? -.05f : i == 1 ? .23f : -.25f;
                var rotation = new Vector3(0, spread * (1 - .84f * raise) + .053f * Mathf.Sin(swing) * model.Walk,
                    .038f * Mathf.Cos(swing) * model.Walk);
                soldier.Apply(local, rotation, soldier.Scale, gaze, lean, new(kneel, prone, raise, kick));
            }
        }
    }

    private static void AnimateFlight(Model model, Flight pose, BattleView view, bool running, float delta)
    {
        if (model.SampleTick != view.Tick)
        {
            model.OldPose = running && model.SampleTick == view.Tick - 1 ? model.Pose : pose;
            model.Pose = pose;
            model.SampleTick = view.Tick;
            model.Blend = 0;
        }
        if (running)
            model.Blend = Mathf.Min(1, model.Blend + delta * Battle.TicksPerSecond);
        float t = model.Blend;
        var last = model.OldPose ?? pose;
        float x = Mathf.Lerp(last.Position.X,pose.Position.X,t);
        float z = Mathf.Lerp(last.Position.Y,pose.Position.Y,t);
        float height = Mathf.Lerp(last.Height,pose.Height,t);
        float scale = .332f + .668f * Mathf.SmoothStep(0,2.25f,height);
        float pitch = Mathf.Lerp(last.Pitch,pose.Pitch,t);
        float course = Mathf.LerpAngle(last.Course,pose.Course,t);
        float bank = Mathf.Lerp(last.Bank,pose.Bank,t);
        float throttle = Mathf.Lerp(last.Throttle,pose.Throttle,t);
        float wheels = .08f + .218f * Mathf.Cos(pitch) - .229f * Mathf.Sin(pitch);
        model.Root.Position = new(x,view.Map.Grade(x,z) + .043f + wheels * scale + height,z);
        model.Root.Rotation = new(pitch,-Mathf.Pi*.5f-course,bank);
        model.Root.Scale = Vector3.One * scale;
        if (running)
            model.Propeller = (model.Propeller + throttle * delta * 39) % Mathf.Tau;
        model.Bodies[0].SetInstanceShaderParameter(Swivel, model.Propeller + .46f);
    }

    private static void PoseLeg(ref Leg leg, bool initial, float side, float walk,
        float rhythm, float kneel, float prone, float bob)
    {
        // Set the foot on the ground during the support phase, then lift it on the return arc.
        float reach = Mathf.Lerp(side * 9.5f, 41 * Mathf.Sin(rhythm), walk);
        float lift = walk * 18 * Mathf.Max(0, Mathf.Cos(rhythm));
        float down = FigureMesh.Hip - .55f + bob - lift;
        float thigh = FigureMesh.Hip - FigureMesh.Knee;
        float cosine = (reach * reach + down * down - thigh * thigh - FigureMesh.Knee * FigureMesh.Knee)
            / (2 * thigh * FigureMesh.Knee);
        float flex = Mathf.Acos(Mathf.Clamp(cosine, -1, 1));
        float angle = Mathf.Atan2(reach, down) + Mathf.Atan2(FigureMesh.Knee * Mathf.Sin(flex),
            thigh + FigureMesh.Knee * Mathf.Cos(flex));
        angle = Mathf.Lerp(angle, side < 0 ? 1.5f : -.18f, kneel);
        flex = Mathf.Lerp(flex, side < 0 ? 1.47f : 1.65f, kneel);
        angle = Mathf.Lerp(angle, -1.44f, prone);
        flex = Mathf.Lerp(flex, .33f, prone);
        var rotation = new Vector3(angle, -(.115f + .18f * kneel - .36f * prone) * side, .032f * side);
        if (initial || rotation != leg.Rotation)
            leg.Hip.Rotation = leg.Rotation = rotation;
        if (initial || flex != leg.Flex)
        {
            leg.Knee.Rotation = new(-flex, 0, 0);
            leg.Flex = flex;
        }
    }

    private void AnimateFalling(float dt)
    {
        for (int i = falling.Count - 1; i >= 0; i--)
        {
            var loss = falling[i];
            loss.Fall += dt / 1.24f;
            if (loss.Fall >= 1)
            {
                Emit(loss.Root.Position, .38f);
                loss.Root.QueueFree();
                falling.RemoveAt(i);
                continue;
            }
            float t = loss.Fall;
            var body = loss.Bodies[0];
            body.SetInstanceShaderParameter(Drift, loss.Sway.Lerp(new(.23f, -2.02f, .29f), t * t));
            body.SetInstanceShaderParameter(Collapse, t);
            body.Transparency = Mathf.SmoothStep(.72f, 1, t);
        }
    }

    private void Emit(Vector3 position, float scale)
    {
        for (int i = 0; i < 5; i++)
        {
            var puff = new MeshInstance3D
            {
                Mesh = dust, Position = position + new Vector3(Mathf.Sin(i) * .116f, .115f, Mathf.Cos(i) * .132f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            holder.AddChild(puff);
            float size = scale * (.53f + .1f * i);
            puff.Scale = Vector3.One * size * .38f;
            puff.Transparency = .31f;
            smoke.Add((puff, 0, size, .3f + .12f * i));
        }
    }

    private void AnimateSmoke(float dt)
    {
        for (int i = smoke.Count - 1; i >= 0; i--)
        {
            var (puff, age, size, drift) = smoke[i];
            age += dt;
            if (age >= 1.5f)
            {
                puff.QueueFree();
                smoke.RemoveAt(i);
                continue;
            }
            puff.Position += new Vector3(.19f, drift, -.08f) * dt;
            puff.Scale = Vector3.One * size * (.38f + age);
            puff.Transparency = .31f + .69f * age / 1.5f;
            smoke[i] = (puff, age, size, drift);
        }
    }
}
