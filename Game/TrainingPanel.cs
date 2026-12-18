using Godot;
using Redoubt;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class Main
{
    private static readonly Kind[] Recruits = [Kind.Infantry,Kind.Sniper,Kind.Flame,Kind.Pioneer,Kind.Officer,Kind.Medic];
    private static readonly Kind[] Guns = [Kind.Light,Kind.Field,Kind.Heavy];
    private static readonly Kind[] Aircraft = [Kind.Biplane];
    private static Kind[] Products(Kind building) => building switch
    {
        Kind.Factory => Guns, Kind.Airfield => Aircraft, _ => Recruits
    };
    private static readonly int[] Quantities = [1,5,10];
    private static readonly Kind[] PlatoonRecruits = Recruits.Where(k=>k!=Kind.Officer).ToArray();
    private int firstBatch;
    private Piece? TrainingOfficer()
    {
        if (blueprint!=null || Targeting || session.Selection.Count==0) return null;
        var officer = view.Own.FirstOrDefault(p=>p.Kind==Kind.Officer && p.Ready(view.Tick) &&
            session.Selection.Contains(p.Id));
        if (officer==null) return null;
        if (officer.PlatoonNumber==null) return session.Selection.Count==1 ? officer : null;
        return Battle.SelectedPlatoon(view,session.Selection)!=null ? officer : null;
    }

    private static int BatchSize(int button, int places) =>
        button>0 && Quantities[button-1]>=places ? 0 :
        button==Quantities.Length-1 ? places : Math.Min(places,Quantities[button]);

    private void TrainFor(Piece officer, Kind kind, int count)
    {
        var error = session.Submit(new(PlayerAction.Recruit,(int)kind,count,[officer.Id]));
        RecordInput(view.Tick,$"TrainForOfficer {count} {kind}",[officer.Id],error ?? "OK",training:true);
        view = session.View;
        var group = view.Own.Single(p=>p.Id==officer.Id).PlatoonNumber;
        Notify(error ?? (duel!=null ? $"{count} × {kind.Info().Name} vorgemerkt" :
            $"{group}. Zug   ·   {count} × {kind.Info().Name} bestellt"));
    }

    private bool OfficerClick(bool right)
    {
        if (right || cursor.Y<CardDeckTop || TrainingOfficer() is not Piece officer) return false;
        if (cursor.Y<OfficerCard(0).Position.Y || MiniMap.HasPoint(cursor))
            return false;
        if (OfficerCard(PlatoonRecruits.Length).HasPoint(cursor))
        {
            OpenPlanner(officer);
            return true;
        }
        for (int i=0;i<PlatoonRecruits.Length;i++)
        for (int q=0;q<Quantities.Length;q++)
            if (OfficerButton(i,q).HasPoint(cursor))
            {
                var kind = PlatoonRecruits[i];
                int count = BatchSize(q,view.PlacesFor(FocusedPlatoon(),kind));
                if (count>0) TrainFor(officer,kind,count);
                return true;
            }
        return true;
    }

    private Piece? TrainingPost => SelectedBuilding is { Kind:not Kind.HQ } post ? post : null;

    // Both panels use the current item, even for a batch of several units.
    // Simulation ticks already refresh the HUD. No animation clock is needed.
    internal readonly record struct Production(Kind Product, int? TicksLeft)
    {
        internal float Fraction => TicksLeft is int left ?
            Math.Clamp(1f-left/(float)Product.Info().BuildTicks,0,1) : 0;
        internal string? Delay => TicksLeft switch
        {
            null => "Wartet auf Nachschub", <=0 => "Ausgang blockiert", _ => null
        };
        internal int Seconds => (Math.Max(0,TicksLeft ?? 0)+Battle.TicksPerSecond-1)/Battle.TicksPerSecond;
    }

    internal Production? Progress(Piece site)
    {
        if (!site.Ready(view.Tick)) return new(site.Kind,site.ReadyAt-view.Tick);
        return view.Training.TryGetValue(site.Id,out var line) ? new(line.Current,line.ReadyAt-view.Tick) : null;
    }

    private void ProgressBar(Vector2 start,float width,Production job)
    {
        Fill(new(start,new(width,3)),Trim);
        float filled=width*job.Fraction;
        if (filled>0) Fill(new(start,new(filled,3)),job.Delay==null ? Mine : Enemy);
    }

    private Rect2 CloseSchool => BarButton(Size.X-108,96);
    private static string RallyLabel(RallyMode mode) => mode==RallyMode.Trench ?
        "Gehe in den Graben" : "Verteile dich und verteidige die Stellung";
    internal Rect2 RallyButton(RallyMode mode) => mode==RallyMode.Trench ?
        new(Rail+106,DeckTop+3,159,22) : new(Rail+270,DeckTop+3,274,22);
    internal int BatchSlots => Math.Max(1,(int)((Size.X-634)/100));
    private Rect2 QueueArrow(bool forward) => BarButton(forward ? 494+BatchSlots*100 : 460,29);
    internal Rect2 BatchRect(int i) => BarButton(494+i*100,95);
    private Rect2 OfficerCard(int i)
    {
        float step=(Size.X-Rail-4)/(PlatoonRecruits.Length+1);
        float y=CardDeckTop+28;
        return new(Rail+i*step,y,step-5,Size.Y-5-y);
    }

    private Rect2 OfficerButton(int i,int q)
    {
        var card=OfficerCard(i);
        float w=(card.Size.X-64)/3;
        return new(card.Position.X+62+q*w,card.End.Y-21,w-4,18);
    }

    private void CloseBuilding()
    {
        SelectPiece(null);
        messageTime = 0;
    }

    private void BuildCard(Kind kind)
    {
        if (!kind.Mobile())
        {
            if (SelectedBuilding!=null)
                CloseBuilding();
            Choose(kind);
            return;
        }
        if (kind.Trained() && kind!=Kind.Officer && TrainingOfficer() is Piece officer)
        {
            TrainFor(officer,kind,1);
            return;
        }
        if (TrainingPost is Piece post && Products(post.Kind).Contains(kind))
            Recruit(post,kind,1);
        else
            Notify(kind.Artillery() ? "Zuerst eine eigene Waffenfabrik auswählen" :
                kind==Kind.Biplane ? "Zuerst einen eigenen Flugplatz auswählen" : "Zuerst eine eigene Kaserne auswählen");
    }

    private void Recruit(Piece post,Kind kind,int count)
    {
        if (post.Kind==Kind.Airfield)
        {
            if (view.Aircraft(post.Cell) is Piece plane)
            {
                if (!plane.Ready(view.Tick)) return;
                session.Select([plane.Id],false);
                messageTime = 0;
            }
            else
                PlaceBuilding(Kind.Biplane,post.Cell,false);
            return;
        }
        string? error = session.Submit(new(PlayerAction.Train,(int)kind,count,[post.Id]));
        RecordInput(view.Tick,$"Train {count} {kind}",[post.Id],error ?? "OK",training:true);
        view = session.View;
        if (error != null)
            Notify(error);
        else
        {
            if (duel==null) firstBatch = Math.Max(0,view.Training[post.Id].Batches.Length-BatchSlots);
            messageTime = 0;
        }
    }

    private void ChangeRally(Piece post,RallyMode mode)
    {
        if (post.Rally==mode)
            return;
        var error = session.Submit(new(PlayerAction.Rally,(int)mode,Units:[post.Id]));
        RecordInput(view.Tick,$"Rally {mode}",[post.Id],error ?? "OK");
        view = session.View;
        messageTime = 0;
        if (error!=null)
            Notify(error);
        hud.QueueRedraw();
    }

    private bool TrainingClick(bool right)
    {
        if (TrainingPost is not Piece post || cursor.Y<BottomEdge || MiniMap.HasPoint(cursor) ||
            BarrageStop.HasPoint(cursor) && BarrageCount>0)
            return false;
        if (CloseSchool.HasPoint(cursor))
            CloseBuilding();
        else if (!right && post.Kind==Kind.Barracks && RallyButton(RallyMode.Trench).HasPoint(cursor))
            ChangeRally(post,RallyMode.Trench);
        else if (!right && post.Kind==Kind.Barracks && RallyButton(RallyMode.Defend).HasPoint(cursor))
            ChangeRally(post,RallyMode.Defend);
        else if (!right && QueueArrow(false).HasPoint(cursor))
            firstBatch = Math.Max(0,firstBatch-1);
        else if (!right && QueueArrow(true).HasPoint(cursor))
            firstBatch++;
        else
        {
            for (int i=0;i<BatchSlots;i++)
                if (BatchRect(i).HasPoint(cursor))
                {
                    bool entire = !right && cursor.X>BatchRect(i).End.X-24;
                    if (!right && !entire && view.Training.TryGetValue(post.Id,out var orders) &&
                        firstBatch+i<orders.Batches.Length && orders.Batches[firstBatch+i].CanPlan)
                    {
                        OpenPlanner(post,firstBatch+i);
                        return true;
                    }
                    if ((right || entire) && session.Submit(new(PlayerAction.Cancel,firstBatch+i,entire ? 1 : 0,[post.Id]))==null)
                    {
                        RecordInput(view.Tick,$"CancelTraining {firstBatch+i} {entire}",[post.Id],"OK",training:true);
                        view = session.View;
                    }
                    return true;
                }
        }
        return true;
    }

    private void DrawTraining(Piece post)
    {
        var line = view.Training.GetValueOrDefault(post.Id);
        float y = BottomEdge;
        Fill(new(0,y,Size.X,Bar+Deck),Ink);
        Fill(new(0,y,Size.X,2),Brass);
        Fill(new(0,y+Bar,Size.X,2),Trim);
        bool showStop = BarrageCount>0;
        if (showStop)
            DrawBarrageStop();
        else
            Picture(post.Kind,new(24,y+Bar/2),32);
        float label = showStop ? 119 : 49;
        string name = showStop && post.Kind==Kind.Factory ? "FABRIK" : post.Name.ToUpperInvariant();
        Text(name,label,y+15,showStop ? 11 : 13,Ivory,maxWidth:199-label);
        Text($"{post.Health} / {post.Stats.Health}",label,y+29,11,Mine);
        Line(new(201,y+5),new(201,y+Bar-5),Trim);
        bool school = post.Kind==Kind.Barracks;
        var plane = post.Kind==Kind.Airfield ? view.Aircraft(post.Cell) : null;
        string title = school ? "Bereit zur Ausbildung" : post.Kind==Kind.Factory ? "Bereit zur Produktion" :
            plane==null ? "Hangar frei" : plane.Ready(view.Tick) ? plane.Flight!.Label : "Im Bau";
        Text(line==null ? title : $"WARTESCHLANGE    {line.Count}",217,y+14,11,Brass);
        if (Progress(post) is Production current)
        {
            string state = current.Delay ?? $"{current.Product.Info().Name}    ·    {current.Seconds} s";
            Text(state,217,y+27,12,current.Delay==null ? Ivory : Enemy);
            ProgressBar(new(217,y+Bar-5),221,current);
        }
        else
            Text(school ? "Trupp und Anzahl wählen" : post.Kind==Kind.Factory ?
                "Geschütz und Anzahl wählen" : plane==null ? "Ein Platz verfügbar" : "Ein Platz belegt",217,y+28,12,Muted);
        string hint = view.DefaultAutonomy switch
        {
            < Autonomy.Support => "Automatische Verteilung ab Stufe 3    ·    F2",
            Autonomy.Independent => "Stufe 4    ·    Freie Trupps können andere Ziele wählen.",
            _ => "Pioniere, Offiziere und Sanitäter warten hier."
        };
        void OptionButton(RallyMode mode)
        {
            var rect = RallyButton(mode);
            bool selected = post.Rally==mode;
            bool over = rect.HasPoint(cursor);
            Fill(rect,over ? Hover : selected ? Active : Slate);
            Frame(rect,selected ? Mine : Trim,selected ? 2 : 1);
            var mark = new Vector2(rect.Position.X+14,rect.GetCenter().Y);
            canvas.DrawCircle(mark,6,selected ? Mine : Muted,false,1.3f,true);
            if (selected)
                canvas.DrawCircle(mark,3,Mine);
            Text(RallyLabel(mode),rect.Position.X+25,mark.Y+4,12,selected ? Mine : Ivory);
            if (over && view.DefaultAutonomy==Autonomy.Support)
                hint = mode==RallyMode.Defend ? "Neue Trupps sichern die Umgebung dieser Kaserne." :
                    "Neue Trupps besetzen freie Plätze in den eigenen Gräben.";
        }
        if (school)
        {
            Text("AUSRÜCKEN",Rail+2,DeckTop+18,11,Brass);
            Frame(new Rect2(Rail+79,DeckTop+5,20,18),Hairline);
            Text("G",Rail+89,DeckTop+18,11,Ivory,true);
            OptionButton(RallyMode.Trench);
            OptionButton(RallyMode.Defend);
        }
        else
            hint = post.Kind==Kind.Factory ? "Automatische Aufstellung hinter dem Graben   ·   Rechtsklick verlegt ein Geschütz" :
                "Jeder Flugplatz hat einen festen Stellplatz. Der Doppeldecker kehrt nach dem Einsatz hierher zurück.";
        if (line != null)
        {
            firstBatch = Math.Clamp(firstBatch,0,Math.Max(0,line.Batches.Length-BatchSlots));
            if (line.Batches.Length>BatchSlots)
            {
                Arrow(QueueArrow(false).GetCenter(),-1,firstBatch>0 ? Brass : Patina);
                Arrow(QueueArrow(true).GetCenter(),1,firstBatch+BatchSlots<line.Batches.Length ? Brass : Patina);
            }
            for (int i=0; i<BatchSlots && i+firstBatch<line.Batches.Length;i++)
            {
                var job = line.Batches[i+firstBatch];
                var rect = BatchRect(i);
                bool first = i+firstBatch==0;
                bool over = rect.HasPoint(cursor);
                Fill(rect,over ? Hover : first ? Active : Slate);
                Frame(rect,first ? Mine : Trim);
                var c = rect.GetCenter();
                Picture(job.Kind,c-Vector2.Right*28,26);
                if (job.PlatoonNumber is int n && view.Platoons.Any(g=>g.Number==n))
                {
                    Text($"Zug {n}",c.X+5,c.Y-2,11,Mine,true);
                    Text($"×{job.Count}",c.X+5,c.Y+11,11,Ivory,true);
                }
                else if (job.CanPlan)
                {
                    Text(job.Plan==null ? "Planen" : "Ändern",c.X+4,c.Y-2,11,Mine,true);
                    Text($"×{job.Count}",c.X+5,c.Y+11,11,Ivory,true);
                }
                else Text($"×{job.Count}",c.X+6,c.Y+4,13,Ivory,true);
                Text("×",rect.End.X-12,c.Y+5,15,over && cursor.X>rect.End.X-24 ? Enemy : Muted,true);
                if (over)
                    hint = job.CanPlan ? "Klick   ·   Zugvorlage für den nächsten Offizier wählen oder ändern" :
                        $"{job.Count} × {Ordnance.Name(job.Kind,post.Side)}   ·   {job.Kind.Info().Hint}";
            }
        }
        var close = CloseSchool;
        Fill(close,close.HasPoint(cursor) ? Hover : Slate);
        Frame(close,Hairline);
        Text("Zurück  Esc",close.GetCenter().X,close.GetCenter().Y+4,12,Ivory,true);
        if (line!=null)
            Text(CancelHint,school ? RallyButton(RallyMode.Defend).End.X+22 : Rail+2,DeckTop+19,13,Brass);
        if (post.Kind==Kind.Airfield)
        {
            string status=plane==null ? "0   ·   Doppeldecker bauen" : plane.Ready(view.Tick) ? "0   ·   Flugzeug auswählen" :
                $"Fertig in {Mathf.CeilToInt((plane.ReadyAt-view.Tick)/(float)Battle.TicksPerSecond)} s   ·   Ersatz erst nach Verlust";
            Text(status,Rail+2,DeckTop+19,13,Brass);
        }
        if (RecruitHint(post) is string product) hint=product;
        if (InSidebar(cursor) && PanelHint() is string panel) hint=panel;
        if (showStop && BarrageStop.HasPoint(cursor))
            hint = "Alle eigenen Feueraufträge der Artillerie beenden";
        if (AmmunitionArea.HasPoint(cursor))
            hint = AmmunitionHint;
        DeckText = PlannerOpen ? "Beim Ausbildungsende prüft der Offizier, welche Infanterie frei, in Sicht und erreichbar ist." :
            messageTime>0 ? message : hint;
        Text(DeckText,Rail+2,DeckTop+56,14,Ivory,maxWidth:Size.X-Rail-14);
    }

    private const string CancelHint = "Rechtsklick −1     ·     × Auftrag löschen     ·     Nachschub bei Produktionsbeginn";

    private string? RecruitHint(Piece post)
    {
        if (BuildingMenu is not BuildMenuLayout menu) return null;
        if (post.Kind==Kind.Barracks && menu.Plan.HasPoint(cursor))
            return "Einen Offizier mit Zugvorlage ausbilden oder freie Infanterie übernehmen.";
        int row=menu.RowAt(cursor);
        if (row<0) return null;
        var kind=Products(post.Kind)[row];
        var stats=Location.Info(kind);
        if (kind==Kind.Biplane && view.Aircraft(post.Cell)!=null) return stats.Hint;
        int count=menu.QuantityAt(row,cursor);
        string destination=kind.Artillery() || kind==Kind.Biplane ? stats.Hint : view.DefaultAutonomy switch
        {
            < Autonomy.Support => "Wartet bei der Kaserne.",
            _ when kind.SupportRole() => stats.Description,
            Autonomy.Independent when Location.TrenchVictory => "Wählt selbstständig einen Graben.",
            Autonomy.Independent when Practice => "Sichert selbstständig A oder B.",
            Autonomy.Independent => "Sichert Ziele und das eigene HQ.",
            _ when kind == Kind.Pioneer => "Wartet mit Abstand zur Kaserne.",
            _ when kind == Kind.Flame => post.Rally==RallyMode.Defend ?
                "Vor Ort. 80 % Explosionsrisiko bei Verlust." :
                "Im Graben. 80 % Explosionsrisiko bei Verlust.",
            _ when post.Rally==RallyMode.Defend => "Verteidigt die Kaserne vor Ort.",
            _ => "Besetzt freie Plätze im eigenen Graben."
        };
        string title=kind.Artillery() ? $"{Ordnance.Role(kind)} · {Ordnance.Name(kind,post.Side)}" : stats.Name;
        if (count==0) return $"{title}   ·   {destination}";
        string cost=view.UnlimitedSupply ? "Kostenlos" : $"{count*stats.Cost} Nachschub";
        return $"{count} × {title}   ·   {cost}   ·   {count*stats.Seconds} s Bauzeit   ·   {destination}";
    }

    private string DrawPlatoonRecruits(Piece post,string hint)
    {
        var types=PlatoonRecruits;
        var group=FocusedPlatoon();
        var box = OfficerCard(types.Length);
        Fill(box,box.HasPoint(cursor) ? Hover : Active);
        Frame(box,box.HasPoint(cursor) ? Mine : Brass);
        float x = box.GetCenter().X, y = box.Position.Y;
        int present = group==null ? 0 : view.Members(group.Number).Count(p=>p.Kind!=Kind.Officer);
        int queued = group==null ? 0 : types.Sum(k=>view.Pending(group.Number,k));
        Text(group==null ? "Zug planen   ›" : $"{group.Number}. Zug auffüllen   ›",x,y+13,12,Brass,true);
        Text($"{present} im Zug  ·  {queued} bestellt",x,y+27,12,Ivory,true);
        bool ready = view.Own.Any(p=>p.Kind==Kind.Barracks && p.Ready(view.Tick));
        bool full = group==null && !view.CanFormPlatoon;
        Text(full ? "Zehn Züge erreicht" : ready ? $"{group?.Strength.Length ?? 0} / {Platoon.Limit} Plätze belegt" :
            "N   Kaserne bauen",x,y+41,12,ready && !full ? Mine : Enemy,true);
        for (int i=0; i<types.Length; i++)
        {
            var card = OfficerCard(i);
            var kind = types[i];
            int places = view.PlacesFor(group,kind);
            var stats = Location.Info(kind);
            var pos = card.Position;
            Fill(card,Slate);
            Frame(card,Trim);
            Picture(kind,new(pos.X+31,card.GetCenter().Y),42);
            Text(stats.Name,pos.X+62,pos.Y+12,13,Ivory);
            string cost = view.UnlimitedSupply ? "Kostenlos" : $"{stats.Cost} Nachschub";
            Text($"{cost}  ·  {stats.Seconds} s",pos.X+62,pos.Y+23,11,Muted);
            for (int j=0;j<Quantities.Length;j++)
            {
                var r = OfficerButton(i,j);
                int count = BatchSize(j,places);
                if (count==0)
                {
                    if (j==0 && group!=null)
                    {
                        int members = view.Members(group.Number).Count(p=>p.Kind==kind);
                        int pending = view.Pending(group.Number,kind);
                        Text($"{members} im Zug  ·  {pending} bestellt",pos.X+62,r.GetCenter().Y+4,11,Muted);
                    }
                    break;
                }
                DrawQuantity(r,count);
                if (r.HasPoint(cursor))
                    hint = $"{count} × {stats.Name}   ·   Für {post.Name} ausbilden und automatisch unterstellen.";
            }
        }
        return box.HasPoint(cursor) ? "Zugvorlage wählen, speichern oder freie Infanterie übernehmen." : hint;
    }
}
