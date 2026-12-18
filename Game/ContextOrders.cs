using Godot;
using Redoubt;
using System.Collections.Generic;
using System.Linq;

public partial class Main
{
    // One snapshot drives drawing, help and hit testing, including a menu that
    // stays open across simulation ticks. Selection can change between ticks.
    private sealed record PlatoonContext(Platoon Group, Piece Officer, int Following, int Total, bool Direct);
    private sealed record OrderSection(OrderMenu Id, OrderButton[] Buttons, OrderButton[] Entries);
    private sealed record OrderContext(Piece[] Units, bool HasGround, OrderSection[] Sections,
        HashSet<int> Assault,PlatoonContext? Platoon=null)
    {
        public OrderSection Section(OrderMenu menu) => Sections[(int)menu];
        public IEnumerable<OrderButton> All => Sections.SelectMany(s=>s.Buttons.Concat(s.Entries));
    }
    private OrderContext? context;
    private BattleView? contextView;
    private readonly HashSet<int> contextIds=[];
    private OrderContext Commands
    {
        get
        {
            if (context==null || !ReferenceEquals(contextView,view) || !contextIds.SetEquals(session.Selection))
            {
                contextView=view;
                contextIds.Clear();
                contextIds.UnionWith(session.Selection);
                context=BuildCommands();
            }
            return context;
        }
    }

