using System.Numerics;
using static System.MathF;

namespace Redoubt;

public enum FlightPhase { Parked, Takeoff, Climb, Outbound, Orbit, Returning, Holding, Approach, Rollout }

// Distances are in board cells. The renderer interpolates consecutive simulation poses.
public sealed record Flight(FlightPhase Phase, Vector2 Position, float Course, float Height = 0,
    float Pitch = 0, float Bank = 0, float Throttle = 0)
{
    internal Cell Field { get; init; }
    internal Cell? Requested { get; init; }
    internal int Age { get; init; }
    internal FlightPath? Path { get; init; }
    internal float Travel { get; init; }
    public bool OnGround => Phase is FlightPhase.Parked or FlightPhase.Takeoff or FlightPhase.Rollout;
    public bool OnMission => Phase is FlightPhase.Outbound or FlightPhase.Orbit;
    public string Label => Phase switch
    {
        FlightPhase.Parked => "Startbereit", FlightPhase.Takeoff => "Startlauf",
        FlightPhase.Climb => "Steigflug", FlightPhase.Outbound => "Anflug",
        FlightPhase.Orbit => "Überflug", FlightPhase.Returning => "Rückflug",
        FlightPhase.Holding => "Warteschleife", FlightPhase.Approach => "Landeanflug",
        _ => "Ausrollen"
    };

    internal bool RunwayBusy(Cell field, bool ready) => Field == field &&
        (!ready || Phase is FlightPhase.Takeoff or FlightPhase.Approach or FlightPhase.Rollout);

    public static int Direction(Board board, Cell cell) => cell.X < board.Width / 2 ? 1 : -1;
    internal static Vector2 Strip(Cell field, int direction, float distance) =>
        new(field.X + direction * distance, field.Y + .228f);
    internal static Flight Parked(Board board, Cell field)
    {
        int d = Direction(board, field);
        return new Flight(FlightPhase.Parked, Strip(field,d,-.29f), d == 1 ? 0 : PI, Pitch: .17f)
            { Field = field };
    }

    internal Flight Contact() => new(Phase, Position, Course, Height, Pitch, Bank, Throttle);
    internal Flight Order(Cell? field) => this with { Requested = field,
        Path = OnMission || Phase == FlightPhase.Returning ? null : Path };
}

// Two arcs joined by their common tangent. This avoids reversing the nose at a
// waypoint, even when the new destination lies directly behind the aircraft.
internal sealed record FlightPath(Vector2 Start, float Heading, int Sign, float Turn, float Straight, float Finish)
{
    internal const float Radius = 1.32f;
    internal float Length => Turn + Straight + Finish;
    private static Vector2 Axis(float angle) => new(Cos(angle), Sin(angle));
    private static Vector2 Left(float angle) => new(-Sin(angle), Cos(angle));
    private static float Arc(float angle)
    {
        float a = (angle % Tau + Tau) % Tau;
        return a > Tau - .0001f ? 0 : a * Radius;
    }

    internal static FlightPath Plan(Flight from, Vector2 goal, float? finalCourse)
    {
        FlightPath Route(int sign)
        {
            Vector2 start = from.Position + Left(from.Course) * (sign * Radius);
            Vector2 end = finalCourse is float course ? goal + Left(course) * (sign * Radius) : goal;
            var delta = end - start;
            float bearing = delta.LengthSquared() < .00001f ? from.Course : Atan2(delta.Y, delta.X);
            return new(from.Position, from.Course, sign, Arc(sign * (bearing - from.Course)),
                delta.Length(), finalCourse.HasValue ? Arc(sign * (finalCourse.Value - bearing)) : 0);
        }
        var a = Route(1);
        var b = Route(-1);
        return a.Length <= b.Length ? a : b;
    }

    internal Flight Sample(Flight f, float travel)
    {
        float first = Min(travel, Turn);
        float line = Math.Clamp(travel - Turn, 0, Straight);
        float last = Max(0, travel - Turn - Straight);
        float mid = Heading + Sign * first / Radius;
        float heading = mid + Sign * last / Radius;
        var pos = Start + (Left(Heading) - Left(heading)) * (Sign * Radius) + Axis(mid) * line;
        float bank = first < Turn || last > 0 ? -.48f * Sign : 0;
        return f with { Path = this, Travel = travel, Position = pos, Course = heading,
            Bank = f.Bank + Math.Clamp(bank - f.Bank, -.19f, .19f), Pitch = .025f, Throttle = .83f };
    }
}

public sealed partial class Battle
{
    private const float Cruise = 2.25f, Airspeed = .74f, Gate = 4.25f;
    private const int GroundTicks = 6, ClimbTicks = 9;

