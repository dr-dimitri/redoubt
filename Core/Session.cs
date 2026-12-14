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
        if (target is Cell site && !attackBuilding && Match.Map.Board.Contains(site) && Match.Map.Terrain(site) == '#')
        {
            var view = View;
            if (view.StandingHouse(site) && view.Own.Any(p => Selection.Contains(p.Id) && p.Kind.GroundTroop()) &&
                view.Occupant(site)?.Side != Computer)
                return Match.Command(Player, Selection, site, occupy:true) ?? "Gebäude besetzen";
        }
        if (target is Cell where && !attackBuilding && Battle.SelectedPlatoon(View,Selection) is Platoon group)
            return Match.DirectPlatoon(Player,group.Number,Mission.Position,where) ?? $"{group.Number}. Zug · Position";
        // In mixed selections a fixed position must not veto an ordinary move.
        IEnumerable<int> participants = Selection;
        if (target is Cell goal && Selection.Count > 1)
        {
            var view = View;
            var members = view.Own.Where(p => Selection.Contains(p.Id)).ToArray();
            if (members.Length>0 && members.All(p=>p.Kind.Artillery()))
                return Match.Order(Player,Selection,OrderKind.Barrage,point:goal);
            if (members.Any(p => p.Kind.Outpost()) && members.Any(p => p.Kind.Mobile()))
                participants = members.Where(p => p.Kind.Mobile() || p.Stats.Reaches(p.Cell,goal) &&
                    (p.Kind.Artillery() ? Battle.CanBombard(p,view.Map,goal) : view.StandingHouse(goal) || view.Contacts.Any(e => e.Occupies(goal))))
                    .Select(p => p.Id);
        }
        return Match.Command(Player, participants, target) ?? (target == null ? "Angehalten" : "Auftrag bestätigt");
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