    private OrderContext BuildCommands()
    {
        var units=view.Own.Where(p=>contextIds.Contains(p.Id) && p.Commandable(view.Tick)).ToArray();
        bool Has(Kind kind) => units.Any(p=>p.Kind==kind);
        int troops=units.Count(p=>p.Kind.GroundTroop());
        bool guns=units.Any(p=>p.Kind.Artillery());
        bool mixed=units.Any(p=>Category(p)!=Category(units[0]));
        var formation=Battle.SelectedGroundPlatoon(view,units);
        var general=new List<OrderButton>();
        var more=new List<OrderButton>();
        var skills=new List<OrderButton>();
        var officerOrders=new List<OrderButton>();
        var management=new List<OrderButton>();
        var attack=ButtonFor(OrderKind.Attack);
        var patrol=ButtonFor(OrderKind.Patrol) with { Scope=UnitScope.Ground };
        var capture=ButtonFor(OrderKind.Capture) with { Scope=UnitScope.Ground };
        var retreat=ButtonFor(OrderKind.Retreat);
        if (troops==0) retreat=retreat with { Caption="Rückflug", Hint="Zum Heimatflugplatz zurückkehren." };
        else if (formation!=null)
            retreat=retreat with { Hint="Freie Mitglieder ziehen sich gedeckt zurück. Umschalt + T löst auch Einzelaufträge aller Fußtrupps ab." };

        if (guns) skills.AddRange([bombard,drum,fireLine,cease]);
        if (Has(Kind.Medic)) skills.Add(aid);
        if (Has(Kind.Pioneer)) skills.Add(repair);
        if (Has(Kind.Infantry)) skills.Add(ButtonFor(OrderKind.Ambush) with { Scope=UnitScope.Ground });
        var (led,individual)=Battle.AssaultSelection(view,units);
        var attackers=individual.Select(p=>p.Id).ToHashSet();
        foreach (var group in led)
            if (!units.Any(p=>p.Id==group.Leader && p.HasHouseOrder))
                attackers.UnionWith(view.Members(group.Number).Where(p=>p.CanFollowPlatoon &&
                    Battle.CanAssault(p.Kind)).Select(p=>p.Id));
        if (led.Length>0 || attackers.Count>0) skills.Add(assault);
        if (Has(Kind.Infantry))
        {
            if (formation!=null && !guns) skills.Insert(0,blade);
            else skills.Add(blade);
        }

        if (troops>0)
        {
            var march=ButtonFor(OrderKind.Advance) with { Scope=UnitScope.Ground };
            if (formation==null) general.Add(march);
            else officerOrders.Add(march with { Caption="Position", Hint="Ziel wählen. Der Zug bezieht dort Position." });
            general.Add(ButtonFor(OrderKind.Cover) with { Scope=UnitScope.Ground });
            general.Add(ButtonFor(OrderKind.Hold) with { Scope=UnitScope.Ground });
            general.Add(release);
        }
        if (units.Length>0) general.Add(ButtonFor(OrderKind.Stop));
        if (units.Any(p=>p.Stats.Power>0))
            (guns && troops>0 ? more : general).Add(attack);

        // A mission and its explicit zone picker belong to the same section.
        // Artillery keeps all four fire controls even alongside a whole platoon.
        if (formation!=null)
        {
            var destinations=troops==units.Length ? officerOrders : management;
            destinations.AddRange([administration.Single(o=>o.Action==Management.Defend),patrol,capture,retreat]);
            if (destinations==officerOrders) management.Add(capture);
        }
        else
        {
            // Keep the three movement orders together when role-specific
            // buttons or separate orders for several categories need space.
            var destinations=troops>0 && (skills.Count>=2 || mixed) ? more : general;
            if (troops>0) destinations.Add(patrol);
            if (units.Any(p=>p.Kind.Captures()))
            {
                if (destinations==general) general.Add(capture);
                more.Add(capture);
            }
            if (troops>0 || Has(Kind.Biplane)) destinations.Add(retreat);
        }
        if (mixed)
        {
            foreach (var group in units.GroupBy(Category))
            {
                string name=group.Key switch
                {
                    UnitScope.Ground=>"Bodentrupps", UnitScope.Artillery=>"Artillerie",
                    _=>Has(Kind.Nest) && Has(Kind.Biplane) ? "MG und Flugzeuge" : Has(Kind.Nest) ? "MG" : "Flugzeuge"
                };
                if (group.Any(p=>p.Stats.Power>0) && units.Any(p=>Category(p)!=group.Key && p.Stats.Power>0))
                    more.Add(attack with { Caption=$"Angriff · {name}", Key=Key.None, Scope=group.Key });
                if (group.Key!=UnitScope.Artillery)
                    more.Add(ButtonFor(OrderKind.Stop) with { Caption=$"Halt · {name}", Key=Key.None, Scope=group.Key });
            }
            if (troops>0 && Has(Kind.Biplane))
            {
                (formation==null ? more : management).Add(retreat with { Caption="Rückzug · Bodentrupps", Key=Key.None, Scope=UnitScope.Ground });
                more.Add(retreat with { Caption="Rückflug · Flugzeuge", Key=Key.None, Scope=UnitScope.Other,
                    Hint="Nur Flugzeuge zum Heimatflugplatz zurückrufen." });
            }
        }
        var focus=troops>0 ? formation ?? FocusedPlatoon() : null;
        PlatoonContext? target=null;
        if (focus?.Leader is int leader)
        {
            var members=view.Members(focus.Number).ToArray();
            var officer=members.Single(p=>p.Id==leader);
            int following=members.Count(p=>p.Id==leader || p.CanFollowPlatoon);
            target=new(focus,officer,following,members.Length,formation!=null);
        }
        management.AddRange(administration.Where(o=>o.Action switch
        {
            Management.Enlist => troops==units.Length && units.Count(p=>p.Kind==Kind.Officer)==1 && CanEnlist,
            Management.Detach => focus!=null && units.Any(p=>p.Kind!=Kind.Officer) &&
                units.All(p=>p.Kind==Kind.Officer || p.PlatoonNumber==focus.Number),
            Management.Defend => formation==null && focus?.Leader!=null,
            Management.Tactic or Management.Recall => focus?.Leader!=null,
            Management.Request or Management.Commission => focus is { Leader:null },
            Management.Reinforce => focus!=null && view.Missing(focus).Any(),
            _ => focus!=null
        }).Select(o=>o.Action==Management.Tactic ? o with { Caption="Taktik · "+focus!.TacticLabel } : o));

        // Preserve the most frequent actions. Extra abilities stay with their
        // troop type, never in the menu for general orders or platoon command.
        int slots=formation!=null && !guns ? 2 : 4;
        return new(units,troops>0,[
            new(OrderMenu.General,general.ToArray(),more.ToArray()),
            new(OrderMenu.Skills,skills.Take(slots).ToArray(),skills.Skip(slots).ToArray()),
            new(OrderMenu.Platoon,officerOrders.ToArray(),management.ToArray())
        ],attackers,target);
    }

    private PlatoonContext? CommandedPlatoon(OrderButton order) => order.Action==Management.Defend ? Commands.Platoon :
        order.Scope!=UnitScope.Other && PlatoonOrder.MissionFor(order.Kind)!=null &&
        Commands.Platoon is { Direct:true } target ? target : null;

