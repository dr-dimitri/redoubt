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
        if (Network!=null) return;
        var previous = Match;
        foreach (var side in Enum.GetValues<Side>()) previous.SetTargetEvaluator(side,null);
        Match = create();
        Player = initialSide;
        foreach (var side in Enum.GetValues<Side>())
            Match.SetSuccession(side,previous.Observe(side).Succession);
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
        if (Network!=null)
            return Submit(new(PlayerAction.Order,(int)kind,(zone ?? -1)+1,[..participants],point,end)) ?? "Auftrag vorgemerkt";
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
        if (Network!=null)
            return Submit(new(PlayerAction.Target,attackBuilding ? 1 : 0,Units:[..Selection],Point:target)) ?? "Auftrag vorgemerkt";
        if (Attempt==null || Match.Paused) return ExecuteCommand(target,attackBuilding);
        if (Attempt.Lesson.Start.Id==LessonBook.Route && target!=null && !attackBuilding)
            return Order(Selection,OrderKind.Advance,point:target);
        var before=View;
        var feedback=ExecuteCommand(target,attackBuilding);
        Attempt.Issued(before,View,Selection,target==null ? OrderKind.Stop : null,target,null,false);
        return feedback;
    }

    public string RetreatAll()
    {
        if (Network!=null) return Submit(new(PlayerAction.Retreat)) ?? "Rückzug vorgemerkt";
        if (Attempt==null || Match.Paused) return Match.RetreatAll(Player);
        var before=View;
        var ids=before.Own.Where(p=>p.Kind.GroundTroop() && p.Ready(before.Tick)).Select(p=>p.Id).ToHashSet();
        var result=Match.RetreatAll(Player);
        Attempt.Issued(before,View,ids,OrderKind.Retreat,null,null,false);
        return result;
    }

    public string StopBarrage(bool selectedOnly=false)
    {
        if (Network!=null)
            return Submit(new(PlayerAction.CeaseFire,selectedOnly ? 1 : 0,Units:selectedOnly ? [..Selection] : [])) ?? "Feuerstopp vorgemerkt";
        var scope=selectedOnly ? Selection : null;
        if (Attempt==null || Match.Paused) return Match.StopBarrage(Player,scope);
        var before=View;
        var ids=before.Own.Where(p=>p.Assignment is FireOrder && (scope==null || scope.Contains(p.Id)))
            .Select(p=>p.Id).ToHashSet();
        var result=Match.StopBarrage(Player,scope);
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
        var plan=View.PlanCommand(Selection,target.Value,attackBuilding);
        string? moved=plan.Guns.Length>0 ? Match.Relocate(Player,plan.Guns,target.Value) : null;
        if (plan.Action==TargetAction.Relocate) return moved!;
        if (plan.Group is Platoon group)
            return Match.DirectPlatoon(Player,group.Number,Mission.Position,target) ?? $"{group.Number}. Zug · Position";
        if (plan.Action==TargetAction.Wait)
            return Match.Command(Player,plan.Participants,target,occupy:View.StandingHouse(target.Value)) ??
                "Warteplatz neben dem Ziel";
        if (plan.Action is TargetAction.Occupy or TargetAction.Occupied)
            return Match.Command(Player,plan.Participants,target,occupy:true) ?? "Gebäude besetzen";
        return Match.Command(Player,plan.Participants,target) ?? moved ?? "Auftrag bestätigt";
    }

    public void Step()
    {
        if (Network==null) AdvanceTurn();
    }

    internal void AdvanceTurn()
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
