namespace Redoubt;

// A footprint is a square of cells, not a radius. For an even width the
// extra row/column follows the direction of the impact (+ on a tie).
public readonly record struct Explosion(Cell At, Kind Kind, int Born, int Id, Cell Corner)
{
    public const float Lifetime = 11;
    public const int Variants = 4;
    public int Variant { get; init; }
    public float Duration => Kind==Kind.Infantry ? 4 : Lifetime;
    public int Width => Kind switch { Kind.Heavy => 4, Kind.Field => 3, _ => 2 };
    public static Explosion Create(Cell at, Cell from, Kind kind, int tick, int id)
    {
        var blast = new Explosion(at,kind,tick,id,default);
        int width = blast.Width;
        int Low(int target,int source) => target - (width-1)/2 - (width%2==0 && target<source ? 1 : 0);
        return blast with { Corner = new Cell(Low(at.X,from.X),Low(at.Y,from.Y)) };
    }

    public bool Contains(Cell cell) => cell.X >= Corner.X && cell.X < Corner.X+Width &&
        cell.Y >= Corner.Y && cell.Y < Corner.Y+Width;

    // Each piece is counted once even when several of its tiles overlap.
    public bool Intersects(Piece piece) => Contains(piece.Nearest(At));

    public float Age(int tick) => (tick-Born)/(float)Battle.TicksPerSecond;
    public float X(float age) => At.X + .225f*age;
    public float Y(float age) => At.Y - .085f*age;
    public float Radius(float age) => .41f*Width + .24f*age;
    public float Opacity(float age) => MathF.Max(0,1-age/Duration) * (Kind==Kind.Infantry ? .48f : .79f+.1f*Width);

    public float Density(Cell cell, float age)
    {
        float x = cell.X-X(age), y = cell.Y-Y(age), size = Radius(age);
        return Math.Max(0,1-(x*x+y*y)/(size*size))*Opacity(age);
    }
}

public sealed partial class Battle
{
    private readonly List<Explosion> explosions = [];
    private readonly Dictionary<Cell,float> haze = [];
    private readonly Random incidents;
    // Sample exactly once per event, independently of gameplay and observation.
    private readonly Random visualRoll;
    private int explosionId;

    private void UpdateHaze()
    {
        haze.Clear();
        for (int i=explosions.Count-1;i>=0;i--)
        {
            var cloud = explosions[i];
            float age = cloud.Age(Tick);
            if (age >= cloud.Duration)
            {
                explosions.RemoveAt(i);
                continue;
            }
            float radius = cloud.Radius(age);
            for (int x=(int)(cloud.X(age)-radius); x<=cloud.X(age)+radius; x++)
            for (int y=(int)(cloud.Y(age)-radius); y<=cloud.Y(age)+radius; y++)
            {
                Cell cell = new(x,y);
                float density = cloud.Density(cell,age);
                if (density>0 && board.Contains(cell))
                    haze[cell] = haze.GetValueOrDefault(cell)+density;
            }
        }
    }

    // Visibility and automatic target selection share the same smoke test.
    // Nearby figures remain distinguishable. Thin, overlapping clouds add up.
    private bool ClearSight(Piece observer, Piece target)
    {
        if (haze.Count==0 || !target.Kind.GroundTroop() && !observer.Kind.GroundTroop())
            return true;
        var from = observer.Nearest(target.Cell);
        return ClearSight(from,target.Nearest(from));
    }

    private bool ClearSight(Cell from,Cell to)
    {
        if (haze.Count==0) return true;
        int dx = to.X-from.X, dy = to.Y-from.Y;
        int steps = Math.Max(Math.Abs(dx),Math.Abs(dy));
        if (steps<=1)
            return true;
        float density = 0;
        for(int i=0;i<=steps;i++)
        {
            var at = new Cell(from.X+(int)MathF.Round(dx*i/(float)steps),
                              from.Y+(int)MathF.Round(dy*i/(float)steps));
            density += haze.GetValueOrDefault(at);
        }
        return density < Math.Max(.88f,2.4f/steps);
    }

    private bool Spots(Piece observer, Piece target) =>
        !target.Concealed && !target.Underground(Tick) && observer.Sees(target.Nearest(observer.Cell),Tick) && ClearSight(observer,target);
}
