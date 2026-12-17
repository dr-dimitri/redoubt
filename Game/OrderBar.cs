using Godot;
using Redoubt;
using System;
using System.Linq;

public partial class Main
{
    // One entry supplies the button, keyboard binding, and help text.
    private sealed record OrderButton(OrderKind? Kind, string Caption, Key Key, string Hint,
        Management? Action = null, UnitScope? Scope = null, Kind? Helper = null);
    private static readonly Color ShelterTint = new("abe3ab");
    private static readonly Color AdvanceTint = new("ffc179"), PatrolTint = new("c9b8ff");
    private static readonly OrderButton[] Orders =
    [
        new(OrderKind.Attack,"Angreifen",Key.F,"Sichtbaren Gegner angreifen. Das gewählte Ziel hat Vorrang, solange es sichtbar bleibt."),
        new(OrderKind.Advance,"Vorrücken",Key.M,"Ziel wählen. Unterwegs selbstständig kämpfen und danach weiterziehen."),
        new(OrderKind.Patrol,"Patrouille",Key.U,"Zwei Punkte wählen. Die Trupps laufen zwischen ihnen hin und her."),
        new(OrderKind.Hold,"Stellung",Key.V,"Hier verteidigen. Sanitäter versorgen am Platz. J gibt die Stellung frei."),
        new(OrderKind.Cover,"Deckung",Key.D,"Freie Deckung aufsuchen. Danach gilt wieder der Zugauftrag oder F2."),
        new(OrderKind.Ambush,"Hinterhalt",Key.H,"Der nächste erreichbare Infanterietrupp wartet nach 3 s unbeobachtet im Haus oder Trichter."),
        new(OrderKind.Capture,"Einnehmen",Key.Z,"Nächstes freies oder gegnerisches Ziel einnehmen. Buchstaben wählen das Ziel direkt."),
        new(OrderKind.Retreat,"Rückzug",Key.T,"Zur Befestigung oder zum HQ, dann automatisch verteilen. Flugzeuge kehren zurück."),
        new(OrderKind.Stop,"Halt",Key.S,"Aufträge, Versorgung und Reparatur stoppen. Bodentrupps bleiben bis J oder zum Folgebefehl hier."),
        new(null,"Zentrieren",Key.C,"Kamera auf die ausgewählten Einheiten richten.")
    ];
    private Rect2 OrderBar => new(0,BottomEdge,Size.X,Bar);
    private void OrderIcon(OrderKind? kind, Vector2 center, Color color)
    {
        void Stroke(float a,float b,float c,float d,float w=2) =>
            Line(center+new Vector2(a,b),center+new Vector2(c,d),color,w);
        switch (kind)
        {
            case OrderKind.FireLine:
                Stroke(-10,6,10,-6);
                foreach (int i in new[]{-1,0,1})
                {
                    var dot = center+new Vector2(i*10,-i*6);
                    canvas.DrawCircle(dot,4,Slate);
                    canvas.DrawCircle(dot,3,color,false,1.8f,true);
                }
                break;
            case OrderKind.Barrage:
            case OrderKind.Assault:
            case OrderKind.Attack:
                canvas.DrawArc(center,9,.03f,Mathf.Pi*1.49f,24,color,2,true);
                Stroke(-3,3,11,-11,2.4f);
                Stroke(4,-11,11,-11);
                Stroke(11,-11,11,-4);
                break;
            case OrderKind.Advance:
                for (int i=-6; i<=3; i+=9)
                {
                    Stroke(i-2,-9,i+6,0,3);
                    Stroke(i+6,0,i-2,9,3);
                }
                break;
            case OrderKind.Patrol:
                Stroke(-10,-5,9,-5);
                Stroke(4,-10,9,-5);
                Stroke(4,0,9,-5);
                Stroke(10,5,-9,5);
                Stroke(-4,0,-9,5);
                Stroke(-4,10,-9,5);
                break;
            case OrderKind.Hold:
                canvas.DrawPolyline([center+new Vector2(-9,-8),center+new Vector2(0,-11),
                    center+new Vector2(9,-8),center+new Vector2(8,3),center+new Vector2(0,11),
                    center+new Vector2(-8,3),center+new Vector2(-9,-8)],color,2,true);
                Stroke(-3,-4,-3,4,2.6f);
                Stroke(3,-4,3,4,2.6f);
                break;
            case OrderKind.Cover:
                canvas.DrawCircle(center+new Vector2(0,-5),4,color);
                Stroke(-11,-1,-7,-1);
                Stroke(-7,-1,-5,7);
                Stroke(-5,7,5,7);
                Stroke(5,7,7,-1);
                Stroke(7,-1,11,-1);
                Stroke(-2,3,2,3,3);
                break;
            case OrderKind.Ambush:
                canvas.DrawPolyline([center+new Vector2(-11,0),center+new Vector2(-5,-6),
                    center+new Vector2(4,-6),center+new Vector2(11,0),center+new Vector2(5,6),
                    center+new Vector2(-4,6),center+new Vector2(-11,0)],color,2,true);
                canvas.DrawCircle(center,3,color);
                Stroke(-9,10,9,-10,2.6f);
                break;
            case OrderKind.Capture:
                Stroke(-6,11,-6,-10);
                Stroke(-10,11,0,11);
                canvas.DrawColoredPolygon([center+new Vector2(-6,-10),center+new Vector2(10,-10),
                    center+new Vector2(6,-5),center+new Vector2(10,0),center+new Vector2(-6,0)],color);
                break;
            case OrderKind.Retreat:
                for (int i=-4; i<6; i+=9)
                {
                    Stroke(i+4,-9,i-4,0,3);
                    Stroke(i+4,9,i-4,0,3);
                }
                break;
            case OrderKind.Stop:
                Fill(new(center-Vector2.One*7,new(14,14)),color);
                break;
            default:
                Frame(new(center-Vector2.One*9,new(18,18)),color,2);
                canvas.DrawCircle(center,3.8f,color);
                break;
        }
    }

