using System.Collections.Immutable;

namespace Redoubt;

// All three modes share the same stop command. Keep the requested mode even
// when only a single field of a line or trench is within reach.
public sealed record FireOrder(OrderKind Mode, ImmutableArray<Cell> Section, int Group, int Index)
    : Assignment(OrderKind.Barrage)
{
    internal int Count { get; init; }
    internal int Scheduled { get; init; }
}

public sealed partial record Piece
{
    public int NextShot => Assignment is FireOrder order ? Math.Max(FireAt,order.Scheduled) : FireAt;
}

public sealed partial class Battle
{
    private int fireGroup;
    private readonly Random lineRoll;
    private readonly List<(Piece Gun, FireOrder Order)> readyGuns = [];

    // Interpolate absolute coordinates so drawing in reverse picks the same
    // cells, including half-way ties. The dominant axis advances one cell.
    public static ImmutableArray<Cell> FireLine(Cell start, Cell end)
    {
        int dx=end.X-start.X, dy=end.Y-start.Y;
        int n=Math.Max(Math.Abs(dx),Math.Abs(dy));
        if (n==0) return [];
        var cells = ImmutableArray.CreateBuilder<Cell>(n+1);
        for (int i=0;i<=n;i++)
            cells.Add(new((int)Math.Round(start.X+(double)i*dx/n),(int)Math.Round(start.Y+(double)i*dy/n)));
        return cells.MoveToImmutable();
    }

    private int AssignFire(IEnumerable<Piece> group, OrderKind mode, ImmutableArray<Cell> section)
    {
        var guns = new List<Piece>();
        int id = ++fireGroup;
        foreach (var post in group.Where(p=>p.Kind.Artillery()))
        {
            var targets = section.Where(c=>CanBombard(post,Map,c)).ToImmutableArray();
            if (targets.IsEmpty) continue;
            int index = guns.Count % targets.Length;
            guns.Add(post with
            {
                Assignment = new FireOrder(mode,targets,id,index),
                Target = mode==OrderKind.FireLine ? null : targets[index]
            });
        }
        // A new target for exactly the same group keeps every pending
        // turn, even if its period is not divisible by the number of posts.
        if (guns.Count>0 && pieces[guns[0].Id].Assignment is FireOrder first &&
            first.Count==guns.Count && guns.All(p=>pieces[p.Id].Assignment is FireOrder old && old.Group==first.Group))
        {
            foreach (var post in guns)
            {
                var old=(FireOrder)pieces[post.Id].Assignment!;
                var fire=(FireOrder)post.Assignment!;
                pieces[post.Id]=post with { Assignment=fire with { Count=guns.Count, Scheduled=old.Scheduled } };
            }
        }
        else
            Schedule(guns,Tick+1);
        return guns.Count;
    }

    // Only the first turn needs a slot. After it, each post keeps its normal
    // cooldown. Cancelling an order never invents or resets a cooldown.
    private void Schedule(IReadOnlyCollection<Piece> guns, int earliest)
    {
        var planned = new List<(int At,int Period)>();
        foreach (var grade in guns.GroupBy(p=>p.Stats.Cooldown).OrderBy(g=>g.Key))
        {
            var posts = grade.OrderBy(p=>p.FireAt).ThenBy(p=>p.Id).ToArray();
            int period=grade.Key, count=posts.Length;
            int start=Math.Max(earliest,posts[0].FireAt);
            if (posts[^1].FireAt>earliest)
                start=Math.Max(start,posts[^1].LastAttack+period/count);
            // Shorter periods divide longer ones. Reserve their repeating
            // slots, then fit each slower post into an available gap.
            var load = new int[period];
            var gap = new int[period];
            Array.Fill(gap,period);
            foreach (var (at,cycle) in planned)
                for (int t=0;t<period;t++)
                {
                    int d=Math.Abs(t-at%cycle)%cycle;
                    if (d==0) load[t]++;
                    gap[t]=Math.Min(gap[t],Math.Min(d,cycle-d));
                }
            int window=planned.Count==0 ? 1 : Math.Clamp(period/count,1,planned[^1].Period);
            for (int i=0;i<count;i++)
            {
                var post=posts[i];
                var order=(FireOrder)post.Assignment!;
                // Round cumulative offsets so the wrap-around gap also
                // differs by at most one tick in a uniform group.
                int offset=i*period/count;
                start=Math.Max(start,post.FireAt-offset);
                int at=start+offset;
                if (window>1 || load[at%period]>0)
                {
                    int delay=Enumerable.Range(0,period).MinBy(d=>
                        (load[(at+d)%period],d/window,-gap[(at+d)%period]));
                    at+=delay;
                }
                load[at%period]++;
                pieces[post.Id]=post with { Assignment=order with { Count=guns.Count, Scheduled=at } };
                planned.Add((at,period));
            }
        }
    }

