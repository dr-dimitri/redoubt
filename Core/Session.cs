namespace Redoubt;

public sealed class Session(Func<Match> create, Side player, Difficulty difficulty)
{
    public const double StepSeconds = 0.25;
    public Match Match { get; private set; } = create();
    public Side Player { get; } = player;
    public Side Computer => Player == Side.Blue ? Side.Gold : Side.Blue;
    public Difficulty Difficulty { get; } = difficulty;
    public HashSet<int> Selection { get; } = [];
    public View View => Match.Observe(Player);

    public void Restart()
    {
        Match = create();
        Selection.Clear();
    }

    public void Select(Cell cell, bool extend)
    {
        if (!extend)
            Selection.Clear();
        foreach (var squad in View.Own.Where(s => s.Cell == cell && s.Rest == 0))
            if (!Selection.Add(squad.Id))
                Selection.Remove(squad.Id);
    }

    public string Command(Cell? target)
    {
        if (Selection.Count == 0)
            return "Zuerst einen Trupp auswählen";
        var orders = Selection.Select(id => new Order(id, target)).ToArray();
        foreach (var order in orders)
        {
            var error = Match.Validate(Player, order);
            if (error != null)
                return error;
        }
        foreach (var order in orders)
            Match.Submit(Player, order);
        return target == null ? "Angehalten" : "Ziel bestätigt";
    }

    public void Step()
    {
        if (Match.Finished || Match.Paused)
            return;
        foreach (var decision in Planner.Decide(Match.Observe(Computer), Difficulty))
        {
            var error = Match.Submit(Computer, decision.Order);
            if (error != null)
                throw new InvalidOperationException(error);
        }
        Match.Advance();
        foreach (var squad in View.Own)
            if (squad.Rest > 0)
                Selection.Remove(squad.Id);
    }
}
