using Godot;
using Redoubt;
using System;
using System.Linq;

public partial class Lobby
{
    private Button learn=null!, independent=null!;
    private bool introActive, repeatIntro;

    private void SetupIntro()
    {
        var entry=LessonBook.Entries.Single(e=>e.Id==LessonBook.Sections);
        void Begin(LessonMode mode) => Launch(LessonBook.Open(new(entry.Id,entry.Version,side,
            LessonBook.ReferenceSeed,mode,Level:Autonomy.Support,Source:LessonRecords.Source)),true);
        learn=Choice("Steuerung lernen",307,86,267,()=>Begin(LessonMode.Guided));
        places[0].FocusNeighborTop=places[0].GetPathTo(learn);
        independent=Choice("Selbstständig",442,86,132,()=>Begin(LessonMode.Independent));
        foreach (var b in new[]{learn,independent})
        {
            b.AddThemeFontSizeOverride("font_size",16);
            b.AddThemeStyleboxOverride("normal",Box(ink));
            b.AddThemeStyleboxOverride("focus",Box(Colors.Transparent,3));
        }
    }

    private void RefreshIntro()
    {
        learn.Visible=!book && !campaign;
        independent.Visible=!book && !campaign && repeatIntro;
        learn.Text=repeatIntro ? "Wiederholen" : "Steuerung lernen";
        learn.Size=new(repeatIntro ? 128 : 267,45);
    }

    private bool book;
    private readonly Button[] practiceModes = new Button[2];
    private readonly Button[] lessonModes = new Button[3];
    private readonly Button[] opponents = new Button[4];
    private Button nextVariant = null!, previousLesson = null!, nextLesson = null!;
    private LessonMode lessonMode;
    private int chapter, variant = LessonBook.FirstVariant;
    private Difficulty? opponent;
    private int bestTicks;
    private Button comparison=null!;
    private bool unbound;
    private bool CanOppose => Challenge && LessonBook.Entries[chapter].AllowsOpponent;
    private bool Challenge => lessonMode==LessonMode.Challenge;
    private Lesson SelectedLesson
    {
        get
        {
            var entry = LessonBook.Entries[chapter];
            return LessonBook.Open(new(entry.Id,entry.Version,side,Challenge ? variant : LessonBook.ReferenceSeed,
                lessonMode,CanOppose ? opponent : null,defaultAutonomy,Source:LessonRecords.Source,
                Unbound:entry.Id==LessonBook.Mass && unbound));
        }
    }

    private void SetupBook()
    {
        practiceModes[0] = Choice("Freie Übung",46,749,255,()=>{book=false; Refresh();});
        practiceModes[1] = Choice("Übungsheft",312,749,261,()=>{book=true; Refresh();});
        void Page(int step)
        {
            chapter = (chapter+step+LessonBook.Entries.Length)%LessonBook.Entries.Length;
            Refresh();
        }
        comparison=Choice("Ohne Zugbindung",342,410,230,()=>{ unbound=!unbound; Refresh(); });
        comparison.AddThemeFontSizeOverride("font_size",15);
        previousLesson = Choice("‹",458,94,50,()=>Page(-1));
        nextLesson = Choice("›",517,94,50,()=>Page(1));
        var names = new[]{"Geführt","Selbstständig","Herausforderung"};
        for (int i=0;i<names.Length;i++)
        {
            var mode = (LessonMode)i;
            lessonModes[i] = Choice(names[i],682+168*i,194,i==2 ? 172 : 159,()=>{lessonMode=mode; Refresh();});
            lessonModes[i].AddThemeFontSizeOverride("font_size",16);
        }
        nextVariant = Choice("Neue Lage",1018,314,172,()=>{
            variant = LessonBook.NextVariant(variant);
            Refresh();
        });
        for (int i=0;i<opponents.Length;i++)
        {
            Difficulty? level = i==0 ? null : (Difficulty)(i-1);
            opponents[i] = Choice(level?.ToString() ?? "Ohne",682+129*i,502,121,()=>{
                opponent=level;
                Refresh();
            });
        }
    }

