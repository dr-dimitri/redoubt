namespace Redoubt;

public sealed partial class Session(Func<Battle> create, Side player, Difficulty difficulty)
{
    public const double StepSeconds = 1.0 / Battle.TicksPerSecond;
    public Battle Match { get; private set; } = create();
    private readonly Side initialSide = player;
    public Side Player { get; private set; } = player;
    public Side Computer => Player.Other();
    public Difficulty Difficulty { get; } = difficulty;
    public HashSet<int> Selection { get; } = [];
    public BattleView View => Match.Observe(Player);

    public bool SwitchSide()
    {
        if (!Match.Practice || Match.Paused || Match.Finished)
            return false;
        Player = Player.Other();
        Selection.Clear();
        PruneGroups(View);
        return true;
    }

    public void Restart()
    {
        var previous = Match;
        Match = create();
        Player = initialSide;
        Match.SetAutonomy(Player,previous.Observe(Player).DefaultAutonomy);
        if (Match.Practice)
            Match.SetAutonomy(Computer,previous.Observe(Computer).DefaultAutonomy);
        Selection.Clear();
        foreach (var group in sideGroups.SelectMany(slots=>slots))
            group.Clear();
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

    public string Command(Cell? target, bool attackBuilding = false)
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
        if (Match.Finished || Match.Paused)
            return;
        BattlePlanner.Play(Match, Computer, Difficulty);
        Match.Advance();
        var view = View;
        Selection.RemoveWhere(id => !view.Own.Any(p => p.Id == id));
        PruneGroups(view);
    }
}