    private Rect2 BarButton(float x,float width) => new(x,BottomEdge+4,width,Bar-8);
    internal Rect2 BarrageStop => BarButton(8,104);
    private int BarrageCount => view.Own.Count(p=>p.Assignment is FireOrder);
    private enum UnitScope { Ground, Artillery, Other }
    internal enum OrderMenu { More, Platoon }
    private OrderMenu? expanded;
    private static UnitScope Category(Piece p) => p.Kind.GroundTroop() ? UnitScope.Ground :
        p.Kind.Artillery() ? UnitScope.Artillery : UnitScope.Other;
    private static readonly OrderButton assault = new(OrderKind.Assault,"Graben stürmen",Key.None,
        "Gegnerische Grabenlinie wählen. Infanterie und Flammenwerfer rücken vor.",Scope:UnitScope.Ground);
    private static readonly OrderButton bombard = new(OrderKind.Barrage,"Dauerfeuer",Key.F,
        "Ein Kartenfeld wählen, auch im Nebel. Die Artillerie feuert bis zum Stopp.",Scope:UnitScope.Artillery);
    private static readonly OrderButton drum = new(OrderKind.Assault,"Trommelfeuer",Key.None,
        "Eine gegnerische Grabenlinie wählen. Die Artillerie wechselt zwischen erreichbaren Abschnitten.",Scope:UnitScope.Artillery);
    private static readonly OrderButton fireLine = new(OrderKind.FireLine,"Sperrfeuer",Key.I,
        "Linie ziehen oder zwei Punkte wählen. Das Ziel wechselt zwischen erreichbaren Feldern.",Scope:UnitScope.Artillery);
    private static readonly OrderButton cease = new(OrderKind.Stop,"Feuer einstellen",Key.None,
        "Nur laufende Feueraufträge der markierten Artillerie beenden. Verlegungen laufen weiter.",Scope:UnitScope.Artillery);
    private static readonly OrderButton aid = new(null,"Versorgen",Key.None,
        "Verwundeten eigenen Trupp wählen. Auch direkt per Rechtsklick mit einem Sanitäter.",Helper:Kind.Medic);
    private static readonly OrderButton repair = new(null,"Reparieren",Key.None,
        "Beschädigtes eigenes MG-Nest, Geschütz oder Ballon wählen. Auch direkt per Rechtsklick.",Helper:Kind.Pioneer);
    private static readonly OrderButton blade = new(null,"Bajonett",Key.X,
        "Bajonett manuell umschalten. Automatisch im Graben, beim Sturm und im Hinterhalt.");
    private static readonly OrderButton release = new(null,"Freigeben",Key.J,
        "Halt, Stellung oder Verteilung nach Rückzug lösen. Märsche und Patrouillen laufen weiter.",Scope:UnitScope.Ground);
    private static OrderButton ButtonFor(OrderKind? kind) => Orders.Single(o=>o.Kind==kind);
    private OrderButton[] OpenList => expanded switch
    {
        OrderMenu.More=>Commands.More, OrderMenu.Platoon=>Commands.Management, _=>[]
    };
    private static readonly OrderMenu[] menus=[OrderMenu.More,OrderMenu.Platoon];
    private bool ShowList(OrderMenu list) => (list==OrderMenu.More ? Commands.More : Commands.Management).Length>0;

