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
        Kind.Factory => Guns, Kind.Airfield => Aircraft,
        Kind.Officer => PlatoonRecruits, _ => Recruits
    };
    private static readonly int[] Quantities = [1,5,10];
    private static readonly Kind[] PlatoonRecruits = Recruits.Where(k=>k!=Kind.Officer).ToArray();
    private int firstBatch;
    private int? constructionOfficer;
    internal Rect2 SwitchDeck => DeckButton(StanceButton(0).Position.X-129,123);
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
        var error = session.Match.TrainForOfficer(Player,officer.Id,kind,count);
        RecordInput(view.Tick,$"TrainForOfficer {count} {kind}",[officer.Id],error ?? "OK",training:true);
        view = session.View;
        var group = view.Own.Single(p=>p.Id==officer.Id).PlatoonNumber;
        Notify(error ?? $"{group}. Zug   ·   {count} × {kind.Info().Name} bestellt");
    }

    private bool OfficerClick(bool right)
    {
        if (right || cursor.Y<CardDeckTop || TrainingOfficer() is not Piece officer) return false;
        if (SwitchDeck.HasPoint(cursor))
        {
            constructionOfficer = constructionOfficer==officer.Id ? null : officer.Id;
            messageTime = 0;
            return true;
        }
        if (constructionOfficer==officer.Id || cursor.Y<RecruitCard(0).Position.Y || MiniMap.HasPoint(cursor))
            return false;
        for (int i=0;i<PlatoonRecruits.Length;i++)
        for (int q=0;q<Quantities.Length;q++)
            if (RecruitButton(i,q).HasPoint(cursor))
            {
                var kind = PlatoonRecruits[i];
                int count = BatchSize(q,view.PlacesFor(FocusedPlatoon(),kind));
                if (count>0) TrainFor(officer,kind,count);
                return true;
            }
        return true;
    }

    private Piece? TrainingPost => blueprint == null && session.Selection.Count == 1 ?
        view.Own.FirstOrDefault(p=>p.Kind is Kind.Barracks or Kind.Factory or Kind.Airfield &&
            p.Ready(view.Tick) && session.Selection.Contains(p.Id)) : null;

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
    private Rect2 RecruitCard(int i)
    {
        int columns = TrainingPost?.Kind is Kind.Factory or Kind.Airfield ? 3 : Recruits.Length;
        return DeckCard(i,columns,school:TrainingPost!=null);
    }
    internal Rect2 RecruitButton(int i,int q)
    {
        var card = RecruitCard(i);
        float w = (card.Size.X-64)/3;
        bool direct=TrainingPost==null;
        return new Rect2(card.Position.X+62+q*w,card.End.Y-(direct ? 21 : 26),w-4,direct ? 18 : 22);
    }

    private void CloseTraining()
    {
        session.Select([],false);
        messageTime = 0;
    }

    private void BuildCard(Kind kind)
    {
        if (!kind.Mobile())
        {
            if (TrainingPost!=null)
                CloseTraining();
            Choose(kind);
            return;
        }
        if (kind.Trained() && kind!=Kind.Officer && TrainingOfficer() is Piece officer && constructionOfficer!=officer.Id)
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
            if (view.Aircraft(post.Cell) is Piece plane && plane.Ready(view.Tick))
            {
                session.Select([plane.Id],false);
                messageTime = 0;
            }
            else
                PlaceBuilding(Kind.Biplane,post.Cell,false);
            return;
        }
        string? error = session.Match.Train(Player,post.Id,kind,count);
        RecordInput(view.Tick,$"Train {count} {kind}",[post.Id],error ?? "OK",training:true);
        view = session.View;
        if (error != null)
            Notify(error);
        else
        {
            firstBatch = Math.Max(0,view.Training[post.Id].Batches.Length-BatchSlots);
            messageTime = 0;
        }
    }

    private void ChangeRally(Piece post,RallyMode mode)
    {
        if (post.Rally==mode)
            return;
        var error = session.Match.SetRally(Player,post.Id,mode);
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
            CloseTraining();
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
                    if ((right || entire) && session.Match.CancelTraining(Player,post.Id,firstBatch+i,entire))
                    {
                        RecordInput(view.Tick,$"CancelTraining {firstBatch+i} {entire}",[post.Id],"OK",training:true);
                        view = session.View;
                    }
                    return true;
                }
            var types = Products(post.Kind);
            if (!right)
                for (int i=0;i<types.Length;i++)
                for (int q=0;q<(post.Kind==Kind.Airfield ? 1 : Quantities.Length);q++)
                    if (RecruitButton(i,q).HasPoint(cursor))
                    {
                        Recruit(post,types[i],Quantities[q]);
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
            _ when line!=null => "Rechtsklick −1     ·     × Auftrag löschen",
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
                else Text($"×{job.Count}",c.X+6,c.Y+4,13,Ivory,true);
                Text("×",rect.End.X-12,c.Y+5,15,over && cursor.X>rect.End.X-24 ? Enemy : Muted,true);
                if (over)
                    hint = $"{job.Count} × {job.Kind.Info().Name}     ·     Rechtsklick −1     ·     × Auftrag löschen";
            }
        }
        var close = CloseSchool;
        Fill(close,close.HasPoint(cursor) ? Hover : Slate);
        Frame(close,Hairline);
        Text("Zurück  Esc",close.GetCenter().X,close.GetCenter().Y+4,12,Ivory,true);
        hint = DrawRecruits(post,hint);
        if (InSidebar(cursor) && PanelHint() is string panel) hint=panel;
        if (showStop && BarrageStop.HasPoint(cursor))
            hint = "Alle eigenen Feueraufträge der Artillerie beenden";
        if (AmmunitionArea.HasPoint(cursor))
            hint = AmmunitionHint;
        float start = school ? RallyButton(RallyMode.Defend).End.X+12 : Rail+2;
        Text(messageTime>0 ? message : hint,start,DeckTop+18,12,Ivory,maxWidth:Size.X-start-12);
    }

    private string DrawRecruits(Piece post,string hint)
    {
        bool direct = post.Kind==Kind.Officer;
        var types = Products(post.Kind);
        if (post.Kind==Kind.Airfield)
        {
            var field = RecruitCard(1);
            var plane = view.Aircraft(post.Cell);
            string state = plane==null ? "Doppeldecker bauen" : plane.Ready(view.Tick) ?
                plane.Flight!.Label : $"Fertig in {Mathf.CeilToInt((plane.ReadyAt-view.Tick)/(float)Battle.TicksPerSecond)} s";
            Text(state,field.Position.X+14,field.Position.Y+23,15,Brass);
            Text(plane==null ? "0   ·   Produktion starten" : plane.Ready(view.Tick) ? "0   ·   Flugzeug auswählen" :
                "Ein Ersatz ist erst nach Verlust möglich.",field.Position.X+14,field.Position.Y+46,12,Ivory);
        }
        var group = direct ? FocusedPlatoon() : null;
        if (direct)
        {
            var box = RecruitCard(types.Length);
            Fill(box,Active);
            Frame(box,Brass);
            float x = box.GetCenter().X, y = box.Position.Y;
            int present = group==null ? 0 : view.Members(group.Number).Count(p=>p.Kind!=Kind.Officer);
            int queued = group==null ? 0 : types.Sum(k=>view.Pending(group.Number,k));
            Text(group==null ? "NEUER ZUG" : $"{group.Number}. ZUG",x,y+13,12,Brass,true);
            Text($"{present} im Zug  ·  {queued} bestellt",x,y+27,12,Ivory,true);
            bool ready = view.Own.Any(p=>p.Kind==Kind.Barracks && p.Ready(view.Tick));
            bool full = group==null && view.Platoons.Length==Platoon.PerSide;
            Text(full ? "Zehn Züge erreicht" : ready ? $"{group?.Strength.Length ?? 0} / {Platoon.Limit} Plätze belegt" :
                "N   Kaserne bauen",x,y+41,12,ready && !full ? Mine : Enemy,true);
        }
        for (int i=0; i<types.Length; i++)
        {
            var card = RecruitCard(i);
            var kind = types[i];
            int places = direct ? view.PlacesFor(group,kind) : Quantities[^1];
            var stats = Location.Info(kind);
            var pos = card.Position;
            Fill(card,Slate);
            Frame(card,Trim);
            Picture(kind,new(pos.X+31,card.GetCenter().Y),direct ? 42 : 54);
            Text(stats.Name,pos.X+62,pos.Y+(direct ? 12 : 15),13,Ivory);
            string cost = view.UnlimitedSupply ? "Kostenlos" : $"{stats.Cost} Nachschub";
            string ammunition = kind.Artillery() && !view.UnlimitedSupply ? $"  ·  {stats.AmmunitionCost} Munition pro Schuss" : "";
            Text($"{cost}  ·  {stats.Seconds} s{ammunition}",pos.X+62,pos.Y+(direct ? 23 : 29),11,Muted);
            if (kind==Kind.Biplane && view.Aircraft(post.Cell) is Piece aircraft)
            {
                var pick = RecruitButton(i,0);
                if (aircraft.Ready(view.Tick))
                {
                    Fill(pick,pick.HasPoint(cursor) ? Hover : Active);
                    Frame(pick,Mine);
                    Text("Wählen",pick.GetCenter().X,pick.GetCenter().Y+4,12,Mine,true);
                }
                else Text("Im Bau",pick.GetCenter().X,pick.GetCenter().Y+4,12,Muted,true);
                continue;
            }
            for (int j=0;j<(kind==Kind.Biplane ? 1 : Quantities.Length);j++)
            {
                var r = RecruitButton(i,j);
                int count = BatchSize(j,places);
                if (count==0)
                {
                    if (j==0 && group!=null)
                    {
                        int present = view.Members(group.Number).Count(p=>p.Kind==kind);
                        int queued = view.Pending(group.Number,kind);
                        Text($"{present} im Zug  ·  {queued} bestellt",pos.X+62,r.GetCenter().Y+4,11,Muted);
                    }
                    break;
                }
                bool over = r.HasPoint(cursor);
                Fill(r,over ? Brass : new("304645"));
                Frame(r,over ? Brass : new("52706b"));
                Text($"+{count}",r.GetCenter().X,r.GetCenter().Y+4,13,over ? Ink : Ivory,true);
                if (over)
                {
                    string destination = direct ? $"Für {post.Name} ausbilden und automatisch unterstellen." :
                        kind.Artillery() || kind==Kind.Biplane ? stats.Hint : view.DefaultAutonomy switch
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
                    hint = $"{count} × {stats.Name}   ·   {destination}";
                }
            }
        }
        return hint;
    }
}
