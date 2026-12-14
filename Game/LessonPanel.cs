using Godot;
using Redoubt;
using System;

public partial class Main
{
    private bool slow;
    private string recordMessage = "";
    internal Rect2 SlowButton => new(Size.X-(CanSwitch ? 370 : 166),66,149,44);

    private void LessonActions(Attempt run)
    {
        var start = run.Lesson.Start;
        void Repeat(LessonStart request)
        {
            session.Abort();
            session = new Session(LessonBook.Open(request));
            ResetAttempt();
            briefing = true;
            session.Match.Paused = true;
            ShowActions();
        }
        if (start.Part>0)
            ActionButton("Gesamtaufgabe",()=>Repeat(start with {Part=0}));
        else if (run.Current>0)
            ActionButton($"Nur Ziel {run.Current+1}",()=>Repeat(start with {Part=run.Current}));
        if (start.Mode==LessonMode.Challenge)
            ActionButton("Neue Lage",()=>Repeat(start with {Seed=LessonBook.NextVariant(start.Seed),Part=0}));
    }

    private void DrawLessonStrip(Attempt run)
    {
        var lesson = run.Lesson;
        bool own = run.Ended || Player==lesson.Start.Side;
        Line(new(0,59),new(Size.X,59),Hairline);
        Text(lesson.Title,22,82,16,Brass,false,193);
        Text($"Noch {Math.Ceiling((lesson.Limit-view.Tick)*Session.StepSeconds)} s",22,104,16,Ivory);
        string hint = run.Hint(Player);
        string goal = run.Ended ? $"{run.Completed} von {run.Required} erreicht" :
            $"Ziel {run.Completed+1} von {run.Required}    ·    {lesson.Goals[run.Current].Title}";
        Text(own ? goal : "Perspektive der Gegenseite",229,82,16,Ivory,false,SlowButton.Position.X-245);
        Text(!own ? "Mit F3 zurück zur Aufgabe" : hint.Length>0 ? hint :
            $"{lesson.Assignment}    ·    {lesson.Profile}",229,104,15,Muted,false,SlowButton.Position.X-245);
        Fill(SlowButton,SlowButton.HasPoint(cursor) ? Hover : Slate);
        Frame(SlowButton,slow ? Brass : Hairline);
        Text(slow ? "Tempo   × 0,5" : "Zeitlupe   × 0,5",SlowButton.GetCenter().X,93,15,slow ? Brass : Ivory,true);
    }

    private void DrawLessonDialog(Attempt run)
    {
        var lesson = run.Lesson;
        var start = lesson.Start;
        var c = Size/2;
        Fill(new(Vector2.Zero,Size),new("07100f70"));
        var rect = new Rect2(c-new Vector2(478,205),new(956,410));
        Fill(rect,Ink);
        Frame(rect,Brass,1.5f);
        Frame(rect.Grow(-7),Hairline);
        void Row(string s,float y,int size,Color tone) => Text(s,c.X,c.Y+y,size,tone,true);
        Row($"{Location.Name}   /   {Location.Date}   /   {lesson.ModeName}   /   Startwert {start.Seed}",-163,15,Brass);
        string title = run.State switch {
            AttemptState.Solved => "Aufgabe gelöst",
            AttemptState.Failed => view.Finished ? "Partie beendet" : "Zeit abgelaufen",
            _ => briefing ? lesson.Title : "Pause"
        };
        Row(title,-122,28,Ivory);
        Row($"{Location.Unit(start.Side)}     ·     {lesson.Profile}     ·     Startstufe   {start.Level.Title()}",-93,16,Muted);
        Line(c+new Vector2(-411,-73),c+new Vector2(411,-73),Hairline);
        if (briefing)
        {
            Row(lesson.Assignment,-34,22,Ivory);
            Row($"Erreiche alle angezeigten Ziele in {lesson.Limit/Battle.TicksPerSecond} Spielsekunden.",2,17,Ivory);
            Row(lesson.Start.Mode==LessonMode.Guided ? run.Hint(Player) :
                "Die Anzeige oben zeigt den Fortschritt und die verbleibende Zeit.",40,16,Brass);
            Row("Leertaste   Pause     ·     R   Gleiche Lage     ·     F1   Tasten",91,15,Muted);
            return;
        }
        if (!run.Ended && Player!=start.Side)
        {
            Row("Perspektive der Gegenseite",0,20,Ivory);
            Row("Nach dem Fortsetzen bringt dich F3 zurück zur Aufgabe.",40,16,Brass);
            return;
        }
        for (int i=0;i<run.Required;i++)
        {
            bool met = i<run.Completed;
            string state = met ? "Erreicht" : run.Ended ? "Verfehlt" : "Offen";
            Row($"{state}     ·     {lesson.Goals[start.Part+i].Title}",-39+i*28,18,met ? Mine : Ivory);
        }
        Row($"{LessonRecords.Time(view.Tick)} Spielzeit     ·     Truppverluste   {run.Losses}     ·     Eingriffe   {run.Inputs}",
            37,17,Ivory);
        string help = run.Assisted ? "Mit Hilfe oder geänderter Vorgabe   ·   Keine Bestzeit" :
            start.Part!=0 ? "Teilaufgabe   ·   Keine Bestzeit" :
            lesson.Start.Mode==LessonMode.Guided ? "Mit Hinweisen" : "Ohne Hinweise";
        Row(recordMessage=="" ? help : $"{help}     ·     {recordMessage}",85,16,Brass);
    }
}
