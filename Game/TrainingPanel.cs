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
    internal Rect2 SwitchDeck => new(Size.X-454,Size.Y-Deck+6,137,26);
    private Piece? TrainingOfficer()
    {
        if (blueprint!=null || plotting!=null || session.Selection.Count==0) return null;
        var officer = view.Own.FirstOrDefault(p=>p.Kind==Kind.Officer && p.Ready(view.Tick) &&
            session.Selection.Contains(p.Id));
        if (officer==null) return null;
        if (officer.PlatoonNumber==null) return session.Selection.Count==1 ? officer : null;
        return Battle.SelectedPlatoon(view,session.Selection)!=null ? officer : null;
    }

    private static int BatchSize(int button, int places) =>
        button>0 && Quantities[button-1]>=places ? 0 : Math.Min(places,Quantities[button]);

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
        if (right || cursor.Y<Size.Y-Deck || TrainingOfficer() is not Piece officer) return false;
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
    private Rect2 CloseSchool => new(Size.X-108,BottomEdge+5,96,34);
    private static string RallyLabel(RallyMode mode) => mode==RallyMode.Trench ?
        "Gehe in den Graben" : "Verteile dich und verteidige die Stellung";
    internal Rect2 RallyButton(RallyMode mode) => mode==RallyMode.Trench ?
        new(341,BottomEdge+Bar+4,178,26) : new(525,BottomEdge+Bar+4,317,26);
    private int BatchSlots => Math.Max(1,(int)((Size.X-634)/100));
    private Rect2 QueueArrow(bool forward) => new(forward ? 494+BatchSlots*100 : 460,BottomEdge+4,29,36);
    internal Rect2 BatchRect(int i) => new(494+i*100,BottomEdge+4,95,36);
    private Rect2 RecruitCard(int i)
    {
        int columns = TrainingPost?.Kind is Kind.Factory or Kind.Airfield ? 3 : Recruits.Length;
        float step = (Size.X-223)/columns;
        return new Rect2(216+i*step,Size.Y-91,step-7,85);
    }
    internal Rect2 RecruitButton(int i,int q)
    {
        var card = RecruitCard(i);
        float w = (card.Size.X-14)/3;
        return new Rect2(card.Position.X+9+q*w,card.End.Y-33,w-5,28);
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
            PanelIcon(post.Kind,new Vector2(36,y+22),.78f,Brass);
        float label = showStop ? 119 : 68;
        string name = showStop && post.Kind==Kind.Factory ? "FABRIK" : post.Name.ToUpperInvariant();
        Text(name,label,y+19,showStop ? 13 : 15,Ivory,maxWidth:199-label);
        Text($"{post.Health} / {post.Stats.Health}",label,y+36,12,Mine);
        Line(new(201,y+6),new(201,y+38),Trim);
        bool school = post.Kind==Kind.Barracks;
        var plane = post.Kind==Kind.Airfield ? view.Aircraft(post.Cell) : null;
        string title = school ? "Bereit zur Ausbildung" : post.Kind==Kind.Factory ? "Bereit zur Produktion" :
            plane==null ? "Hangar frei" : plane.Ready(view.Tick) ? plane.Flight!.Label : "Im Bau";
        Text(line==null ? title : $"WARTESCHLANGE    {line.Count}",217,y+16,13,Brass);
        if (line!=null)
        {
            var stats = line.Current.Info();
            int left = (line.ReadyAt ?? view.Tick)-view.Tick;
            int seconds = (left+Battle.TicksPerSecond-1)/Battle.TicksPerSecond;
            string state = line.ReadyAt==null ? "Wartet auf Nachschub" :
                left<=0 ? "Ausgang blockiert" : $"{stats.Name}    ·    {seconds} s";
            Text(state,217,y+32,13,line.ReadyAt==null || left<=0 ? Enemy : Ivory);
            Fill(new(217,y+37,221,3),Trim);
            if (line.ReadyAt!=null)
                Fill(new(217,y+37,221*(1f-Math.Max(0,left)/(float)stats.BuildTicks),4),Mine);
        }
        else
            Text(school ? "Trupp und Anzahl wählen" : post.Kind==Kind.Factory ?
                "Geschütz und Anzahl wählen" : plane==null ? "Ein Platz verfügbar" : "Ein Platz belegt",217,y+33,13,Muted);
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
            hud.DrawCircle(mark,6,selected ? Mine : Muted,false,1.3f,true);
            if (selected)
                hud.DrawCircle(mark,3,Mine);
            Text(RallyLabel(mode),rect.Position.X+28,mark.Y+5,14,selected ? Mine : Ivory);
            if (over && view.DefaultAutonomy==Autonomy.Support)
                hint = mode==RallyMode.Defend ? "Neue Trupps sichern die Umgebung dieser Kaserne." :
                    "Neue Trupps besetzen freie Plätze in den eigenen Gräben.";
        }
        if (school)
        {
            Text("AUSRÜCKEN",217,y+Bar+22,13,Brass);
            Frame(new Rect2(307,y+Bar+7,23,20),Hairline);
            Text("G",318,y+Bar+22,13,Ivory,true);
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
                PanelIcon(job.Kind,c-Vector2.Right*28,.69f,first ? Mine : Brass);
                if (job.PlatoonNumber is int n && view.Platoons.Any(g=>g.Number==n))
                {
                    Text($"Zug {n}",c.X+5,c.Y-2,11,Mine,true);
                    Text($"×{job.Count}",c.X+5,c.Y+13,13,Ivory,true);
                }
                else Text($"×{job.Count}",c.X+6,c.Y+6,15,Ivory,true);
                Text("×",rect.End.X-12,c.Y+6,18,over && cursor.X>rect.End.X-24 ? Enemy : Muted,true);
                if (over)
                    hint = $"{job.Count} × {job.Kind.Info().Name}     ·     Rechtsklick −1     ·     × Auftrag löschen";
            }
        }
        var close = CloseSchool;
        Fill(close,close.HasPoint(cursor) ? Hover : Slate);
        Frame(close,Hairline);
        Text("Zurück  Esc",close.GetCenter().X,y+27,14,Ivory,true);
        DrawMiniMap();
        hint = DrawRecruits(post,hint);
        if (showStop && BarrageStop.HasPoint(cursor))
            hint = "Alle eigenen Feueraufträge der Artillerie beenden";
        float start = school ? 858 : 217;
        Text(messageTime>0 ? message : hint,start,y+Bar+22,14,Ivory,maxWidth:Size.X-start-12);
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
            Text(state,field.Position.X+14,field.Position.Y+32,17,Brass);
            Text(plane==null ? "0   ·   Produktion starten" : plane.Ready(view.Tick) ? "0   ·   Flugzeug auswählen" :
                "Ein Ersatz ist erst nach Verlust möglich.",field.Position.X+14,field.Position.Y+60,14,Ivory);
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
            Text(group==null ? "NEUER ZUG" : $"{group.Number}. ZUG",x,y+21,15,Brass,true);
            Text($"{present} im Zug  ·  {queued} bestellt",x,y+45,13,Ivory,true);
            bool ready = view.Own.Any(p=>p.Kind==Kind.Barracks && p.Ready(view.Tick));
            Text(ready ? $"{group?.Strength.Length ?? 0} / {Platoon.Limit} Plätze belegt" : "N   Kaserne bauen",
                x,y+69,13,ready ? Mine : Enemy,true);
        }
        for (int i=0; i<types.Length; i++)
        {
            var card = RecruitCard(i);
            var kind = types[i];
            int places = direct ? view.PlacesFor(group,kind) : Platoon.Limit;
            var stats = Location.Info(kind);
            var pos = card.Position;
            Fill(card,Slate);
            Frame(card,Trim);
            bool narrow = card.Size.X < 227;
            PanelIcon(kind,pos+new Vector2(narrow ? 22 : 33,narrow ? 19 : 30),narrow ? .65f : 1.04f,Brass);
            Text(stats.Name,pos.X+(narrow ? 44 : 68),pos.Y+23,narrow ? 14 : 17,Ivory);
            string cost = view.UnlimitedSupply ? "Kostenlos" : $"{stats.Cost} Nachschub";
            Text($"{cost}    ·    {stats.Seconds} s",pos.X+(narrow ? 11 : 68),pos.Y+44,narrow ? 12 : 14,Muted);
            if (kind==Kind.Biplane && view.Aircraft(post.Cell) is Piece aircraft)
            {
                var pick = RecruitButton(i,0);
                if (aircraft.Ready(view.Tick))
                {
                    Fill(pick,pick.HasPoint(cursor) ? Hover : Active);
                    Frame(pick,Mine);
                    Text("Wählen",pick.GetCenter().X,pick.GetCenter().Y+5,14,Mine,true);
                }
                else Text("Im Bau",pick.GetCenter().X,pick.GetCenter().Y+5,14,Muted,true);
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
                        Text($"{present} im Zug  ·  {queued} bestellt",card.GetCenter().X,r.GetCenter().Y+5,13,Muted,true);
                    }
                    break;
                }
                bool over = r.HasPoint(cursor);
                Fill(r,over ? Brass : new("304645"));
                Frame(r,over ? Brass : new("52706b"));
                Text($"+{count}",r.GetCenter().X,r.GetCenter().Y+5,15,over ? Ink : Ivory,true);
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