    // Reserve all four specialist slots and both menus even when some are empty.
    // The muscle-memory keys M D V J S C never shift with the selection.
    private float StepWidth => (Size.X-124-134-222)/8;
    private Rect2 SpecialButton(int i) => BarButton(124+i*StepWidth,StepWidth-5+(i==3 ? 14 : 0));
    internal Rect2 ListButton(OrderMenu list) => list==OrderMenu.More
        ? BarButton(138+4*StepWidth,59) : BarButton(202+4*StepWidth,51);
    private static readonly Key[] directKeys = [Key.M,Key.D,Key.V,Key.J];
    internal Rect2 DirectButton(Key key) => BarButton(258+(4+Array.IndexOf(directKeys,key))*StepWidth,StepWidth-5);
    private Rect2 StopButton => BarButton(Size.X-222,90);
    private Rect2 CenterButton => BarButton(Size.X-127,119);
    private int MenuHeight => OpenList.Length*37+8+(expanded==OrderMenu.Platoon ? StrengthHeight : 0);
    private Rect2 MenuArea => expanded is OrderMenu list
        ? new(ListButton(list).Position.X,BottomEdge-MenuHeight,316,MenuHeight) : default;
    private Rect2 Entry(int index) => new(MenuArea.Position+new Vector2(4,4+index*37),new Vector2(MenuArea.Size.X-8,36));
    internal Rect2 ZoneButton(int i)
    {
        var row=Entry(Array.FindIndex(OpenList,o=>o.Kind==OrderKind.Capture));
        return new(row.End.X-30-(Location.Zones.Count-i)*33,row.Position.Y+3,30,30);
    }

    private int[] Participants(UnitScope? list) => Commands.Units.Where(p=>list==null || Category(p)==list)
        .Select(p=>p.Id).ToArray();

    private System.Collections.Generic.IEnumerable<(Rect2 Rect,OrderButton Order)> BarOrders()
    {
        var current=Commands;
        for (int i=0;i<current.Featured.Length;i++)
            yield return (SpecialButton(i),current.Featured[i]);
        foreach (var order in current.Ground)
            yield return (DirectButton(order.Key),order);
        foreach (var order in current.Common)
            yield return (order.Kind==null ? CenterButton : StopButton,order);
    }

    private static string Shortcut(OrderButton order) => order.Kind switch
    {
        OrderKind.Barrage=>"⇧F", OrderKind.Ambush=>"⇧H", _=>order.Key==Key.None ? "" : order.Key.ToString()
    };

