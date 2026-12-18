namespace Redoubt;

public enum Succession { Suggest, Hold, Automatic }

// A free officer succeeds the fallen leader. A serving officer instead
// receives the entire surviving group under his own mission.
public sealed record OfficerOffer(int OfficerId,int? Destination);

public partial record BattleView
{
    public Succession Succession { get; init; }
}

public sealed partial class Battle
{
    private const int HandoverRadius=3;
    private readonly Succession[] succession=[Succession.Suggest,Succession.Suggest];

    public void SetSuccession(Side side,Succession mode)
    {
        if (!Enum.IsDefined(mode)) throw new ArgumentOutOfRangeException(nameof(mode));
        succession[(int)side]=mode;
        RefreshOffers(side);
    }

    // The modal pauses simulation, so refresh its choices before opening it.
    // Only a simulation step may trigger automatic transfers.
    public void RefreshOffers(Side side) => RefreshOffers(side,false);

    internal static bool CanJoin(BattleView view,Piece from,Piece to)
    {
        var obstacles=FixedSites(view);
        obstacles.UnionWith(view.Contacts.Where(p=>!p.Kind.Mobile()).OccupiedCells());
        // A successor already beside the survivors needs no march through
        // enemy fire. Still require a local connection around obstacles.
        bool onSite=from.Kind==Kind.Officer && from.Cell.Within(to.Cell,HandoverRadius);
        var threats=onSite ? [] : Threats(view);
        bool Clear(Cell c) => onSite ? c.Within(to.Cell,HandoverRadius) :
            !threats.Any(t=>t.Stats.Reaches(t.Cell,c));
        return view.Board.Route(from.Cell,to.Cell,obstacles,view.Breaches,
            reach:to.Kind==Kind.Barracks ? 1 : 0,leaveHouse:from.Garrisoned,
            enterHouse:to.Garrisoned,allowed:Clear)!=null;
    }

    private static OfficerOffer? FindOffer(BattleView view,Platoon group)
    {
        if (group.Leader!=null || group.Replacement!=null || view.Pending(group.Number,Kind.Officer)>0)
            return null;
        var members=view.Members(group.Number).Where(p=>!p.Underground(view.Tick)).ToArray();
        if (members.Length==0) return null;
        // A successor preserves individual commands, the roster, and pending
        // jobs. Merging would dissolve their platoon, so wait in those cases.
        bool merge=members.Length==view.Members(group.Number).Count() && members.All(Available) &&
            !view.Training.Values.Any(line=>line.Batches.Any(b=>b.PlatoonNumber==group.Number));
        static int Distance(Piece a,Piece b)
        {
            int x=a.Cell.X-b.Cell.X, y=a.Cell.Y-b.Cell.Y;
            return x*x+y*y;
        }
        var candidates=view.Own.Where(p=>p.Kind==Kind.Officer && Available(p) && !p.Garrisoned &&
                members.Any(m=>p.Sees(m.Cell,view.Tick)))
            .OrderBy(p=>p.PlatoonNumber!=null).ThenBy(p=>members.Min(m=>Distance(p,m))).ThenBy(p=>p.Id);
        foreach (var officer in candidates)
        {
            if (officer.PlatoonNumber==null)
            {
                var near=members.MinBy(p=>(p.Cell.Distance(group.Rally),p.Id))!;
                if (CanJoin(view,officer,near)) return new(officer.Id,null);
            }
            else if (merge && view.Platoons.FirstOrDefault(g=>g.Leader==officer.Id) is Platoon target &&
                target.Order?.Task!=Mission.Retreat && WithRecruits(view,target,members).Length<=Platoon.Limit &&
                members.All(p=>CanJoin(view,p,officer)))
                return new(officer.Id,target.Number);
        }
        return null;
    }

    public string? AcceptOffer(Side side,int number,OfficerOffer offer)
    {
        if (Paused || Finished) return "Partie angehalten";
        if (!platoons[(int)side].TryGetValue(number,out var group) || group.Offer!=offer)
            return "Anschluss nicht mehr möglich";
        var view=Observe(side);
        if (FindOffer(view,group)!=offer)
        {
            RefreshOffers(side);
            return "Anschluss nicht mehr möglich";
        }
        string? error=Transfer(view,group,offer);
        // Other platoons may have been offered this officer or the same
        // remaining seats. Do not leave those choices on the sidebar.
        RefreshOffers(side);
        return error;
    }

    private string? Transfer(BattleView view,Platoon group,OfficerOffer offer)
    {
        if (offer.Destination is not int destination)
            return ReplaceOfficer(view.Side,group.Number,offer.OfficerId);
        var target=platoons[(int)view.Side][destination];
        var members=view.Members(group.Number).ToArray();
        var slots=WithRecruits(view,target,members);
        RemovePlatoon(view.Side,group.Number);
        platoons[(int)view.Side][destination]=target with { Strength=slots };
        foreach (var unit in members) pieces[unit.Id]=Attach(unit,destination);
        return null;
    }

    private void UpdateSuccession()
    {
        if (Tick%TicksPerSecond!=0) return;
        RefreshOffers(Side.Blue,true);
        RefreshOffers(Side.Gold,true);
    }

    private void RefreshOffers(Side side,bool apply)
    {
        var groups=platoons[(int)side];
        var mode=succession[(int)side];
        BattleView? view=null;
        foreach (var group in groups.Values)
        {
            if (group.Leader!=null || group.Replacement!=null) continue;
            var offer=mode==Succession.Suggest || apply && mode==Succession.Automatic
                ? FindOffer(view??=Observe(side),group) : null;
            if (apply && mode==Succession.Automatic && offer!=null)
            {
                Transfer(view!,group,offer);
                // Later groups must see all newly occupied slots and officers.
                view=null;
            }
            else if (group.Offer!=offer)
                groups[group.Number]=group with { Offer=offer };
        }
    }
}