    private void RefreshBook()
    {
        foreach (var b in practiceModes) b.Visible = practice;
        for (int i=0;i<places.Length;i++) places[i].Visible = !book && !campaign && (practice || i<Somme.Maps.Count);
        foreach (var b in levels) b.Visible = !book;
        foreach (var b in lessonModes) b.Visible = book;
        foreach (var b in opponents) b.Visible = book && CanOppose;
        comparison.Visible=book && SelectedLesson.Start.Id==LessonBook.Mass;
        comparison.Text=unbound ? "Mit Zugbindung spielen" : "Ohne Zugbindung spielen";
        foreach (var b in autonomy) b.Disabled=false;
        if (book && SelectedLesson.Start.Id==LessonBook.Aid)
            for (int i=0;i<autonomy.Length;i++)
                autonomy[i].Disabled=lessonMode!=LessonMode.Independent || i is 1 or 3;
        nextVariant.Visible = book && Challenge;
        previousLesson.Visible = nextLesson.Visible = book && LessonBook.Entries.Length>1;
        Highlight(practiceModes,book ? 1 : 0);
        if (!book) return;
        Highlight(lessonModes,(int)lessonMode);
        Highlight(opponents,opponent==null ? 0 : (int)opponent+1);
        bestTicks = LessonRecords.Read(SelectedLesson);
    }

    private void PaintBook()
    {
        var lesson = SelectedLesson;
        var map = lesson.Map;
        panel.DrawRect(new Rect2(0,0,610,638),paper);
        Label($"AUFGABE  {chapter+1:00}  /  {LessonBook.Entries.Length:00}",48,180,15,ink,true);
        Label(lesson.Title,46,221,31,ink,true);
        bool regularTrenches = Somme.TrenchMaps.Contains(map);
        var maps = regularTrenches ? Somme.TrenchMaps : Somme.PracticeMaps;
        for (int i=0;i<maps.Count;i++)
            if (maps[i].Name==map.Name)
                panel.DrawTextureRect((regularTrenches ? trenchPreviews : previews)[i],new(46,244,526,155),false);
        Label("Dein Auftrag",46,442,22,ink,true);
        Paragraph(lesson.Plan?.Brief ?? lesson.Assignment,46,480,19,ink);
        Label($"Alle Ziele in {lesson.Limit/Battle.TicksPerSecond} Spielsekunden erreichen.",46,531,17,ink);
        panel.DrawLine(new(46,556),new(572,556),new("ac976f"),1.5f);
        Label("Bestzeit dieser Einstellung",46,597,17,ink);
        Label(bestTicks>0 ? LessonRecords.Time(bestTicks) : "Noch offen",433,597,18,ink,true);

        Label(map.Name,682,111,38,light,true);
        Label(map.Date,682,143,18,paper);
        Label("Übungsart",682,182,17,light,true);
        Paragraph(lessonMode switch {
            LessonMode.Guided => "Schritt für Schritt mit Hinweisen zur Bedienung.",
            LessonMode.Independent => "Löse die Aufgabe ohne Hinweise zur Bedienung.",
            _ => CanOppose ? "Andere Ausgangslage mit wählbarem Gegner." : "Übe mit verändertem Startzustand."
        },682,269,16,paper);
        Label($"Startwert   {lesson.Start.Seed}     ·     {lesson.RuleName}",682,342,16,accent);
        Label("Startseite",682,403,18,light,true);
        Label(map.Unit(side),799,403,16,paper);
        Label("Computergegner",682,491,18,light,true);
        if (!CanOppose) Label(lesson.Profile,682,532,18,accent);
        Label(lesson.Rules.SwitchSides ? "F3 wechselt die Seite. Dabei entfällt die Bestzeit." :
            "Du spielst die gesamte Aufgabe auf deiner Startseite.",682,573,15,paper);
        Label("Autonomie der Bodentrupps",682,610,18,light,true);
        Label("Im Spiel ändern   F2",1034,610,15,paper);
    }
}

internal static class LessonRecords
{
    internal static RunSource Source => OS.GetCmdlineUserArgs().Any(a=>a is "--abnahme" or "--spiele" or "--bedienung") ? RunSource.Check : RunSource.Player;
    private static string Path => Source==RunSource.Check
        ? "user://uebungsheft-test.cfg" : "user://uebungsheft.cfg";

    internal static string Time(int ticks) => $"{ticks * Session.StepSeconds:0.##} s";

    internal static int Read(Lesson lesson)
    {
        using var records = new ConfigFile();
        return records.Load(Path)==Error.Ok ? records.GetValue("Zeit",lesson.RecordKey,0).AsInt32() : 0;
    }

    internal static string Finish(Attempt run,int ticks)
    {
        if (!run.Comparable || run.Lesson.Start.Source!=Source) return "";
        using var records = new ConfigFile();
        if (records.Load(Path) is not (Error.Ok or Error.FileNotFound))
            return "Bestzeiten nicht lesbar";
        int old = records.GetValue("Zeit",run.Lesson.RecordKey,0).AsInt32();
        if (old>0 && ticks>=old) return $"Bestzeit   {Time(old)}";
        records.SetValue("Zeit",run.Lesson.RecordKey,ticks);
        return records.Save(Path)==Error.Ok ? "Neue Bestzeit" : "Bestzeit nicht gespeichert";
    }
}
