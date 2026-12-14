using Godot;
using Redoubt;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class Main
{
    private static readonly Kind[] Recruits = [Kind.Infantry,Kind.Sniper,Kind.Flame,Kind.Pioneer,Kind.Officer,Kind.Medic];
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
        playtest?.Record(view.Tick,$"TrainForOfficer {count} {kind}",[officer.Id],error ?? "OK");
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
        view.Own.FirstOrDefault(p=>p.Kind==Kind.Barracks && p.Ready(view.Tick) && session.Selection.Contains(p.Id)) : null;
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
        float step = (Size.X-223)/Recruits.Length;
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
        if (!kind.Trained())
        {
            if (TrainingPost!=null)
                CloseTraining();
            Choose(kind);
            return;
        }
        if (kind!=Kind.Officer && TrainingOfficer() is Piece officer && constructionOfficer!=officer.Id)
        {
            TrainFor(officer,kind,1);
            return;
        }
        Choose(null);
        var post = TrainingPost ?? view.Own.Where(p=>p.Kind==Kind.Barracks && p.Ready(view.Tick))
            .OrderBy(p=>view.Training.GetValueOrDefault(p.Id)?.Count ?? 0).ThenBy(p=>p.Id).FirstOrDefault();
        if (post == null)
        {
            Choose(Kind.Barracks);
            Notify("Zuerst eine Kaserne bauen");
            return;
        }
        session.Select([post.Id],false);
        Recruit(post,kind,1);
    }

    private void Recruit(Piece post,Kind kind,int count)
    {
        string? error = session.Match.Train(Player,post.Id,kind,count);
        playtest?.Record(view.Tick,$"Train {count} {kind}",[post.Id],error ?? "OK");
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
        playtest?.Record(view.Tick,$"Rally {mode}",[post.Id],error ?? "OK");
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
        else if (!right && RallyButton(RallyMode.Trench).HasPoint(cursor))
            ChangeRally(post,RallyMode.Trench);
        else if (!right && RallyButton(RallyMode.Defend).HasPoint(cursor))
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
                        playtest?.Record(view.Tick,$"CancelTraining {firstBatch+i} {entire}",[post.Id],"OK");
                        view = session.View;
                    }
                    return true;
                }
            if (!right)
                for (int i=0;i<Recruits.Length;i++)
                for (int q=0;q<Quantities.Length;q++)
                    if (RecruitButton(i,q).HasPoint(cursor))
                    {
                        Recruit(post,Recruits[i],Quantities[q]);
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
            PanelIcon(Kind.Barracks,new Vector2(36,y+22),.78f,Brass);
        float label = showStop ? 119 : 68;
        Text("KASERNE",label,y+19,15,Ivory);
        Text($"{post.Health} / {post.Stats.Health}",label,y+36,12,Mine);
        Line(new(201,y+6),new(201,y+38),Trim);
        Text(line==null ? "Bereit zur Ausbildung" : $"WARTESCHLANGE    {line.Count}",217,y+16,13,Brass);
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
            Text("Trupp und Anzahl wählen",217,y+33,13,Muted);
        string hint = view.DefaultAutonomy switch
        {
            < Autonomy.Support => "Automatische Verteilung ab Stufe 3    ·    F2",
            Autonomy.Independent => "Stufe 4    ·    Freie Trupps können andere Ziele wählen.",
            _ when line!=null => "Rechtsklick −1     ·     × Auftrag löschen",
            _ => "Pioniere, Offiziere und Sanitäter warten hier."
        };
        Text("AUSRÜCKEN",217,y+Bar+22,13,Brass);
        Frame(new Rect2(307,y+Bar+7,23,20),Hairline);
        Text("G",318,y+Bar+22,13,Ivory,true);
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
        OptionButton(RallyMode.Trench);
        OptionButton(RallyMode.Defend);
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
        Text(messageTime>0 ? message : hint,858,y+Bar+22,14,Ivory,maxWidth:Size.X-870);
    }

    private string DrawRecruits(Piece post,string hint)
    {
        bool direct = post.Kind==Kind.Officer;
        var types = direct ? PlatoonRecruits : Recruits;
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
            var stats = kind.Info();
            var pos = card.Position;
            Fill(card,Slate);
            Frame(card,Trim);
            bool narrow = card.Size.X < 227;
            PanelIcon(kind,pos+new Vector2(narrow ? 22 : 33,narrow ? 19 : 30),narrow ? .65f : 1.04f,Brass);
            Text(stats.Name,pos.X+(narrow ? 44 : 68),pos.Y+23,narrow ? 14 : 17,Ivory);
            string cost = view.UnlimitedSupply ? "Kostenlos" : $"{stats.Cost} Nachschub";
            Text($"{cost}    ·    {stats.Seconds} s",pos.X+(narrow ? 11 : 68),pos.Y+44,narrow ? 12 : 14,Muted);
            for (int j=0;j<Quantities.Length;j++)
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
                        view.DefaultAutonomy switch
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
