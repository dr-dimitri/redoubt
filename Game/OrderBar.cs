using Godot;
using Redoubt;
using System;
using System.Linq;

public partial class Main
{
    // One entry supplies the button, keyboard binding, and help text.
    private sealed record OrderButton(OrderKind? Kind, string Caption, Key Key, string Hint,
        string? SecondLine = null, Management? Action = null);
    private static readonly Color ShelterTint = new("abe3ab");
    private static readonly Color AdvanceTint = new("ffc179"), PatrolTint = new("c9b8ff");
    private static readonly OrderButton[] Orders =
    [
        new(OrderKind.Attack,"Feind",Key.F,"Sichtbaren Gegner angreifen. Das gewählte Ziel hat Vorrang, solange es sichtbar bleibt.","angreifen"),
        new(OrderKind.Advance,"Vorrücken",Key.M,"Ziel wählen. Unterwegs selbstständig kämpfen und danach weiterziehen."),
        new(OrderKind.Patrol,"Patrouillieren",Key.U,"Zwei Punkte wählen. Die Trupps laufen zwischen ihnen hin und her."),
        new(OrderKind.Hold,"Stellung",Key.V,"Hier bleiben und die Stellung bis zum nächsten Auftrag verteidigen.","halten"),
        new(OrderKind.Cover,"In Deckung",Key.D,"Nächsten freien Graben, Granattrichter oder ein Dorfgebäude aufsuchen.","gehen"),
        new(OrderKind.Ambush,"Hinterhalt",Key.H,"Haus oder Trichter wählen. Nach 3 s unbeobachtet wartet der Trupp auf Gegner im Nachbarfeld."),
        new(OrderKind.Capture,"Kontrollzone",Key.Z,"Nächstes freies oder gegnerisches Ziel einnehmen. Buchstaben wählen das Ziel direkt.","einnehmen"),
        new(OrderKind.Retreat,"Rückzug",Key.T,"Zur Befestigung oder zum HQ, dann automatisch verteilen. Flugzeuge kehren zurück."),
        new(OrderKind.Stop,"Halt",Key.S,"Auftrag beenden. Bodentrupps bleiben bis zur Freigabe mit J oder einem neuen Auftrag hier."),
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
    private int BarrageCount => view.Own.Count(p=>p.Assignment?.Kind==OrderKind.Barrage);

    internal enum UnitList { Infantry, Artillery, Other, Platoon }
    private UnitList? expanded;
    private static UnitList Category(Piece p) => p.Kind.GroundTroop() ? UnitList.Infantry :
        p.Kind.Artillery() ? UnitList.Artillery : UnitList.Other;
    private static readonly OrderButton assault = new(OrderKind.Assault,"Graben stürmen",Key.None,
        "Gegnerische Grabenlinie wählen. Infanterie und Flammenwerfer rücken vor.");
    private static readonly OrderButton bombard = new(OrderKind.Barrage,"Dauerfeuer",Key.F,
        "Ein Kartenfeld wählen, auch im Nebel. Die Artillerie feuert bis zum Stopp.");
    private static readonly OrderButton fireLine = new(OrderKind.FireLine,"Sperrfeuer",Key.I,
        "Linie ziehen oder zwei Punkte wählen. Das Ziel wechselt zufällig zwischen erreichbaren Feldern.");
    private static OrderButton ButtonFor(OrderKind? kind) => Orders.Single(o=>o.Kind==kind);
    private static readonly OrderButton[] infantry = [..Orders.Where(o=>o.Kind!=null),assault];
    private static readonly OrderButton[] artillery = [bombard,assault with { Caption="Trommelfeuer",
        Hint="Eine gegnerische Grabenlinie wählen. Die Artillerie wechselt zwischen erreichbaren Abschnitten." },
        fireLine, ButtonFor(OrderKind.Attack),ButtonFor(OrderKind.Stop) with { Caption="Feuer einstellen",
            Key=Key.None, Hint="Laufende Feueraufträge der markierten Artillerie beenden." }];
    private static readonly OrderButton[] others =
        [ButtonFor(OrderKind.Attack),ButtonFor(OrderKind.Retreat),ButtonFor(OrderKind.Stop)];
    private static readonly OrderButton[] general = [ButtonFor(OrderKind.Stop),ButtonFor(null)];
    private OrderButton[] OpenList => expanded switch
    {
        UnitList.Infantry => infantry, UnitList.Artillery => artillery, UnitList.Other => others, UnitList.Platoon => administration, _ => []
    };
    private bool QuickOrders => view.Own.Any(p=>p.Kind.GroundTroop() && p.Commandable(view.Tick) && session.Selection.Contains(p.Id));
    private int ListStep => QuickOrders ? 121 : 209;
    internal Rect2 ListButton(UnitList list) => BarButton(124+(int)list*ListStep,ListStep-6);
    private static readonly Key[] directKeys = [Key.M,Key.D,Key.V,Key.J];
    internal Rect2 DirectButton(Key key)
    {
        float left=ListButton(UnitList.Platoon).End.X+10;
        float step=(Size.X-276-left)/directKeys.Length;
        return BarButton(left+Array.IndexOf(directKeys,key)*step,step-5);
    }

    private int Releasable => SelectedTroops().Count(p=>p.CanRelease);
    private void DrawDirectButtons()
    {
        int held=Releasable;
        foreach (var key in directKeys)
        {
            var r=DirectButton(key);
            bool enabled=key!=Key.J || held>0;
            string label=key switch
            {
                Key.M=>"Vorrücken", Key.D=>"Deckung", Key.V=>"Stellung halten",
                _=>held==0 ? "Freigeben" : $"Freigeben ({held})"
            };
            Fill(r,enabled && r.HasPoint(cursor) ? Hover : key==Key.J && enabled ? Active : Slate);
            Frame(r,key==Key.J && enabled ? Mine : Trim);
            float y=r.GetCenter().Y+4;
            Text(label,r.Position.X+8,y,12,enabled ? Ivory : Patina);
            Text(key.ToString(),r.End.X-13,y,12,enabled ? Brass : Patina,true);
        }
    }

    private void DirectOrder(Key key)
    {
        if (key==Key.J) ReleaseSelection();
        else Issue(Orders.Single(o=>o.Key==key),list:UnitList.Infantry);
    }
    private int MenuHeight => OpenList.Length*37+8+(expanded==UnitList.Platoon ? StrengthHeight : 0);
    private Rect2 MenuArea => expanded is UnitList list
        ? new(Math.Max(LeftEdge+6,ListButton(list).Position.X),BottomEdge-MenuHeight,316,MenuHeight) : default;
    internal Rect2 Entry(int index) => new(MenuArea.Position+new Vector2(4,4+index*37),new Vector2(MenuArea.Size.X-8,36));
    private Rect2 StopButton => BarButton(Size.X-276,110);
    internal Rect2 OrderRect(OrderKind? kind) => kind==null ? BarButton(Size.X-160,151)
        : kind==OrderKind.Stop && expanded==null ? StopButton
        : Entry(Array.FindIndex(OpenList,o=>o.Kind==kind));
    internal Rect2 ZoneButton(int i)
    {
        var row = OrderRect(OrderKind.Capture);
        return new(row.End.X-30-(Location.Zones.Count-i)*33,row.Position.Y+3,30,30);
    }

    private int[] Participants(UnitList? list) => view.Own.Where(p=>session.Selection.Contains(p.Id) &&
        p.Commandable(view.Tick) && (list==null || Category(p)==list || list==UnitList.Platoon && p.Kind.GroundTroop())).Select(p=>p.Id).ToArray();

    private void DrawOrders()
    {
        Fill(OrderBar,Ink);
        Fill(new(0,BottomEdge,Size.X,1),Hairline);
        if (BarrageCount>0)
            DrawBarrageStop();
        else
        {
            Text("BEFEHLE",10,BottomEdge+14,11,Brass);
            Text($"{session.Selection.Count} gewählt",10,BottomEdge+28,12,Mine);
        }
        bool compact=QuickOrders;
        foreach (var list in Enum.GetValues<UnitList>())
        {
            int count = Participants(list).Length;
            var r = ListButton(list);
            bool open = expanded==list;
            var color = count==0 ? Patina : open ? Brass : Ivory;
            Fill(r,open ? Active : r.HasPoint(cursor) && count>0 ? Hover : Slate);
            Frame(r,open ? Brass : Trim);
            var mid = r.GetCenter();
            var badge = mid-Vector2.Right*81;
            if (!compact) Picture(list switch {UnitList.Infantry=>Kind.Infantry,UnitList.Artillery=>Kind.Field,UnitList.Platoon=>Kind.Officer,_=>Kind.Biplane},
                badge,26,count==0);
            string label = list switch {UnitList.Infantry=>"Infanterie",UnitList.Artillery=>"Artillerie",UnitList.Platoon=>"Zug",_=>"Weitere"};
            Text(label,compact ? r.Position.X+6 : mid.X-58,mid.Y+4,compact ? 12 : 13,color);
            Text(count.ToString(),compact ? r.End.X-33 : mid.X+51,mid.Y+4,12,count>0 ? Mine : Patina,true);
            var arrow = new Vector2(r.End.X-(compact ? 12 : 20),mid.Y);
            var peak = arrow+Vector2.Up*(open ? -3 : 3);
            Line(arrow-Vector2.Right*5,peak,color,1.4f);
            Line(peak,arrow+Vector2.Right*5,color,1.4f);
        }
        float x = 969;
        var guns = view.Own.Where(p=>session.Selection.Contains(p.Id) && p.Kind.Artillery()).ToArray();
        if (compact) DrawDirectButtons();
        else if (guns.Length>0 && Size.X>1460)
        {
            int next = guns.Where(p=>p.Assignment is FireOrder).Select(p=>p.NextShot)
                .DefaultIfEmpty(guns.Min(p=>p.FireAt)).Min();
            int secs = Mathf.CeilToInt((next-view.Tick)/(float)Battle.TicksPerSecond);
            Text(secs>0 ? $"Nächster Schuss in {secs} s" : "Artillerie bereit",x,BottomEdge+22,12,Brass);
        }
        else if (Size.X>1460 && FocusedPlatoon() is Platoon focus)
            Text($"{focus.Number}. Zug · {focus.Status(view)}",x,BottomEdge+22,12,Muted);
        foreach (var common in general)
        {
            var r = common.Kind==null ? OrderRect(null) : StopButton;
            Fill(r,r.HasPoint(cursor) ? Hover : Slate);
            Frame(r,Trim);
            var c = r.GetCenter();
            OrderIcon(common.Kind,new(r.Position.X+20,c.Y),Brass);
            Text(common.Caption,r.Position.X+39,c.Y+4,12,Ivory);
            Text(common.Key.ToString(),r.End.X-22,c.Y+4,11,Brass);
        }
        if (expanded==null)
            return;
        Fill(MenuArea,Ink);
        Frame(MenuArea,Brass);
        if (expanded==UnitList.Platoon) DrawStrength();
        var members = Participants(expanded);
        for (int i=0;i<OpenList.Length;i++)
        {
            var order = OpenList[i];
            var r = Entry(i);
            var c = r.GetCenter();
            var kind = order.Kind;
            bool active = kind!=null && view.Own.Any(p=>members.Contains(p.Id) &&
                (p.Assignment is FireOrder fire ? fire.Mode : p.Assignment?.Kind)==kind);
            var tint = kind switch
            {
                OrderKind.Advance=>AdvanceTint, OrderKind.Patrol=>PatrolTint, OrderKind.Cover or OrderKind.Ambush=>ShelterTint,
                OrderKind.Attack or OrderKind.Assault or OrderKind.Barrage or OrderKind.FireLine=>Enemy, _=>Brass
            };
            Fill(r,r.HasPoint(cursor) ? Hover : active ? Active : Slate);
            if (order.Action==null)
                OrderIcon(kind,new(r.Position.X+20,c.Y),tint);
            else
                Arrow(new(r.Position.X+20,c.Y),1,order.Action==Management.Disband ? Enemy : Brass);
            string caption = kind==OrderKind.Capture && Location.TrenchVictory
                ? "Graben einnehmen" : order.Caption+(order.SecondLine==null ? "" : " "+order.SecondLine);
            Text(caption,r.Position.X+42,c.Y+5,14,Ivory);
            if (kind is OrderKind.Ambush or OrderKind.Barrage)
                Text(kind==OrderKind.Barrage ? "Umschalt + F" : "Umschalt + H",r.End.X-54,c.Y+5,12,tint,true);
            else if (order.Key!=Key.None)
                Text(order.Key.ToString(),r.End.X-18,c.Y+5,12,tint,true);
            if (kind!=OrderKind.Capture)
                continue;
            for (int zone=0;zone<Location.Zones.Count;zone++)
            {
                var button = ZoneButton(zone);
                Fill(button,button.HasPoint(cursor) ? Active : Ink);
                Frame(button,ZoneColor(zone));
                Text(((char)('A'+zone)).ToString(),button.GetCenter().X,c.Y+5,13,ZoneColor(zone),true);
            }
        }
    }

    private void DrawBarrageStop()
    {
        var stop = BarrageStop;
        Fill(stop,stop.HasPoint(cursor) ? new("91352b") : new("662d28"));
        Frame(stop,Enemy);
        var center = stop.GetCenter();
        Text("Artillerie",center.X,center.Y-2,11,Ivory,true);
        Text($"Stopp  ·  {BarrageCount}",center.X,center.Y+11,11,Ivory,true);
    }

    private void Issue(OrderButton order, int? zone = null, UnitList? list = null)
    {
        Choose(null);
        if (order.Action is Management action)
        {
            Manage(action);
            return;
        }
        int[] participants = Participants(list);
        if (order.Kind is OrderKind.Advance or OrderKind.Patrol or OrderKind.Barrage or OrderKind.FireLine
            or OrderKind.Assault or OrderKind.Ambush)
        {
            if (!CanPlot(order.Kind.Value,list))
                Notify(list==UnitList.Artillery ? "Einsatzbereite Artillerie wählen" :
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
            Notify(IssueOrder(participants,kind,zone));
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
        if (QuickOrders && directKeys.Contains(key.Keycode))
        {
            DirectOrder(key.Keycode);
            return true;
        }
        if (key.Keycode==bombard.Key && key.ShiftPressed)
        {
            Issue(bombard,list:UnitList.Artillery);
            return true;
        }
        if (key.Keycode==fireLine.Key)
        {
            Issue(fireLine,list:UnitList.Artillery);
            return true;
        }
        foreach (var order in Orders)
            if (order.Key == key.Keycode && (order.Kind!=OrderKind.Ambush || key.ShiftPressed))
            {
                Issue(order);
                return true;
            }
        return false;
    }

    private bool OrderClick(bool right)
    {
        if (MenuArea.HasPoint(cursor))
        {
            if (!right)
            {
                if (expanded==UnitList.Infantry)
                    for (int i=0;i<Location.Zones.Count;i++)
                        if (ZoneButton(i).HasPoint(cursor))
                        {
                            Issue(ButtonFor(OrderKind.Capture),i,expanded);
                            return true;
                        }
                for (int i=0;i<OpenList.Length;i++)
                    if (Entry(i).HasPoint(cursor))
                    {
                        Issue(OpenList[i],list:expanded);
                        return true;
                    }
            }
            expanded = null;
            return true;
        }
        if (!right && BarrageStop.HasPoint(cursor) && BarrageCount>0)
        {
            Choose(null);
            var result = session.StopBarrage();
            playtest?.Record(view.Tick,"StopBarrage",[],result);
            Notify(result);
            view = session.View;
            return true;
        }
        if (!right && TrainingPost==null)
            foreach (var list in Enum.GetValues<UnitList>())
                if (ListButton(list).HasPoint(cursor))
                {
                    bool open = expanded!=list;
                    Choose(null);
                    if (Participants(list).Length>0)
                        expanded = open ? list : null;
                    else
                        Notify("Zuerst passende Einheiten markieren");
                    return true;
                }
        if (!right && QuickOrders)
            foreach (var key in directKeys)
                if (DirectButton(key).HasPoint(cursor))
                {
                    if (key!=Key.J || Releasable>0) DirectOrder(key);
                    return true;
                }
        bool close = expanded!=null;
        expanded = null;
        if (!OrderBar.HasPoint(cursor))
            return close && OnMap(cursor);
        if (!right && OrderRect(null).HasPoint(cursor))
            Issue(ButtonFor(null));
        else if (!right && OrderRect(OrderKind.Stop).HasPoint(cursor))
            Issue(ButtonFor(OrderKind.Stop));
        return true;
    }

    private string? PanelHint()
    {
        if (CanSwitch && SideButton.HasPoint(cursor))
            return "F3   Seite wechseln   ·   H zum eigenen HQ";
        if (ShowBayonet && BayonetButton.HasPoint(cursor))
            return "Automatisch im Graben, beim Sturm und im Hinterhalt   ·   10 % Fehlschüsse";
        if (AutonomyButton.HasPoint(cursor))
            return "F2   Autonomie für die Auswahl oder als Vorgabe ändern   ·   J   Halt oder Stellung freigeben";
        if (ZoneAt(cursor) is int index)
            return $"{Letter(index)}   ·   {ZoneStatus(index)}   ·   Klick zum Zentrieren   ·   Rechtsklick zum Einnehmen";
        if (BarrageStop.HasPoint(cursor) && BarrageCount>0)
            return "Alle eigenen Feueraufträge beenden. Bereits abgefeuerte Geschosse schlagen noch ein.";
        if (expanded==UnitList.Infantry)
            for (int i=0;i<Location.Zones.Count;i++)
                if (ZoneButton(i).HasPoint(cursor))
                    return $"{Letter(i)}   ·   {ZoneStatus(i)}   ·   Ziel einnehmen";
        for (int i=0;i<OpenList.Length;i++)
            if (Entry(i).HasPoint(cursor))
                return OpenList[i].Hint;
        foreach (var list in Enum.GetValues<UnitList>())
            if (ListButton(list).HasPoint(cursor))
                return list switch
                {
                    UnitList.Infantry=>"Für alle markierten Fußtrupps, einschließlich Scharfschützen und Pionieren",
                    UnitList.Artillery=>"Rechtsklick verlegt Geschütze   ·   Shift + F Dauerfeuer   ·   I Sperrfeuer",
                    UnitList.Platoon=>"Offizier und bis zu zehn Trupps auswählen · Zug bilden, führen oder ergänzen",
                    _=>"Befehle für markierte MG-Nester und Doppeldecker"
                };
        if (QuickOrders)
            foreach (var key in directKeys)
                if (DirectButton(key).HasPoint(cursor))
                    return key==Key.J ? $"Nur Halt oder Stellung lösen   ·   {Releasable} freigebbar   ·   Laufende Aufträge bleiben bestehen" :
                        $"Nur Bodentrupps ({Participants(UnitList.Infantry).Length})   ·   {Orders.Single(o=>o.Key==key).Hint}";
        if (OrderRect(null).HasPoint(cursor)) return ButtonFor(null).Hint;
        if (expanded==null && OrderRect(OrderKind.Stop).HasPoint(cursor)) return ButtonFor(OrderKind.Stop).Hint;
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