    private static string Caption(OrderButton order) =>
        order.Action==Management.Defend ? "Verteidigen" : order.Caption;

    private readonly record struct ButtonText(string Label, int Font, float Width, float KeySpace,
        float Badge, bool Icon);

    private ButtonText MeasureCommand(OrderButton order, float width, int count, bool menu=false)
    {
        string label=menu ? order.Kind==OrderKind.Capture ? (Location.TrenchVictory ? "Graben einnehmen" : "Zone einnehmen") :
            order.Caption : Caption(order);
        bool showCount=!menu && (order==cease || order==release && count>0 ||
            count>0 && count!=Commands.Units.Length || order.Key==Key.S && count>1);
        if (order==blade)
        {
            var infantry=Commands.Units.Where(p=>p.Kind==Kind.Infantry).ToArray();
            label+=" "+(infantry.All(p=>p.ManualBayonet) ? "An" : infantry.Any(view.BayonetActive) ? "Auto" : "Aus");
            showCount=false;
        }
        int font=menu ? 14 : 12;
        float reserve=Shortcut(order).Length switch { 0=>4, 1=>19, _=>24 };
        float badge=showCount ? count>9 ? 23 : 16 : 0;
        float available=width-reserve-(menu ? 42 : showCount ? badge+8 : 7);
        float measured=interfaceFont.GetStringSize(label,fontSize:font).X;
        bool icon=menu || !showCount && (order.Kind!=null || order.Helper!=null) && measured+28<=available;
        if (icon && !menu) available-=27;
        if (!menu && measured>available) font=11;
        return new(label,font,available,reserve,badge,icon);
    }

    private void DrawCommand(Rect2 r,OrderButton order,bool menu)
    {
        bool enabled=Disabled(order)==null;
        bool active=enabled && Highlighted(order);
        var tint=!enabled ? Patina : order.Kind switch
        {
            OrderKind.Advance=>AdvanceTint, OrderKind.Patrol=>PatrolTint, OrderKind.Cover or OrderKind.Ambush=>ShelterTint,
            OrderKind.Attack or OrderKind.Assault or OrderKind.Barrage or OrderKind.FireLine=>Enemy,
            _ when order==cease || order.Action==Management.Disband=>Enemy,
            _ when order.Helper!=null=>ShelterTint, _=>Brass
        };
        var mid=r.GetCenter();
        Fill(r,enabled && r.HasPoint(cursor) ? Hover : active ? Active : Slate);
        if (!menu) Frame(r,active ? Mine : Trim);
        int count=Recipients(order);
        var text=MeasureCommand(order,r.Size.X,count,menu);
        if (text.Badge>0)
        {
            var badge=new Rect2(r.Position.X+4,mid.Y-9,text.Badge,18);
            Fill(badge,Ink);
            Text(count.ToString(),badge.GetCenter().X,mid.Y+4,12,enabled ? Mine : Patina,true);
        }
        if (text.Icon)
        {
            var at=new Vector2(r.Position.X+18,mid.Y);
            if (order.Action!=null) Arrow(at,1,tint);
            else if (order.Helper is Kind role) SupportIcon(role,at,tint);
            else OrderIcon(order.Kind,at,tint);
        }
        Text(text.Label,r.End.X-text.KeySpace-text.Width,mid.Y+4,text.Font,enabled ? Ivory : Patina,maxWidth:text.Width);
        if (order.Key!=Key.None) Text(Shortcut(order),r.End.X-text.KeySpace*.55f,mid.Y+4,12,tint,true);
        if (!menu || order.Kind!=OrderKind.Capture) return;
        for (int zone=0;zone<Location.Zones.Count;zone++)
        {
            var button=ZoneButton(zone);
            Fill(button,button.HasPoint(cursor) ? Active : Ink);
            Frame(button,ZoneColor(zone));
            Text(Letter(zone),button.GetCenter().X,mid.Y+5,13,ZoneColor(zone),true);
        }
    }

