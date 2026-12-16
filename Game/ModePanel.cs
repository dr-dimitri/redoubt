using Godot;
using Redoubt;
using System;
using Side = Redoubt.Side;

public partial class Main
{
    private void RoundScore(float left,Side side,MovingFront front)
    {
        Color color=side==Player ? Mine : Enemy;
        Text(side==Player ? "Du" : "Gegner",left,24,14,color);
        Text($"{front.Wins(side)} / 2",left+90,24,15,Ivory);
        Fill(new(left,34,144,6),Trim);
        Fill(new(left,34,144f*front.Held(side)/MovingFront.Duration,6),color);
        Text($"{front.Held(side)*Session.StepSeconds:0.##} s gehalten",left,55,12,color);
    }

    private void DrawModeStrip()
    {
        if (view.Front==null && Stage==null) return;
        Fill(new(0,62,Size.X,41),Slate);
        if (view.Front is { } front)
        {
            Text($"RUNDE   {front.Round}      /      ZIEL   {Letter(front.Active)}",24,89,17,Brass);
            Text($"Noch {Math.Ceiling(front.Remaining*Session.StepSeconds)} s",Size.X*.5f,89,18,Ivory,true);
            Text(front.Next is int next ? $"Danach   →   {Letter(next)}" : "Zwei Rundensiege entscheiden",
                Size.X-262,89,16,front.Next!=null ? Brass : Muted);
        }
        if (session.Match.Campaign is { } run)
        {
            int limit=run.Mission.Limit;
            Text(run.Mission.Objective,22,89,16,Ivory);
            Text(run.Status,Size.X*.51f,89,16,Brass,true);
            Text(limit>0 ? $"Noch {limit-view.Tick/Battle.TicksPerSecond} s" :
                $"{view.Tick/Battle.TicksPerSecond} s",Size.X-150,89,16,Ivory);
        }
    }

    private void DrawModeDialog(Vector2 c)
    {
        void Row(string s,int y,Color color,int size=17) => Text(s,c.X,c.Y+y,size,color,true);
        string title=view.Finished ? view.Outcome : briefing ? Stage!=null ?
            $"Die Somme   ·   Mission {(int)Stage.Id+1} von 5" : "Wechselnde Front" : "Pause";
        if (Stage?.Id==Chapter.Pozieres && view.Outcome=="Sieg") title="Die Somme abgeschlossen";
        Row(title,-75,Ivory,26);
        Line(c+new Vector2(-305,-54),c+new Vector2(305,-54),Hairline);
        if (view.Front is { } front)
        {
            if (view.Finished)
            {
                Row($"Wechselnde Front   ·   {front.Wins(Player)} zu {front.Wins(Player.Other())} Rundensiege",-14,Brass,20);
                Row($"Entschieden in Runde {front.Round} an Graben {Letter(front.Active)}",22,Ivory);
                Row($"Haltezeit   {front.Held(Player)*Session.StepSeconds:0.##} zu {front.Held(Player.Other())*Session.StepSeconds:0.##} s",54,Muted);
                return;
            }
            Row($"Runde {front.Round}   ·   Ziel {Letter(front.Active)}   ·   Halte diesen Graben länger als der Gegner.",-23,Ivory);
            Row("Zur Einnahme den Abschnitt 10 s allein besetzen. Besitz bleibt bestehen.",3,Muted);
            Row("Nach 75 s wechselt das Ziel. Bei Gleichstand erhält niemand einen Punkt.",30,Muted,16);
            Row("15 s Vorlauf für das nächste Ziel   ·   Zwei Rundensiege entscheiden",61,Brass);
        }
        else if (session.Match.Campaign is { } run)
        {
            var m=run.Mission;
            Row(m.Objective,-26,Ivory,18);
            string Extra(bool met) => !view.Finished ? "+  " : run.Stars>0 && met ? "✓  " : "–  ";
            Row(Extra(run.Fast)+m.SpeedGoal,1,Brass);
            Row(Extra(run.Bonus)+m.Bonus,26,Brass);
            string info=m.Opponent ? $"Gegner   {Level}" : "Ohne Gegner";
            if (m.Limit>0) info+=$"   ·   Zeitlimit {m.Limit} s";
            Row(!view.Finished ? info+"   ·   Rechtsklick auf Zielbuchstaben" :
                run.Stars>0 ? $"{run.Stars}/3 Sterne   ·   {recordMessage}" :
                m.Id==Chapter.Pozieres ? $"Punkte   {view.Score} zu {view.RivalScore}" : "Zeit abgelaufen   ·   Erneut versuchen",62,Muted,16);
        }
    }
}