    private void Fly(Piece plane)
    {
        var f = plane.Flight!;
        var target = plane.Target;
        bool Free(Cell c) => !pieces.Values.Any(p => p.Id != plane.Id && p.Flight?.RunwayBusy(c, p.Ready(Tick)) == true);
        bool Field(Piece p) => p.Side == plane.Side && p.Kind == Kind.Airfield && p.Ready(Tick);
        bool Exists(Cell c) => pieces.Values.Any(p => p.Cell == c && Field(p));
        if (plane.ReadyAt == Tick)
            target = Map.Zones.MinBy(z => z.Cell.Distance(plane.Cell))!.Cell;
        if (f.Phase == FlightPhase.Parked)
        {
            if (target == null || !Free(f.Field))
            {
                pieces[plane.Id] = plane with { Target = target };
                return;
            }
            f = f with { Phase = FlightPhase.Takeoff };
        }
        if (f.Phase == FlightPhase.Approach && !Exists(f.Field))
            f = f with { Phase = FlightPhase.Holding, Path = null, Age = 0 };
        if (f.Phase == FlightPhase.Holding && f.Height < Cruise)
        {
            // Go around at the current heading when the strip disappears on final.
            var circle = f.Path ?? new FlightPath(f.Position, f.Course, 1, 0, 0, 0);
            f = circle.Sample(f, f.Path == null ? .38f : f.Travel + .38f) with
                { Height = Min(Cruise, f.Height + .35f), Pitch = .27f };
        }
        else if (f.Phase is FlightPhase.Takeoff or FlightPhase.Climb or FlightPhase.Approach or FlightPhase.Rollout)
            f = Runway(f);
        else if (target is Cell goal)
        {
            var path = f.OnMission ? f.Path : null;
            path ??= FlightPath.Plan(f, new(goal.X, goal.Y), null);
            float next = ReferenceEquals(path, f.Path) ? f.Travel + Airspeed : Airspeed;
            bool arrived = next >= path.Length;
            f = path.Sample(f, next) with { Phase = arrived ? FlightPhase.Orbit : FlightPhase.Outbound };
            // Complete one pass over an empty objective. Stay on a designated
            // occupied cell until the contact leaves it or the player recalls us.
            if (next >= path.Length + Tau * FlightPath.Radius && houses.GetValueOrDefault(goal) <= 0 &&
                !pieces.Values.Any(p => p.Side != plane.Side && p.Occupies(goal) && !p.Concealed))
                target = null;
        }
        else
        {
            var home = f.Requested is Cell requested && Exists(requested) ? requested :
                Exists(f.Field) ? f.Field : pieces.Values.Where(Field).MinBy(p => p.Cell.Distance(plane.Cell))?.Cell;
            if (home == null || f.Phase == FlightPhase.Holding && !Free(home.Value))
            {
                var circle = f.Phase == FlightPhase.Holding && f.Path != null ? f.Path :
                    new FlightPath(f.Position, f.Course, 1, 0, 0, 0);
                f = circle.Sample(f, f.Phase == FlightPhase.Holding && f.Path != null ? f.Travel + Airspeed : Airspeed)
                    with { Phase = FlightPhase.Holding };
            }
            else
            {
                int d = Flight.Direction(Map.Board, home.Value);
                var gate = Flight.Strip(home.Value, d, Gate);
                var path = f.Phase == FlightPhase.Returning && f.Field == home.Value ? f.Path : null;
                path ??= FlightPath.Plan(f, gate, d == 1 ? PI : 0);
                float next = ReferenceEquals(path, f.Path) ? f.Travel + Airspeed : Airspeed;
                f = path.Sample(f, Min(next, path.Length)) with { Phase = FlightPhase.Returning, Field = home.Value };
                if (next >= path.Length)
                {
                    bool clear = Free(home.Value);
                    f = f with { Phase = clear ? FlightPhase.Approach : FlightPhase.Holding,
                        Age = 0, Travel = 0, Bank = 0, Path = null };
                    if (!clear)
                        f = new FlightPath(f.Position, f.Course, 1, 0, 0, 0).Sample(f, .21f);
                }
            }
        }
        var cell = f.OnGround ? f.Field : new Cell(Math.Clamp((int)Round(f.Position.X),0,Map.Board.Width-1),
            Math.Clamp((int)Round(f.Position.Y),0,Map.Board.Height-1));
        pieces[plane.Id] = plane with { Flight = f, Cell = cell, Target = target };
    }

    private Flight Runway(Flight f)
    {
        int d = Flight.Direction(Map.Board, f.Field);
        int age = f.Age + 1;
        float heading = d == 1 ? 0 : PI;
        bool leaving = f.Phase is FlightPhase.Takeoff or FlightPhase.Climb;
        if (!leaving)
            heading += PI;
        if (f.OnGround)
        {
            if (!leaving && age >= GroundTicks + 4)
                return Flight.Parked(Map.Board, f.Field);
            float t = Min(1, age / (float)GroundTicks);
            if (!leaving)
                t = 1 - t;
            float x = -.29f + .63f * t * t;
            bool lift = leaving && age == GroundTicks;
            return new Flight(lift ? FlightPhase.Climb : f.Phase, Flight.Strip(f.Field,d,x),
                heading + PI * Max(0,age-GroundTicks) / 4f, Pitch: .17f - .12f * t, Throttle: .26f + .74f*t)
                { Age = lift ? 0 : age, Field = f.Field, Requested = f.Requested };
        }
        float u = age / (float)ClimbTicks;
        if (!leaving)
            u = 1 - u;
        float distance = .34f + 1.8f * u + (Gate - 2.14f) * u * u;
        float height = Cruise * u * u * (3 - 2 * u);
        float pitch = .05f + (leaving ? .29f : -.21f) * Sin(PI * u);
        bool end = age == ClimbTicks;
        var phase = end ? leaving ? FlightPhase.Outbound : FlightPhase.Rollout : f.Phase;
        return new Flight(phase, Flight.Strip(f.Field,d,distance), heading, height, pitch, 0,
            leaving ? 1 : .48f) { Age = end ? 0 : age, Field = f.Field, Requested = f.Requested };
    }
}