    private string GunReserve(Piece[] guns)
    {
        if (view.UnlimitedSupply) return "Munition unbegrenzt";
        int waiting = guns.Count(g=>!view.HasAmmunition(g));
        if (waiting==guns.Length)
            return guns[0].Assignment is FireOrder first &&
                guns.All(g=>g.Assignment is FireOrder order && order.Mode==first.Mode)
                ? Activity(guns[0],view.Tick) : $"Keine Munition · Lieferung in {view.DeliverySeconds} s";
        string estimate = $"Munition für ca. {view.ReserveSeconds(session.Selection)} s";
        return waiting==0 ? estimate : $"{estimate}   ·   {waiting} ohne Munition";
    }

    internal string? ArtilleryStatus { get; private set; }

    private void DrawOrders()
    {
        ArtilleryStatus=null;
        Fill(OrderBar,Ink);
        Fill(new(0,BottomEdge,Size.X,1),Hairline);
        if (BarrageCount>0) DrawBarrageStop();
        else
        {
            Text("BEFEHLE",10,BottomEdge+14,11,Brass);
            Text($"{session.Selection.Count} gewählt",10,BottomEdge+28,12,Mine);
        }
        foreach (var (rect,order) in BarOrders()) DrawCommand(rect,order,false);
        foreach (var list in menus)
        {
            if (!ShowList(list)) continue;
            var r=ListButton(list);
            bool open=expanded==list;
            Fill(r,open ? Active : r.HasPoint(cursor) ? Hover : Slate);
            Frame(r,open ? Brass : Trim);
            Text(list==OrderMenu.More ? "Mehr" : "Zug",r.Position.X+7,r.GetCenter().Y+4,12,Ivory);
            var arrow=new Vector2(r.End.X-13,r.GetCenter().Y);
            var peak=arrow+Vector2.Up*(open ? -3 : 3);
            Line(arrow-Vector2.Right*5,peak,Brass,1.4f);
            Line(peak,arrow+Vector2.Right*5,Brass,1.4f);
        }
        if (Commands.Units.Length==0)
            Text("Einheit auf der Karte oder in der Liste auswählen",130,BottomEdge+22,13,Muted);
        else if (Commands.Ground.Length==0 && SelectedGuns() is {Length:>0} guns)
        {
            string status = GunReserve(guns);
            bool firing = guns.Any(p=>p.Assignment is FireOrder);
            int? next = guns.Where(p=>(!firing || p.Assignment is FireOrder) && view.HasAmmunition(p))
                .Min(p=>(int?)p.NextShot);
            if (next is int at)
            {
                int secs=Mathf.CeilToInt((at-view.Tick)/(float)Battle.TicksPerSecond);
                status = (secs>0 ? $"Nächster Schuss in {secs} s" : "Artillerie bereit")+"   ·   "+status;
            }
            ArtilleryStatus=status;
            Text(status,DirectButton(Key.M).Position.X+8,BottomEdge+22,12,next==null ? Enemy : Brass);
        }
        if (expanded==null) return;
        Fill(MenuArea,Ink);
        Frame(MenuArea,Brass);
        if (expanded==OrderMenu.Platoon) DrawStrength();
        for (int i=0;i<OpenList.Length;i++) DrawCommand(Entry(i),OpenList[i],true);
    }

    private void DrawBarrageStop()
    {
        var stop=BarrageStop;
        Fill(stop,stop.HasPoint(cursor) ? new("91352b") : new("662d28"));
        Frame(stop,Enemy);
        var center=stop.GetCenter();
        Text("Alle Geschütze",center.X,center.Y-2,11,Ivory,true);
        Text($"Feuer aus · {BarrageCount}",center.X,center.Y+11,11,Ivory,true);
    }

