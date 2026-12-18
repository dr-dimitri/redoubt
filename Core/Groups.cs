namespace Redoubt;

public sealed partial class Session
{
    public const int GroupCount = 6;
    private readonly HashSet<int>[][] sideGroups = Enum.GetValues<Side>().Select(_ =>
        Enumerable.Range(0,GroupCount).Select(_ => new HashSet<int>()).ToArray()).ToArray();
    private HashSet<int>[] groups => sideGroups[(int)Player];

    public IReadOnlySet<int> Group(int slot) => groups[slot];

    // Membership is independent of the current selection. One unit can
    // belong to several groups, e.g. a detachment and the entire force.
    public bool StoreGroup(int slot)
    {
        if (Match.Paused || Match.Finished || Selection.Count == 0)
            return false;
        var view = View;
        var ids = view.Own.Where(p => Selection.Contains(p.Id) && p.Commandable(view.Tick))
            .Select(p => p.Id).ToArray();
        if (ids.Length != Selection.Count)
            return false;
        groups[slot].Clear();
        groups[slot].UnionWith(ids);
        return true;
    }

    public bool RecallGroup(int slot, bool extend = false)
    {
        if (Match.Paused || Match.Finished)
            return false;
        var view = View;
        PruneGroups(view);
        if (groups[slot].Count == 0)
            return false;
        if (!extend || view.Own.Any(p => Selection.Contains(p.Id) && !p.Commandable(view.Tick)))
            Selection.Clear();
        Selection.UnionWith(groups[slot]);
        return true;
    }

    public void ClearGroup(int slot)
    {
        if (!Match.Paused && !Match.Finished)
            groups[slot].Clear();
    }

    private void PruneGroups(BattleView view)
    {
        foreach (var group in groups)
            if (group.Count > 0)
                group.RemoveWhere(id => !view.Own.Any(p => p.Id == id && p.Commandable(view.Tick)));
    }

    public string? DismantleSelected()
    {
        if (Selection.Count != 1)
            return "Einen Bau auswählen";
        if (Network!=null) return Submit(new(PlayerAction.Dismantle,Units:[..Selection]));
        var error = Match.Dismantle(Player, Selection.Single());
        if (error == null)
        {
            Selection.Clear();
            PruneGroups(View);
        }
        return error;
    }
}
