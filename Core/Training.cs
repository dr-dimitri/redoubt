using System.Collections.Immutable;

namespace Redoubt;

public enum RallyMode { Trench, Defend }

// Replacements leave first. Only the tail expands the platoon's roster
// and releases those new slots on cancellation or loss of the school.
public readonly record struct Batch(Kind Kind, int Count, int? PlatoonNumber = null, int NewSlots = 0)
{
    // Plans belong to a single officer, never to the building or the saved preset.
    public PlatoonPlan? Plan { get; init; }
    public bool CanPlan => Kind==Kind.Officer && PlatoonNumber==null;
}
public sealed record TrainingLine(ImmutableArray<Batch> Batches, int? ReadyAt = null)
{
    public int Count => Batches.Sum(b => b.Count);
    internal int PlannedOfficers => Batches.Count(b=>b.Plan!=null);
    public Kind Current => Batches[0].Kind;
}

public sealed partial class Battle
{
    // One immutable queue per building. Existing observations do not change
    // when the next squad completes or the player cancels a batch.
    private readonly Dictionary<int,TrainingLine> training = [];

    public string? SetRally(Side side, int building, RallyMode mode)
    {
        if (Paused || Finished)
            return "Partie angehalten";
        if (!Enum.IsDefined(mode))
            return "Ungültiges Verhalten";
        if (!pieces.TryGetValue(building,out var post) || post.Side!=side ||
            post.Kind!=Kind.Barracks || !post.Ready(Tick))
            return "Fertige eigene Kaserne wählen";
        pieces[building] = post with { Rally = mode };
        return null;
    }

    public string? Train(Side side, int building, Kind kind, int count = 1)
        => Enqueue(side,building,new(kind,count));

    private string? Enqueue(Side side, int building, Batch job)
    {
        var (kind,count,number,added) = job;
        if (Paused || Finished)
            return "Partie angehalten";
        if (!kind.Trained() && !kind.Artillery() || count < 1)
            return "Ungültiger Ausbildungsauftrag";
        if (!pieces.TryGetValue(building,out var post) || post.Side != side ||
            post.Kind != (kind.Artillery() ? Kind.Factory : Kind.Barracks) || !post.Ready(Tick))
            return kind.Artillery() ? "Fertige eigene Waffenfabrik wählen" : "Fertige eigene Kaserne wählen";
        var line = training.GetValueOrDefault(building) ?? new TrainingLine([]);
        if (count > int.MaxValue - line.Count)
            return "Warteschlange zu lang";
        var batches = line.Batches;
        if (batches.Length > 0 && batches[^1].Kind == kind && batches[^1].PlatoonNumber == number &&
            job.Plan==null && batches[^1].Plan==null)
            batches = batches.SetItem(batches.Length-1,job with
                { Count=batches[^1].Count+count, NewSlots=batches[^1].NewSlots+added });
        else
            batches = batches.Add(job);
        training[building] = line with { Batches = batches };
        StartNext(post);
        return null;
    }

    public bool CancelTraining(Side side, int building, int index, bool wholeBatch)
    {
        if (Paused || Finished || !training.TryGetValue(building,out var line) ||
            pieces[building].Side != side || index < 0 || index >= line.Batches.Length)
            return false;
        var post = pieces[building];
        var batch = line.Batches[index];
        bool remove = wholeBatch || batch.Count == 1;
        if (!Rules.UnlimitedSupply && remove && index == 0 && line.ReadyAt != null)
            supply[(int)side] = Math.Min(9999,supply[(int)side]+batch.Kind.Info().Cost/2);
        int release = remove ? batch.NewSlots : Math.Min(1,batch.NewSlots);
        ReleaseSlots(side,batch,release);
        // Cancelling the last slot can disband the platoon and free other jobs.
        line = training[building];
        var remaining = remove ? line.Batches.RemoveAt(index) :
            line.Batches.SetItem(index,batch with { Count=batch.Count-1, NewSlots=batch.NewSlots-release });
        if (remaining.IsEmpty)
            training.Remove(building);
        else
        {
            training[building] = new(remaining,remove && index == 0 ? null : line.ReadyAt);
            StartNext(post);
        }
        return true;
    }