    private void StopFire(bool selectedOnly)
    {
        Choose(null);
        var result=session.StopBarrage(selectedOnly);
        playtest?.Record(view.Tick,"StopBarrage",view.Own.Where(p=>p.Assignment is FireOrder &&
            (!selectedOnly || session.Selection.Contains(p.Id))).Select(p=>p.Id),result);
        var after=session.View;
        ConfirmOrder(after);
        view=after;
        routes.Clear();
        Notify(result);
    }

    private void Issue(OrderButton order, int? zone = null)
    {
        if (Disabled(order)!=null) return;
        if (order==cease) { StopFire(true); return; }
        if (order==release) { ReleaseSelection(); return; }
        if (order==blade) { ToggleBayonet(); return; }
        Choose(null);
        var list=order.Scope;
        if (order.Helper is Kind helper)
        {
            assisting=helper;
            return;
        }
        if (order.Action is Management action)
        {
            Manage(action);
            return;
        }
        if (order.Kind is OrderKind.Advance or OrderKind.Patrol or OrderKind.Barrage or OrderKind.FireLine
            or OrderKind.Assault or OrderKind.Ambush)
        {
            if (!CanPlot(order.Kind.Value,list))
                Notify(list==UnitScope.Artillery ? "Einsatzbereite Artillerie wählen" :
                    order.Kind==OrderKind.Ambush ? "Infanterie wählen" :
                    order.Kind==OrderKind.Assault ? "Infanterie oder Flammenwerfer wählen" :
                    "Einsatzbereite Trupps wählen");
            else
            {
                plotting = order.Kind;
                session.Attempt?.PreviewStarted();
                plotList = list;
            }
        }
        else if (order.Kind is OrderKind kind)
        {
            Notify(IssueOrder(Participants(list),kind,zone));
            view = session.View;
            routes.Clear();
        }
        else if (session.Selection.Count == 0)
            Notify("Zuerst eine Einheit wählen");
        else
            CenterSelection();
    }
    private bool CommandKey(InputEventKey key)
    {
        int slot = (int)key.Keycode-(int)Key.Key1;
        if (slot>=0 && slot<Session.GroupCount && (key.MetaPressed || key.AltPressed))
        {
            UseGroup(slot,key.MetaPressed,key.ShiftPressed,false);
            return true;
        }
        if (key.MetaPressed || key.CtrlPressed || key.AltPressed)
            return false;
        if (key.Keycode==Key.F3 && CanSwitch)
        {
            SwitchSide();
            return true;
        }
        if (key.Keycode==Key.X)
        {
            ToggleBayonet();
            return true;
        }
        if (key.Keycode==Key.G && TrainingPost is {Kind:Kind.Barracks} post)
        {
            ChangeRally(post,post.Rally==RallyMode.Trench ? RallyMode.Defend : RallyMode.Trench);
            return true;
        }
        if (directKeys.Contains(key.Keycode))
        {
            if (Commands.Ground.FirstOrDefault(o=>o.Key==key.Keycode) is OrderButton ground)
                Issue(ground);
            else Notify("Einen Bodentrupp wählen");
            return true;
        }
        if (key.Keycode==bombard.Key && key.ShiftPressed)
        {
            Issue(bombard);
            return true;
        }
        if (key.Keycode==fireLine.Key)
        {
            Issue(fireLine);
            return true;
        }
        foreach (var order in Orders)
            if (order.Key == key.Keycode && (order.Kind!=OrderKind.Ambush || key.ShiftPressed))
            {
                var button=Commands.Featured.Concat(Commands.More).FirstOrDefault(o=>o.Kind==order.Kind && o.Key==order.Key);
                Issue(button ?? order);
                return true;
            }
        return false;
    }

