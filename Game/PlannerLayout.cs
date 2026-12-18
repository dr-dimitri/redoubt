using Godot;
using Redoubt;
using System;
using System.Linq;

public partial class Main
{
    // Same position and controls for a new plan, an order in progress and
    // an existing platoon. Even the exercise HUD leaves 392 px at 1024×640.
    internal Rect2 PlannerRect => new(LeftEdge+(folded ? 36 : 5),
        Header+(BottomEdge-Header-382)/2,436,382);
    private Rect2 PlanRect(float x,float y,float width,float height) =>
        new(PlannerRect.Position+new Vector2(x,y),new(width,height));
    internal Rect2 PlanClose => PlanRect(395,7,33,26);
    internal Rect2 PresetButton => PlanRect(106,41,320,29);
    internal Rect2 PlanSubmit => PlanRect(280,331,146,40);
    internal Rect2 PlanFree => PlanRect(10,295,416,27);
    internal Rect2 PlanFill => PlanRect(10,262,220,27);
    internal Rect2 PlanSave => PlanRect(236,262,190,27);
    internal Rect2 AdjustButton(int i,bool plus) => PlanRect(plus ? 389 : 307,94+i*33,32,26);
    internal Rect2 NameBox => PlanRect(34,158,368,36);
    internal Rect2 NameSave => PlanRect(286,206,116,31);
    internal Rect2 NameCancel => PlanRect(34,206,104,31);
    private Rect2 NameDelete => PlanRect(145,206,134,31);
    private const int PresetPage=6;
    internal Rect2 PresetRow(int i) => PlanRect(14,79+33*i,408,30);
    internal Rect2 NewRoster => PlanRect(102,280,232,29);
    private Rect2 PresetArrow(bool next) => PlanRect(next ? 344 : 14,280,78,29);
    private int PresetCount => platoonBook.Presets.Count+(EditingGroup==null ? 0 : 1);
    private PlatoonPreset PresetAt(int index) => index<platoonBook.Presets.Count ?
        platoonBook.Presets[index] : new("Aktuelles Zugsoll",EditingGroup!.Strength);

    private void PlanButton(Rect2 rect,string label,bool active=false,bool enabled=true)
    {
        Fill(rect,!enabled ? Ink : rect.HasPoint(cursor) ? Hover : active ? Active : Slate);
        Frame(rect,active && enabled ? Mine : Trim);
        var c=rect.GetCenter();
        Text(label,c.X,c.Y+4,13,!enabled ? Patina : active ? Mine : Ivory,true);
    }

    private string? PlanProblem
    {
        get
        {
            if (editingRoster && draft.Roster.IsEmpty) return "Mindestens einen Trupp wählen";
            if (!quote.Fits) return "Zu viele belegte Plätze";
            bool reserved=planIndex is int i && view.Training[planSource!.Id].Batches[i].Plan!=null;
            if (EditingGroup==null && !reserved && !view.CanFormPlatoon &&
                (!draft.Roster.IsEmpty || draft.TakeFree)) return "Zehn Züge erreicht";
            if (AtSchool) return null;
            if (quote.Count>0 && !view.Own.Any(p=>p.Kind==Kind.Barracks && p.Ready(view.Tick)))
                return "Kaserne erforderlich";
            if (quote.Count+quote.Volunteers.Length>0) return null;
            if (!draft.Roster.IsEmpty) return "Soll bereits erreicht";
            return draft.TakeFree ? "Keine Übernahme möglich" : "Infanterieübernahme wählen";
        }
    }

    private bool MaySubmit => PlanProblem==null;

