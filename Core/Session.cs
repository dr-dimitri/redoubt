namespace Redoubt;

public sealed partial class Session(Func<Battle> create, Side player, Difficulty difficulty)
{
    public Session(Lesson lesson) : this(lesson.Create,lesson.Start.Side,lesson.Start.Opponent ?? Difficulty.Normal)
    {
        Attempt = new(lesson);
        InitialSelection();
    }

    public Attempt? Attempt { get; private set; }
    public bool Ended => Match.Finished || Attempt?.Ended==true;
    public LessonResult? Result => Attempt?.Result(Match.Observe(initialSide));
    public void Abort()
    {
        if (Attempt==null) return;
        Attempt.Stop(AttemptState.Aborted);
        Match.Paused = true;
    }

    public const double StepSeconds = 1.0 / Battle.TicksPerSecond;
    public Battle Match { get; private set; } = create();
    private readonly Side initialSide = player;
    public Side Player { get; private set; } = player;
    public Side Computer => Player.Other();
    public Difficulty Difficulty { get; } = difficulty;
    public HashSet<int> Selection { get; } = [];
    public BattleView View => Match.Observe(Player);

    private void InitialSelection()
    {
        if (Attempt?.Lesson.Start is { Id:LessonBook.Drum, Mode:LessonMode.Challenge })
            Select([2,3],false);
        if (Attempt?.Lesson.Start.Id==LessonBook.Route) Select([2],false);
    }

    public bool SwitchSide()
    {
        if (!Match.Rules.SwitchSides || Match.Paused || Ended || Attempt?.CanInspect==false)
            return false;
        Attempt?.Assist();
        Player = Player.Other();
        Attempt?.Inspect(View);
        Selection.Clear();
        PruneGroups(View);
        return true;
    }

    public void Restart()
    {
        var previous = Match;
        foreach (var side in Enum.GetValues<Side>()) previous.SetTargetEvaluator(side,null);
        Match = create();
        Player = initialSide;
        if (Attempt is { } old)
        {
            old.Stop(AttemptState.Restarted);
            Attempt = new(old.Lesson);
        }
        else
        {
            Match.SetAutonomy(Player,previous.Observe(Player).DefaultAutonomy);
            if (Match.Rules.SwitchSides)
                Match.SetAutonomy(Computer,previous.Observe(Computer).DefaultAutonomy);
        }
        Selection.Clear();
        foreach (var group in sideGroups.SelectMany(slots=>slots))
            group.Clear();
        InitialSelection();
    }

    public void Select(IEnumerable<int> ids, bool extend)
    {
        var own = View.Own;
        if (!extend)
            Selection.Clear();
        foreach (var id in ids.Distinct())
        {
            var unit = own.FirstOrDefault(p => p.Id == id);
            if (unit == null)
                continue;
            if (!unit.Commandable(Match.Tick) || own.Any(p => !p.Commandable(Match.Tick) && Selection.Contains(p.Id)))
                Selection.Clear();
            if (!Selection.Add(id))
                Selection.Remove(id);
        }
    }

    public string Order(IEnumerable<int> participants, OrderKind kind, int? zone = null,
        Cell? point = null, Cell? end = null, bool mini=false)
    {
        if (Attempt==null || Match.Paused)
            return Match.Order(Player,participants,kind,zone,point,end);
        var ids=participants.ToHashSet();
        var before=View;
        string feedback=Match.Order(Player,ids,kind,zone,point,end);
        Attempt.Issued(before,View,ids,kind,point,end,mini);
        return feedback;
    }

    public string Command(Cell? target, bool attackBuilding = false)
    {
        if (Attempt==null || Match.Paused) return ExecuteCommand(target,attackBuilding);
        if (Attempt.Lesson.Start.Id==LessonBook.Route && target!=null && !attackBuilding)
            return Order(Selection,OrderKind.Advance,point:target);
        var before=View;
        var feedback=ExecuteCommand(target,attackBuilding);
        Attempt.Issued(before,View,Selection,target==null ? OrderKind.Stop : null,target,null,false);
        return feedback;
    }

    public string StopBarrage()
    {
        if (Attempt==null || Match.Paused) return Match.StopBarrage(Player);
        var before=View;
        var ids=before.Own.Where(p=>p.Assignment is FireOrder).Select(p=>p.Id).ToHashSet();
        var result=Match.StopBarrage(Player);
        Attempt.Issued(before,View,ids,OrderKind.Stop,null,null,false);
        return result;
    }

    public int Release()
    {
        var before=View;
        int count=Match.Release(Player,Selection);
        if (!Match.Paused) Attempt?.Released(before,View,Selection,count);
        return count;
    }

    private string ExecuteCommand(Cell? target,bool attackBuilding)
    {
        if (target == null)
            return Match.Command(Player,Selection,null) ?? "Angehalten";
        var view = View;
        var members = view.Own.Where(p=>Selection.Contains(p.Id)).ToArray();
        var guns = members.Where(p=>p.Kind.Artillery()).Select(p=>p.Id).ToArray();
        string? moved = null;
        if (guns.Length>0)
        {
            moved = Match.Relocate(Player,guns,target.Value);
            members = members.Where(p=>!p.Kind.Artillery()).ToArray();
            if (members.Length==0) return moved;
        }
        var participants = members.Select(p=>p.Id).ToArray();
        if (!attackBuilding && view.StandingHouse(target.Value) && members.Any(p=>p.Kind.GroundTroop()) &&
            view.Occupant(target.Value)?.Side != Computer)
            return Match.Command(Player, participants, target, occupy:true) ?? "Gebäude besetzen";
        if (target is Cell where && !attackBuilding && Battle.SelectedPlatoon(view,participants.ToHashSet()) is Platoon group)
            return Match.DirectPlatoon(Player,group.Number,Mission.Position,where) ?? $"{group.Number}. Zug · Position";
        // A fixed position must not veto an ordinary move.
        if (members.Any(p=>p.Kind.Mobile()))
            participants = members.Where(p=>p.Kind.Mobile() || p.Stats.Reaches(p.Cell,target.Value) &&
                (view.StandingHouse(target.Value) || view.Contacts.Any(e=>e.Occupies(target.Value))))
                .Select(p=>p.Id).ToArray();
        return Match.Command(Player,participants,target) ?? moved ?? "Auftrag bestätigt";
    }

    public void Step()
    {
        if (Ended || Match.Paused || Attempt?.AwaitingPrediction==true)
            return;
        Attempt?.Prepare(Match);
        var active=Match;
        BattlePlanner.Play(active, Computer, Difficulty);
        if (active!=Match || active.Paused) return;
        active.Advance();
        if (active!=Match || active.Paused) return;
        var view = View;
        if (Attempt is { } run)
        {
            run.Evaluate(Player==initialSide ? view : Match.Observe(initialSide),Match);
            if (run.Ended) Match.Paused = true;
        }
        Selection.RemoveWhere(id => !view.Own.Any(p => p.Id == id));
        PruneGroups(view);
    }
}