    private int ReturningPlanes(OrderButton order) => order.Kind==OrderKind.Retreat && order.Scope==null ?
        Commands.Units.Count(p=>p.Flight!=null) : 0;

    private int Recipients(OrderButton order)
    {
        if (order.Kind==OrderKind.Ambush) return 1;
        if (order==assault) return Commands.Assault.Count;
        if (CommandedPlatoon(order) is { } target)
            return target.Officer.HasHouseOrder ? 0 : target.Following+ReturningPlanes(order);
        return Commands.Units.Count(p=>(order.Scope==null || Category(p)==order.Scope) && (order switch
        {
            { Key:Key.J } => p.CanRelease,
            { Key:Key.X } => p.Kind==Kind.Infantry,
            { Helper:Kind role } => p.Kind==role,
            { Kind:OrderKind.Assault } => Battle.CanAssault(p.Kind),
            { Kind:OrderKind.Stop, Scope:UnitScope.Artillery } => p.Assignment is FireOrder,
            { Kind:OrderKind.Capture } => p.Kind.Captures(),
            { Kind:OrderKind.Attack } => p.Stats.Power>0,
            { Kind:OrderKind.Retreat } => p.Kind.GroundTroop() || p.Flight!=null,
            _ => true
        }));
    }

    private string? Disabled(OrderButton order)
    {
        if (CommandedPlatoon(order)?.Officer.HasHouseOrder==true)
            return "Der Offizier muss zuerst das Gebäude verlassen.";
        if (order.Action==Management.Recall && FocusedPlatoon()?.Contact is not { Bypass:false })
            return "Keine Sicherung im Einsatz.";
        if (order==release && Recipients(order)==0) return "Kein markierter Bodentrupp kann freigegeben werden.";
        if (order==assault && Recipients(order)==0) return "Kein freier Sturmtrupp mit einsatzbereitem Offizier.";
        if (order==cease && Recipients(order)==0) return "Kein markiertes Geschütz hat einen Feuerauftrag.";
        if (order==repair && !SupportTargets(Kind.Pioneer).Any()) return "Keine beschädigten eigenen Stellungen oder Ballone.";
        if (order==aid && Recipients(order)!=1) return "Für einen Behandlungsauftrag genau einen Sanitäter auswählen.";
        if (order==aid && Commands.Units.Any(p=>p.Kind==Kind.Medic && p.BoundToHouse))
            return "Der Sanitäter muss zuerst das Gebäude verlassen.";
        if (order==aid && !SupportTargets(Kind.Medic).Any()) return "Kein verwundeter eigener Trupp verfügbar.";
        if (order.Action==Management.Commission && !Commands.Units.Any(p=>p.Kind==Kind.Officer && p.PlatoonNumber==null))
            return "Einen freien Offizier hinzuwählen.";
        return null;
    }

    private bool Highlighted(OrderButton order)
    {
        if (order==release) return Recipients(order)>0;
        if (order==cease) return false;
        if (order.Helper!=null && assisting==order.Helper) return true;
        if (order.Kind!=null && plotting==order.Kind && plotList==order.Scope) return true;
        if (order==assault && Commands.Platoon is { Direct:true } command)
            return command.Group.Order?.Task==Mission.Assault && command.Officer.CanFollowPlatoon;
        if (CommandedPlatoon(order) is { } target)
        {
            var task=order.Action==Management.Defend ? Mission.Defend : PlatoonOrder.MissionFor(order.Kind);
            if (target.Group.Order?.Task!=task) return false;
            var officer=target.Officer;
            return task==Mission.Retreat ? officer.Assignment?.Kind==OrderKind.Retreat ||
                officer.Automatic?.AfterRetreat==true : officer.CanFollowPlatoon;
        }
        return Commands.Units.Any(p=>(order.Scope==null || Category(p)==order.Scope) && (order switch
        {
            { Key:Key.X } => view.BayonetActive(p),
            { Helper:Kind.Medic } => p.PatientOrder!=null,
            { Helper:Kind.Pioneer } => p.RepairOrder!=null,
            { Kind:OrderKind.Stop } => p.Halted,
            { Kind:OrderKind.Hold } => p.Assignment?.Kind==OrderKind.Hold && p.Directed,
            { Kind:OrderKind kind } => (p.Assignment is FireOrder fire ? fire.Mode : p.Assignment?.Kind)==kind,
            _ => false
        }));
    }
}