    private void DrawPlanner()
    {
        var r=PlannerRect;
        var o=r.Position;
        Fill(r,Ink);
        Frame(r,Mine,1.8f);
        Picture(Kind.Officer,o+new Vector2(26,21),34);
        string title=orphan!=null ? $"{orphan.Number}. Zug   ·   Offizier gefallen" :
            AtSchool ? planIndex==null ? "Zug zusammenstellen" : "Offiziersauftrag ändern" :
            EditingGroup is Platoon group ? $"{group.Number}. Zug auffüllen" : "Zug bilden";
        Text(title,o.X+49,o.Y+26,17,Brass);
        Text("Pause",o.X+356,o.Y+25,12,Muted,true);
        PlanButton(PlanClose,"×");
        if (orphan!=null) { DrawSuccession(orphan); return; }
        Text("Zugvorlage",o.X+12,o.Y+60,14,Ivory);
        PlanButton(PresetButton,PresetName,true);
        Arrow(PresetButton.GetCenter()+Vector2.Right*143,choosingPreset ? -1 : 1,Mine);
        if (choosingPreset) { DrawPresets(); return; }
        if (planName.Visible) { DrawPresetName(); return; }

        if (editingRoster)
        {
            Text("TRUPPENTYP",o.X+15,o.Y+86,11,Brass);
            Text(AtSchool ? "NEU" : "IM ZUG + BESTELLT",o.X+241,o.Y+86,11,Brass,true);
            Text($"SOLL   {draft.Roster.Length} / 12",o.X+364,o.Y+86,11,Brass,true);
            for (int i=0;i<PlatoonPlan.Types.Length;i++)
            {
                var kind=PlatoonPlan.Types[i];
                var row=PlanRect(10,92+33*i,416,30);
                Fill(row,Slate);
                var y=row.GetCenter().Y;
                Picture(kind,new(o.X+30,y),28);
                Text(kind.Info().Name,o.X+53,y+4,13,Ivory);
                var existing=EditingGroup;
                int present=existing==null ? 0 : view.Members(existing.Number).Count(p=>p.Kind==kind);
                int pending=existing==null ? 0 : view.Pending(existing.Number,kind);
                int goal=draft.Roster.Count(k=>k==kind);
                string count=AtSchool ? quote.Orders.Where(b=>b.Kind==kind).Sum(b=>b.Count).ToString() :
                    pending==0 ? present.ToString() : $"{present} + {pending}";
                Text(count,o.X+241,y+4,13,present+pending>goal ? Brass : Muted,true);
                PlanButton(AdjustButton(i,false),"−",enabled:CanAdjust(kind,false));
                Text(goal.ToString(),o.X+364,y+5,15,Ivory,true);
                PlanButton(AdjustButton(i,true),"+",enabled:CanAdjust(kind,true));
            }
            PlanButton(PlanFill,(fillRest ? "✓  " : "○  ")+"Rest mit Infanterie füllen",fillRest);
            PlanButton(PlanSave,"Als Vorlage speichern",enabled:!draft.Roster.IsEmpty);
        }
        else
        {
            Picture(Kind.Infantry,o+new Vector2(218,139),68);
            Text(AtSchool ? "Nur den Offizier ausbilden" : "Vorhandene Infanterie unterstellen",o.X+218,o.Y+197,16,Brass,true);
            Text("Keine weiteren Ausbildungsaufträge",o.X+218,o.Y+222,13,Ivory,true);
            Text("Einzelbefehle und bestehende Züge bleiben erhalten.",o.X+218,o.Y+246,13,Muted,true);
        }
        PlanButton(PlanFree,(draft.TakeFree ? "✓  " : "○  ")+
            $"Freie Infanterie übernehmen   ·   {quote.Nearby} in Sichtweite",draft.TakeFree);
        bool paid=planIndex==0 && view.Training[planSource!.Id].ReadyAt!=null;
        int cost=quote.Cost+(AtSchool && !paid ? Kind.Officer.Info().Cost : 0);
        string price=view.UnlimitedSupply ? "Kostenlos" : paid ? $"Noch {cost} Nachschub" : $"{cost} Nachschub";
        if (draft.TakeFree)
            price+=$"   ·   {(AtSchool ? "ca. " : "")}{quote.Volunteers.Length} übernehmen";
        string squads=quote.Count==1 ? "1 Trupp" : $"{quote.Count} Trupps";
        string result=AtSchool ? quote.Count>0 ? "1 Offizier + "+squads : "1 Offizier" :
            quote.Count>0 ? squads+" ausbilden" : "Keine neuen Bestellungen";
        var problem=PlanProblem;
        Text(problem ?? result,o.X+13,o.Y+346,14,problem==null ? Ivory : Brass,maxWidth:260);
        string info=plannerMessage!="" ? plannerMessage :
            problem!=null && !quote.Fits ? "Vorhandene Trupps bleiben im Zug" : price;
        Text(info,o.X+13,o.Y+365,12,plannerMessage=="" ? Muted : Brass,maxWidth:262);
        PlanButton(PlanSubmit,AtSchool ? planIndex==null ? "Ausbilden" : "Plan ändern" :
            quote.Count==0 ? "Übernehmen" : "Auffüllen",true,problem==null);
    }

    private void DrawPresets()
    {
        var o=PlannerRect.Position;
        for (int i=0;i<PresetPage && i+presetOffset<PresetCount;i++)
        {
            var preset=PresetAt(i+presetOffset);
            string count=preset.Roster.IsEmpty ? "" : $"    ·    {preset.Roster.Length} Trupps";
            PlanButton(PresetRow(i),preset.Name+count,preset.Name==PresetName);
        }
        PlanButton(NewRoster,"+  Eigene Aufstellung");
        if (PresetCount>PresetPage)
        {
            PlanButton(PresetArrow(false),"Zurück",enabled:presetOffset>0);
            PlanButton(PresetArrow(true),"Weiter",enabled:presetOffset+PresetPage<PresetCount);
            Text($"{presetOffset+1} – {presetOffset+PresetPage} von {PresetCount}",o.X+218,o.Y+329,13,Muted,true);
        }
        Text("Vorhandene und bestellte Trupps zählen mit.",o.X+15,o.Y+358,13,Ivory);
    }

    private void DrawPresetName()
    {
        var o=PlannerRect.Position;
        planName.Position=NameBox.Position;
        Text("Eigene Zugvorlage",o.X+34,o.Y+141,16,Brass);
        PlanButton(NameCancel,"Abbrechen");
        int selected=NamedPreset;
        if (selected>=PlatoonBook.FirstCustom)
            PlanButton(NameDelete,confirmingDelete ? "Wirklich löschen?" : "Löschen");
        PlanButton(NameSave,selected>=PlatoonBook.FirstCustom ? "Ersetzen" : "Speichern",true);
        Text(plannerMessage!="" ? plannerMessage : "Eigene Vorlagen stehen auch in der nächsten Partie bereit.",
            o.X+34,o.Y+266,13,plannerMessage!="" ? Brass : Muted,maxWidth:380);
    }
}