    private void ReleaseSlots(Side side, Batch batch, int count)
    {
        if (count==0 || batch.PlatoonNumber is not int number ||
            !platoons[(int)side].TryGetValue(number,out var group)) return;
        var slots = group.Strength.RemoveRange(Enumerable.Repeat(batch.Kind,count));
        if (slots.IsEmpty) Disband(side,number);
        else platoons[(int)side][number] = group with { Strength=slots };
    }

    private void RemoveTraining(Piece building)
    {
        if (training.Remove(building.Id,out var line))
            foreach (var batch in line.Batches)
                ReleaseSlots(building.Side,batch,batch.NewSlots);
    }

    private void StartNext(Piece post)
    {
        var line = training[post.Id];
        var stats = line.Current.Info();
        int owner = (int)post.Side;
        if (line.ReadyAt != null || !Rules.UnlimitedSupply && supply[owner] < stats.Cost)
            return;
        if (!Rules.UnlimitedSupply)
            supply[owner] -= stats.Cost;
        training[post.Id] = line with { ReadyAt = Tick + stats.BuildTicks };
    }

    private void UpdateTraining()
    {
        if (training.Count == 0)
            return;
        foreach (int id in training.Keys.Order().ToArray())
        {
            var post = pieces[id];
            var line = training[id];
            if (line.ReadyAt == null)
            {
                StartNext(post);
                continue;
            }
            int recruit = nextId;
            if (line.ReadyAt > Tick || !Deploy(post,line.Batches[0]))
                continue;
            var batch = line.Batches[0];
            var remaining = batch.Count == 1 ? line.Batches.RemoveAt(0) :
                line.Batches.SetItem(0,batch with { Count=batch.Count-1, NewSlots=Math.Min(batch.NewSlots,batch.Count-1) });
            if (remaining.IsEmpty)
                training.Remove(id);
            else
            {
                training[id] = new(remaining);
                StartNext(post);
            }
            // First remove this officer's reservation. New orders may use
            // this same queue, including when its last batch just finished.
            if (batch.Plan is PlatoonPlan plan && FillPlatoon(post.Side,recruit,plan)!=null &&
                defaults[(int)post.Side]>=Autonomy.Support)
                BeginPosting(pieces[recruit],post.Id);
        }
    }

    private bool Deploy(Piece post, Batch job)
    {
        var kind = job.Kind;
        var occupied = pieces.Values.Where(p=>p.Kind!=Kind.Biplane).OccupiedCells();
        foreach (var unit in pieces.Values) unit.Passage?.Reserve(occupied);
        if (kind.Artillery())
            return DeployGun(post,kind,occupied);
        var home = post.Cell;
        Cell[] exits = [home with { Y=home.Y+1 },home with { X=home.X-1 },
            home with { X=home.X+1 },home with { Y=home.Y-1 }];
        // Keep the doorway rule even if the only available exit is a dead end.
        var doors = exits.Where(c=>board.Open(c) && !occupied.Contains(c)).ToArray();
        if (doors.Length==0)
            return false;
        // Snapshot when the squad leaves. A later change or demolition
        // must never recall guards to a different building.
        bool automatic = defaults[(int)post.Side]>=Autonomy.Support;
        bool defend = automatic && post.Rally==RallyMode.Defend && kind!=Kind.Pioneer && !kind.SupportRole();
        // A door facing a trench bend can be a cul-de-sac once the local
        // patrol area is enforced. Prefer room to spread on open ground.
        bool OpenGround(Cell c) => board.Open(c) && !board.Trenches.Contains(c) && !occupied.Contains(c);
        var door = defend ? doors.MaxBy(c=>(OpenGround(c),Board.Cardinal(c).Count(OpenGround))) :
            doors.FirstOrDefault(c=>board.PassingPlaces(c,occupied,breaches).Any(),doors[0]);
        int id = nextId;
        Add(post.Side,kind,door,Tick);
        var groups = platoons[(int)post.Side];
        if (job.PlatoonNumber is int number && groups.TryGetValue(number,out var group))
        {
            pieces[id] = Attach(pieces[id],number);
            if (kind==Kind.Officer)
                groups[number] = group with { Replacement=id };
        }
        else if (automatic && job.Plan==null)
            BeginPosting(pieces[id],post.Id,defend ? home : null);
        return true;
    }
}