    private (OrderButton? Order,int? Zone) PointedOrder()
    {
        if (MenuArea.HasPoint(cursor))
        {
            for (int i=0;i<OpenList.Length;i++)
                if (Entry(i).HasPoint(cursor))
                {
                    if (OpenList[i].Kind==OrderKind.Capture)
                        for (int j=0;j<Location.Zones.Count;j++)
                            if (ZoneButton(j).HasPoint(cursor)) return (OpenList[i],j);
                    return (OpenList[i],null);
                }
        }
        if (OrderBar.HasPoint(cursor))
            foreach (var (rect,order) in BarOrders())
                if (rect.HasPoint(cursor)) return (order,null);
        return (null,null);
    }

    private bool OrderClick(bool right)
    {
        if (!right && BarrageStop.HasPoint(cursor) && BarrageCount>0)
        {
            StopFire(false);
            return true;
        }
        if (!right && TrainingPost==null)
        {
            foreach (var list in menus)
                if (ListButton(list).HasPoint(cursor) && ShowList(list))
                {
                    bool open=expanded!=list;
                    Choose(null);
                    if (open) expanded=list;
                    return true;
                }
            var (order,zone)=PointedOrder();
            if (order!=null)
            {
                Issue(order,zone);
                return true;
            }
        }
        bool close=expanded!=null;
        expanded=null;
        return OrderBar.HasPoint(cursor) || close && OnMap(cursor);
    }