    private void RegroupFireOrders(bool afterDelivery=false)
    {
        // Loss, partial stop or reassignment must not leave an empty slot.
        // After a shortage space overdue turns again rather than releasing
        // all missed shots at once. Schedule still respects each cooldown.
        foreach (var group in pieces.Values.Where(p=>p.Assignment is FireOrder {Count:>1})
            .GroupBy(p=>((FireOrder)p.Assignment!).Group))
            if (group.Count()!=((FireOrder)group.First().Assignment!).Count ||
                afterDelivery && group.Any(p=>p.NextShot<=Tick))
                Schedule(group.ToArray(),afterDelivery ? Tick+1 : Tick);
    }

    private void FireReadyGuns()
    {
        // Independent orders compete for one reserve. Give overdue guns
        // priority so the same older units cannot claim every delivery.
        if (readyGuns.Count>1 && !Rules.UnlimitedSupply)
            readyGuns.Sort(static (a,b)=>(a.Gun.NextShot,a.Gun.LastAttack,a.Gun.Id)
                .CompareTo((b.Gun.NextShot,b.Gun.LastAttack,b.Gun.Id)));
        foreach (var (gun,order) in readyGuns)
            if (SpendAmmunition(gun))
                Barrage(gun,order);
        readyGuns.Clear();
    }

    private void Barrage(Piece post, FireOrder order)
    {
        if (order.Mode==OrderKind.FireLine)
        {
            // Choose at launch, so successive turns in the same group can
            // avoid repeating a field even with different reachable subsets.
            var previous=pieces.Values.Where(p=>p.Assignment is FireOrder fire && fire.Group==order.Group)
                .MaxBy(p=>(p.LastAttack,p.Id))!.LastAim;
            int skip=previous is Cell last && order.Section.Length>1 ? order.Section.IndexOf(last) : -1;
            int index=lineRoll.Next(order.Section.Length-(skip<0 ? 0 : 1));
            var cell=order.Section[skip>=0 && index>=skip ? index+1 : index];
            Launch(post,cell,houses.GetValueOrDefault(cell)>0);
            return;
        }
        var aim=order.Section[order.Index];
        Launch(post,aim,houses.GetValueOrDefault(aim)>0);
        int next=(order.Index+1)%order.Section.Length;
        pieces[post.Id]=pieces[post.Id] with
        {
            Target=order.Section[next], Assignment=order with { Index=next }
        };
    }

    public string StopBarrage(Side side, IReadOnlySet<int>? selection = null)
    {
        var posts = pieces.Values.Where(p=>p.Side==side && p.Assignment is FireOrder &&
                (selection==null || selection.Contains(p.Id)))
            .Select(p=>p.Id).ToArray();
        return posts.Length==0 ? "Kein Feuerauftrag aktiv" :
            Command(side,posts,null) ?? $"Feuer eingestellt   ·   {posts.Length} " +
                (posts.Length==1 ? "Stellung" : "Stellungen");
    }
}
