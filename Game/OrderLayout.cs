using Godot;
using Redoubt;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class Main
{
    private static readonly OrderMenu[] OrderMenus=Enum.GetValues<OrderMenu>();
    private static Color SectionColor(OrderMenu id) => id switch
    {
        OrderMenu.General=>Mine, OrderMenu.Skills=>ShelterTint, _=>Brass
    };
    private static string SectionTitle(OrderMenu id) => id switch
    {
        OrderMenu.General=>"ALLGEMEIN", OrderMenu.Skills=>"SPEZIALFÄHIGKEITEN", _=>"OFFIZIER"
    };
    private static string MenuLabel(OrderSection section) => section.Id switch
    {
        OrderMenu.General=>"Mehr", OrderMenu.Skills=>"Weitere",
        _=>section.Buttons.Length==0 ? "Zug verwalten" : "Zug"
    };

    // Drawing, tooltips and input share the same rectangles, including after F11.
    private sealed record SectionLayout(Rect2 Header, Rect2[] Buttons, Rect2 Menu);
    private OrderContext? layoutContext;
    private Vector2 layoutSize;
    private SectionLayout[] orderLayout=[];
    private SectionLayout[] OrderLayout
    {
        get
        {
            var current=Commands;
            if (!ReferenceEquals(layoutContext,current) || layoutSize!=Size)
            {
                layoutContext=current;
                layoutSize=Size;
                orderLayout=ArrangeOrders(current);
            }
            return orderLayout;
        }
    }

    private SectionLayout[] ArrangeOrders(OrderContext current)
    {
        const float gap=4, divide=16;
        var sections=current.Sections;
        var layout=new SectionLayout[sections.Length];
        var widths=new float[sections.Length][];
        int items=0;
        float spare=Size.X-Rail-8+divide;
        if (!current.HasGround && current.Units.Any(p=>p.Kind.Artillery())) spare-=275;
        foreach (var section in sections)
        {
            int n=section.Buttons.Length+(section.Entries.Length>0 ? 1 : 0);
            var row=widths[(int)section.Id]=new float[n];
            if (n==0) continue;
            for (int i=0;i<section.Buttons.Length;i++)
            {
                var order=section.Buttons[i];
                string label=order==blade ? "Bajonett Auto" : Caption(order);
                float labelWidth=interfaceFont.GetStringSize(label,fontSize:11).X;
                if (order==blade)
                {
                    int count=Recipients(order);
                    labelWidth=Math.Max(labelWidth,interfaceFont.GetStringSize($"Bajonett {count}/{count}",fontSize:11).X);
                }
                row[i]=Math.Max(58,labelWidth+KeySpace(order)+8);
            }
            if (section.Entries.Length>0)
                row[^1]=interfaceFont.GetStringSize(MenuLabel(section),fontSize:12).X+32;
            float minimum=section.Id==OrderMenu.Skills ? 158 : 134;
            if (n==1) row[0]=Math.Max(row[0],minimum);
            items+=n;
            spare-=divide+row.Sum()+gap*(n-1);
        }
        // Labels and keys take priority over counts. Reserve for the largest
        // possible count so a change of orders cannot shift the next click.
        foreach (var section in sections)
        for (int i=0;i<section.Buttons.Length;i++)
        {
            var order=section.Buttons[i];
            int count=order==release ? current.Units.Count(p=>p.Kind.GroundTroop()) :
                order==cease ? current.Units.Count(p=>p.Kind.Artillery()) : Recipients(order);
            float badge=BadgeWidth(order,count);
            if (badge>spare) continue;
            widths[(int)section.Id][i]+=badge;
            spare-=badge;
        }
        float extra=items==0 ? 0 : Math.Min(50,spare/items);
        float x=Rail;
        foreach (var section in sections)
        {
            int index=(int)section.Id;
            float start=x;
            var buttons=new Rect2[section.Buttons.Length];
            Rect2 menu=default;
            for (int i=0;i<widths[index].Length;i++)
            {
                float width=widths[index][i]+extra;
                var r=new Rect2(Mathf.Round(x),BottomEdge+19,Mathf.Round(x+width)-Mathf.Round(x),30);
                if (i<buttons.Length) buttons[i]=r;
                else menu=r;
                x+=width+gap;
            }
            var title=new Rect2(Mathf.Round(start),BottomEdge,Math.Max(0,Mathf.Round(x-gap)-Mathf.Round(start)),18);
            layout[index]=new(title,buttons,menu);
            if (title.HasArea()) x+=divide-gap;
        }
        return layout;
    }

    internal Rect2 ListButton(OrderMenu list) => OrderLayout[(int)list].Menu;
    internal Rect2 DirectButton(Key key) => BarOrders().Single(b=>b.Order.Key==key).Rect;
    private Rect2 CenterButton => BarButton(118,50);
    private IEnumerable<(Rect2 Rect,OrderButton Order)> BarOrders()
    {
        if (session.Selection.Count>0) yield return (CenterButton,ButtonFor(null));
        var layout=OrderLayout;
        foreach (var section in Commands.Sections)
        {
            var rects=layout[(int)section.Id].Buttons;
            for (int i=0;i<rects.Length;i++) yield return (rects[i],section.Buttons[i]);
        }
    }

    private void DrawOrderSections()
    {
        if (BarrageCount>0) DrawBarrageStop();
        else
        {
            Text("AUSWAHL",10,BottomEdge+15,11,Brass);
            Text($"{session.Selection.Count} gewählt",10,BottomEdge+31,13,Ivory);
        }
        var current=Commands;
        if (session.Selection.Count>0)
        {
            var r=CenterButton;
            Fill(r,r.HasPoint(cursor) ? Hover : Slate);
            Frame(r,Trim);
            OrderIcon(null,r.GetCenter()-Vector2.Right*8,Ivory);
            Text("C",r.End.X-9,r.GetCenter().Y+4,12,Brass,true);
        }
        if (current.Units.Length==0)
        {
            string hint=session.Selection.Count==0 ? "Trupps auf der Karte oder links eine Gruppe oder einen Zug wählen" :
                SelectedBuilding is {Kind:Kind.HQ} ? BuildingMenu==null ? "HQ   ·   Zum Bauen das HQ erneut auswählen" :
                    "HQ   ·   Baukarte wählen und auf der Karte platzieren" :
                "Keine taktischen Befehle für diese Auswahl";
            Text(hint,Rail+4,BottomEdge+31,14,Muted);
            return;
        }

        float end=Rail;
        var layout=OrderLayout;
        foreach (var section in current.Sections)
        {
            var row=layout[(int)section.Id];
            var header=row.Header;
            if (!header.HasArea()) continue;
            var color=SectionColor(section.Id);
            float x=header.Position.X;
            end=header.End.X;
            string title=SectionTitle(section.Id);
            if (section.Id==OrderMenu.Platoon && current.Platoon is { } p)
            {
                title+=$"   ·   {p.Group.Number}. Zug";
                if (p.Direct)
                {
                    string detail=title+(p.Officer.HasHouseOrder ? "   ·   Im Gebäude" :
                        $"   ·   {p.Following} von {p.Total}   ·   {p.Group.TacticLabel}");
                    if (interfaceFont.GetStringSize(detail,fontSize:12).X<=header.Size.X-10) title=detail;
                }
            }
            Fill(new(x,BottomEdge+5,3,10),color);
            Text(title,x+9,BottomEdge+14,12,color,maxWidth:header.Size.X-10);
            float edge=x+interfaceFont.GetStringSize(title,fontSize:12).X+18;
            if (edge+8<end) Line(new(edge,BottomEdge+10),new(end,BottomEdge+10),color with { A=.35f });
            for (int i=0;i<row.Buttons.Length;i++) DrawCommand(row.Buttons[i],section.Buttons[i],false);
            if (!row.Menu.HasArea()) continue;
            var r=row.Menu;
            bool open=expanded==section.Id;
            Fill(r,open ? Active : r.HasPoint(cursor) ? Hover : Slate);
            Frame(r,open ? color : Trim);
            Text(MenuLabel(section),r.GetCenter().X-9,r.GetCenter().Y+4,12,color,true);
            var arrow=new Vector2(r.End.X-14,r.GetCenter().Y);
            var peak=arrow+Vector2.Up*(open ? -3 : 3);
            Line(arrow-Vector2.Right*5,peak,color,1.5f);
            Line(peak,arrow+Vector2.Right*5,color,1.5f);
        }
        if (!current.HasGround && SelectedGuns() is { Length:>0 } guns)
        {
            string reserve=GunReserve(guns);
            ArtilleryStatus=reserve;
            bool firing=guns.Any(p=>p.Assignment is FireOrder);
            int? next=guns.Where(p=>(!firing || p.Assignment is FireOrder) && view.HasAmmunition(p))
                .Min(p=>(int?)p.NextShot);
            if (next is int at)
            {
                int secs=Mathf.CeilToInt((at-view.Tick)/(float)Battle.TicksPerSecond);
                string status=secs>0 ? $"Nächster Schuss in {secs} s" : "Artillerie bereit";
                ArtilleryStatus=status+"   ·   "+reserve;
                Text(status,end+14,BottomEdge+19,12,Brass,maxWidth:Size.X-end-18);
            }
            Text(reserve,end+14,BottomEdge+37,12,next==null ? Enemy : Brass,maxWidth:Size.X-end-18);
        }
    }
}