    private string? PanelHint()
    {
        if (CanSwitch && SideButton.HasPoint(cursor))
            return "F3   Seite wechseln   ·   H zum eigenen HQ";
        if (ShowBayonet && BayonetButton.HasPoint(cursor))
            return "Automatisch im Graben, beim Sturm und im Hinterhalt   ·   10 % Fehlschüsse";
        if (AutonomyButton.HasPoint(cursor))
            return "F2   Autonomie für die Auswahl oder als Vorgabe ändern   ·   J   Halt oder Stellung freigeben";
        if (AmmunitionArea.HasPoint(cursor))
            return AmmunitionHint;
        if (ZoneAt(cursor) is int index)
            return $"{Letter(index)}   ·   {ZoneStatus(index)}   ·   Klick zum Zentrieren   ·   Rechtsklick zum Einnehmen";
        if (BarrageStop.HasPoint(cursor) && BarrageCount>0)
            return "Alle eigenen Feueraufträge beenden. Bereits abgefeuerte Geschosse schlagen noch ein.";
        var (order,zone)=PointedOrder();
        if (zone is int z) return $"{Letter(z)}   ·   {ZoneStatus(z)}   ·   Ziel einnehmen";
        if (order!=null)
        {
            if (Disabled(order) is string reason) return reason;
            if (order.Action==Management.Tactic && FocusedPlatoon() is { } platoon)
            {
                if (platoon.Decision?.Choice.Action==MarchAction.Regroup)
                    return "Der Offizier wartet kurz auf die Sicherung, bevor er den bedrohten Weg weitergeht.";
                if (platoon.Bound is { CheckingRoute:true } checking)
                    return $"Sprung {checking.Number} beendet. Bleibt der Weg eine Sekunde frei, marschiert der Zug gemeinsam weiter.";
                if (platoon.Decision is { Choice:var chosen, Alternative:MarchOption other })
                {
                    string costs=$"Aufwand   ·   {chosen.Label} {chosen.Cost}   ·   {other.Label} {other.Cost}";
                    return platoon.Bound is { } leap ? $"Sprung {leap.Number}   ·   {costs}" : costs+"   ·   Klick wechselt Taktik";
                }
                if (platoon.Bound is { } bound)
                    return $"Sprung {bound.Number}   ·   {bound.MovingName} rückt vor, {bound.CoverName} sichert bis zur Ankunft. Klick wechselt Taktik.";
                return platoon.Tactic switch
                {
                    MarchTactic.Closed => "Der Zug bleibt zusammen. Klick wechselt zu Flexibel.",
                    MarchTactic.Flexible => "Offizier wählt Umgehen, Binden oder Sprünge. Klick wechselt zu Auftragsorientiert.",
                    MarchTactic.Objective => "Der Offizier gewichtet das Tempo stärker. Klick wechselt zu Überschlagend.",
                    _ => "Ab vier freien Kampftrupps sichern zwei Gruppen abwechselnd. Klick wechselt zu Geschlossen."
                };
            }
            if (CommandedPlatoon(order) is { } target)
            {
                int planes=ReturningPlanes(order);
                string flight=planes==0 ? "" : $" + {planes} im Rückflug";
                return $"{target.Group.Number}. Zug · {target.Following} von {target.Total}{flight}   ·   {order.Hint}";
            }
            string scope=order switch
            {
                { Helper:Kind.Medic }=>"Sanitäter", { Helper:Kind.Pioneer }=>"Pioniere",
                { Key:Key.X } or { Kind:OrderKind.Ambush }=>"Infanterie",
                { Scope:UnitScope.Ground }=>"Bodentrupps", { Scope:UnitScope.Artillery }=>"Geschütze",
                { Scope:UnitScope.Other }=>"MG / Flugzeuge", _=>"Auswahl"
            };
            return order.Action!=null || order.Key==Key.C ? order.Hint :
                $"{scope} ({Recipients(order)})   ·   {order.Hint}";
        }
        foreach (var list in menus)
            if (ListButton(list).HasPoint(cursor) && ShowList(list))
                return list==OrderMenu.More ? "Weitere Befehle für die Auswahl" : "Zug bilden, führen oder ergänzen";
        if (FoldButton.HasPoint(cursor))
            return folded ? "Gruppen einblenden" : "Gruppen ausblenden";
        if (!InSidebar(cursor))
            return null;
        for (int i=0; i<Session.GroupCount; i++)
        {
            if (!GroupButton(i).HasPoint(cursor))
                continue;
            if (session.Group(i).Count == 0)
                return $"Gruppe {i+1}   ·   Auswahl hier speichern   ·   Cmd + {i+1}";
            if (ClearButton(i).HasPoint(cursor))
                return $"Gruppe {i+1} auflösen   ·   Die Einheiten bleiben erhalten";
            return $"Gruppe {i+1}   ·   Alt + {i+1} auswählen   ·   Doppelklick zentriert   ·   Rechtsklick neu belegen";
        }
        if (AllButton.HasPoint(cursor))
            return "Alle einsatzbereiten mobilen Einheiten auswählen";
        var rows = Rows();
        for (int i=0; i<RowCount && firstRow+i<rows.Length; i++)
            if (UnitRow(i).HasPoint(cursor))
            {
                if ((rows[firstRow+i].Group?.Leader!=null || rows[firstRow+i].Unit?.Kind==Kind.Officer) && CanEnlist)
                    return "Umschalt + Rechtsklick   ·   Gewählte Trupps diesem Offizier unterstellen";
                if (rows[firstRow+i].Group is Platoon group)
                    return $"{group.Number}. Zug · {group.Status(view)} · Pfeil klappt auf · Klick wählt alle · Doppelklick zentriert";
                var p = rows[firstRow+i].Unit!;
                if (p.Kind==Kind.Officer && session.Selection.Contains(p.Id))
                    return $"{p.Name}   ·   {p.Health}/{p.Stats.Health}   ·   Doppelklick zentriert";
                var groups = Memberships(p.Id);
                string bayonet = !view.BayonetActive(p) ? "" :
                    p.ManualBayonet ? "   ·   Bajonett an" : "   ·   Bajonett automatisch";
                string assigned = groups.Length==0 ? "" : $"   ·   Gruppen {string.Join(", ",groups)}";
                string autonomy = p.Kind.GroundTroop()
                    ? $"   ·   {(p.Override==null ? "Vorgabe" : "Eigene Stufe")}   {view.Level(p).Title()}" : "";
                return $"{p.Name}   ·   {p.Health}/{p.Stats.Health}{bayonet}{assigned}{autonomy}   ·   Umschalt für Mehrfachauswahl   ·   Doppelklick zentriert";
            }
        return null;
    }
}
