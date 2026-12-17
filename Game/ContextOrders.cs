using Godot;
using Redoubt;
using System.Collections.Generic;
using System.Linq;

public partial class Main
{
    // One snapshot drives drawing, help and hit testing, including a menu that
    // stays open across simulation ticks. Selection can change between ticks.
    private sealed record OrderContext(Piece[] Units, OrderButton[] Featured, OrderButton[] More,
        OrderButton[] Management, OrderButton[] Ground, OrderButton[] Common);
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
        if (units.Length==0)
            return new([],[],[],[],[],contextIds.Count==0 ? [] : [ButtonFor(null)]);
        bool Has(Kind kind) => units.Any(p=>p.Kind==kind);
        int troops=units.Count(p=>p.Kind.GroundTroop());
        int guns=units.Count(p=>p.Kind.Artillery());
        bool platoon=Battle.SelectedPlatoon(view,contextIds)!=null;
        bool position=platoon || troops>0 && troops<units.Length &&
            Battle.SelectedPlatoon(view,units.Where(p=>p.Kind.GroundTroop()).Select(p=>p.Id).ToHashSet())!=null;
        var features=new List<OrderButton>();
        var more=new List<OrderButton>();
        var attack=ButtonFor(OrderKind.Attack);
        var patrol=ButtonFor(OrderKind.Patrol) with { Scope=UnitScope.Ground };
        var capture=ButtonFor(OrderKind.Capture) with { Scope=UnitScope.Ground };
        var retreat=ButtonFor(OrderKind.Retreat);
        if (troops==0) retreat=retreat with { Caption="Rückflug" };
        if (guns>0)
            features.AddRange([bombard,drum,fireLine,cease]);
        if (platoon)
            features.AddRange([administration.Single(o=>o.Action==Management.Defend),patrol,capture,retreat]);
        if (Has(Kind.Medic)) features.Add(aid);
        if (Has(Kind.Pioneer)) features.Add(repair);
        if (units.Any(p=>p.Stats.Power>0)) features.Add(attack);
        if (Has(Kind.Infantry)) features.Add(ButtonFor(OrderKind.Ambush) with { Scope=UnitScope.Ground });
        if (Has(Kind.Infantry) || Has(Kind.Flame)) features.Add(assault);
        if (Has(Kind.Infantry)) features.Add(blade);
        if (!platoon)
        {
            bool specialist=Has(Kind.Pioneer) || Has(Kind.Flame);
            if (troops>0 && !specialist) features.Add(patrol);
            if (units.Any(p=>p.Kind.Captures())) features.Add(capture);
            if (troops>0 || Has(Kind.Biplane)) features.Add(retreat);
            if (specialist) features.Add(patrol);
        }
        // The target letters remain available even with a direct Z button.
        more.AddRange(features.Where((o,i)=>i>=4 && o!=blade || o.Kind==OrderKind.Capture));
        if (units.Any(p=>Category(p)!=Category(units[0])))
        {
            foreach (var group in units.GroupBy(Category))
            {
                string name=group.Key switch
                {
                    UnitScope.Ground=>"Bodentrupps", UnitScope.Artillery=>"Artillerie",
                    _=>Has(Kind.Nest) && Has(Kind.Biplane) ? "MG und Flugzeuge" : Has(Kind.Nest) ? "MG" : "Flugzeuge"
                };
                if (group.Any(p=>p.Stats.Power>0))
                    more.Add(attack with { Caption=$"Angriff · {name}", Key=Key.None, Scope=group.Key });
                if (group.Key!=UnitScope.Artillery)
                    more.Add(ButtonFor(OrderKind.Stop) with { Caption=$"Halt · {name}", Key=Key.None, Scope=group.Key });
            }
            if (troops>0 && Has(Kind.Biplane))
            {
                more.Add(retreat with { Caption="Rückzug · Bodentrupps", Key=Key.None, Scope=UnitScope.Ground });
                more.Add(retreat with { Caption="Rückflug · Flugzeuge", Key=Key.None, Scope=UnitScope.Other });
            }
        }
        var focus=troops>0 ? FocusedPlatoon() : null;
        var management=administration.Where(o=>o.Action switch
        {
            Management.Enlist => troops==units.Length && units.Count(p=>p.Kind==Kind.Officer)==1 && CanEnlist,
            Management.Detach => focus!=null && units.Any(p=>p.Kind!=Kind.Officer) &&
                units.All(p=>p.Kind==Kind.Officer || p.PlatoonNumber==focus.Number),
            Management.Defend or Management.Tactic or Management.Recall => focus?.Leader!=null,
            Management.Request or Management.Commission => focus is { Leader:null },
            Management.Reinforce => focus!=null && view.Missing(focus).Any(),
            _ => focus!=null
        }).Select(o=>o.Action==Management.Tactic ? o with { Caption="Taktik · "+focus!.TacticLabel } : o).ToArray();
        OrderButton[] ground=troops==0 ? [] :
        [
            ButtonFor(OrderKind.Advance) with { Caption=position ? "Position" : "Vorrücken", Scope=UnitScope.Ground,
                Hint=position ? "Ziel wählen. Der Zug bezieht dort Position." : ButtonFor(OrderKind.Advance).Hint },
            ButtonFor(OrderKind.Cover) with { Scope=UnitScope.Ground },
            ButtonFor(OrderKind.Hold) with { Scope=UnitScope.Ground },
            release
        ];
        return new(units,features.Take(4).ToArray(),more.ToArray(),management,ground,
            [ButtonFor(OrderKind.Stop),ButtonFor(null)]);
    }

    private int Recipients(OrderButton order) => order.Kind==OrderKind.Ambush ? 1 : Commands.Units.Count(p=>
        (order.Scope==null || Category(p)==order.Scope) && (order switch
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

    private string? Disabled(OrderButton order)
    {
        if (order.Action==Management.Recall && FocusedPlatoon()?.Contact is not { Bypass:false })
            return "Keine Sicherung im Einsatz.";
        if (order==release && Recipients(order)==0) return "Kein markierter Bodentrupp hat Halt oder Stellung erhalten.";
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
        if (order.Action==Management.Defend) return FocusedPlatoon()?.Order?.Task==Mission.Defend;
        if (order.Helper!=null && assisting==order.Helper) return true;
        if (order.Kind!=null && plotting==order.Kind && plotList==order.Scope) return true;
        if (order.Kind is OrderKind.Advance or OrderKind.Patrol or OrderKind.Capture or OrderKind.Retreat &&
            Battle.SelectedPlatoon(view,contextIds)?.Order is PlatoonOrder mission)
            return mission.Task==order.Kind switch
            {
                OrderKind.Advance=>Mission.Position, OrderKind.Patrol=>Mission.Patrol,
                OrderKind.Capture=>Mission.Capture, _=>Mission.Retreat
            };
        return Commands.Units.Any(p=>(order.Scope==null || Category(p)==order.Scope) && (order switch
        {
            { Key:Key.X } => view.BayonetActive(p),
            { Helper:Kind.Medic } => p.PatientOrder!=null,
            { Helper:Kind.Pioneer } => p.RepairOrder!=null,
            { Kind:OrderKind.Stop } => p.Halted,
            { Kind:OrderKind kind } => (p.Assignment is FireOrder fire ? fire.Mode : p.Assignment?.Kind)==kind,
            _ => false
        }));
    }
}
