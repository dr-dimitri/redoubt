using Godot;
using Redoubt;
using System;
using System.Collections.Immutable;
using System.Linq;

public partial class Main
{
    private readonly PlatoonBook platoonBook=new();
    private readonly LineEdit planName=new() { Visible=false, MaxLength=24, PlaceholderText="Name der Vorlage" };
    private Piece? planSource;
    private int? planIndex;
    private Platoon? orphan;
    private PlatoonPlan draft=new([]);
    private PlatoonQuote quote=null!;
    private bool editingRoster, fillRest, choosingPreset, confirmingDelete;
    private int presetOffset;
    private PlatoonPreset? selectedPreset;
    private string plannerMessage="";
    internal bool PlannerOpen => planSource!=null || orphan!=null;
    private bool AtSchool => planSource?.Kind==Kind.Barracks;
    private Platoon? EditingGroup => planSource?.PlatoonNumber is int n ?
        view.Platoons.Single(g=>g.Number==n) : null;
    private static bool SameRoster(ImmutableArray<Kind> a,ImmutableArray<Kind> b) =>
        a.Length==b.Length && a.Order().SequenceEqual(b.Order());
    private string PresetName => editingRoster && draft.Roster.IsEmpty ? "Eigene Aufstellung" : selectedPreset?.Name ??
        platoonBook.Presets.FirstOrDefault(p=>SameRoster(p.Roster,draft.Roster))?.Name ?? "Eigene Aufstellung";

    private void SetupPlanName()
    {
        hud.AddChild(planName);
        planName.AddThemeFontSizeOverride("font_size",15);
        planName.TextSubmitted+=_=>SavePreset();
        planName.TextChanged+=_=>{ confirmingDelete=false; hud.QueueRedraw(); };
    }

    private void BeginPlanning()
    {
        StopCamera();
        Choose(null);
        PrepareHelp();
        plannerMessage="";
        choosingPreset=false;
        hud.QueueRedraw();
    }

    private void OpenPlanner(Piece source,int? index=null)
    {
        BeginPlanning();
        planSource=source;
        planIndex=index;
        selectedPreset=null;
        draft=index is int i ? view.Training[source.Id].Batches[i].Plan ?? new([]) :
            new(platoonBook.Presets[1].Roster);
        editingRoster=!draft.Roster.IsEmpty;
        fillRest=draft.Roster.Length==Platoon.Limit;
        UpdateQuote();
    }

    private void ClosePlanner()
    {
        planName.Hide();
        planSource=null;
        orphan=null;
        UpdateCursor();
        hud.QueueRedraw();
    }

    private void UpdateQuote()
    {
        quote=view.PreviewPlatoon(planSource!,draft);
        plannerMessage="";
        hud.QueueRedraw();
    }

    private int InUse(Kind kind) => EditingGroup is Platoon group ?
        view.Members(group.Number).Count(p=>p.Kind==kind)+view.Pending(group.Number,kind) : 0;

    private bool CanAdjust(Kind kind,bool add)
    {
        if (!add) return draft.Roster.Count(k=>k==kind)>InUse(kind);
        return draft.Roster.Length<Platoon.Limit || fillRest && kind!=Kind.Infantry &&
            draft.Roster.Count(k=>k==Kind.Infantry)>InUse(Kind.Infantry);
    }

    private void AdjustRoster(Kind kind,bool add)
    {
        if (!CanAdjust(kind,add)) return;
        if (kind==Kind.Infantry) fillRest=false;
        var roster=add ? draft.Roster.Add(kind) : draft.Roster.Remove(kind);
        SetRoster(roster);
    }

    private void SetRoster(ImmutableArray<Kind> roster)
    {
        if (fillRest)
        {
            var specialists=roster.Where(k=>k!=Kind.Infantry).ToArray();
            roster=[..specialists,..Enumerable.Repeat(Kind.Infantry,Platoon.Limit-specialists.Length)];
        }
        draft=draft with { Roster=roster };
        if (selectedPreset!=null && !SameRoster(selectedPreset.Roster,roster)) selectedPreset=null;
        UpdateQuote();
    }

    private void SubmitPlan()
    {
        var source=planSource!;
        string? error=AtSchool ? session.Match.PlanOfficer(Player,source.Id,draft,planIndex) :
            session.Match.FillPlatoon(Player,source.Id,draft);
        RecordInput(view.Tick,AtSchool ? "PlanOfficer" : "FillPlatoon",[source.Id],error ?? "OK",training:true);
        if (error!=null) { plannerMessage=error; return; }
        view=session.View;
        if (AtSchool && planIndex==null)
            firstBatch=Math.Max(0,view.Training[source.Id].Batches.Length-BatchSlots);
        if (!AtSchool && session.Selection.Count>1 && EditingGroup is Platoon group)
            session.Selection.UnionWith(view.Members(group.Number).Select(p=>p.Id));
        Notify(AtSchool ? planIndex==null ? "Offizier bestellt" : "Aufstellung aktualisiert" :
            $"{quote.Volunteers.Length} übernommen   ·   {quote.Count} neu bestellt");
        ClosePlanner();
    }

    private int NamedPreset => platoonBook.Presets.FindIndex(p=>p.Name.Equals(planName.Text.Trim(),StringComparison.OrdinalIgnoreCase));

    private void SavePreset(bool remove=false)
    {
        int index=NamedPreset;
        string name=planName.Text.Trim();
        if (name.Length==0 || name.Any(char.IsControl) || index is >=0 and <PlatoonBook.FirstCustom)
        {
            plannerMessage="Eigene Vorlage benennen · Standardnamen sind reserviert";
            hud.QueueRedraw();
            return;
        }
        var preset=new PlatoonPreset(name,draft.Roster);
        var presets=platoonBook.Presets;
        var previous=index<0 ? null : presets[index];
        if (remove)
        {
            if (index<0) return;
            if (!confirmingDelete) { confirmingDelete=true; return; }
            presets.RemoveAt(index);
        }
        else if (index<0) presets.Add(preset);
        else presets[index]=preset;
        if (!Sounds.IsTest && !platoonBook.Save())
        {
            if (remove) presets.Insert(index,previous!);
            else if (index<0) presets.RemoveAt(presets.Count-1);
            else presets[index]=previous!;
            plannerMessage="Vorlage konnte nicht gespeichert werden";
        }
        else
        {
            planName.Hide();
            selectedPreset=remove ? null : preset;
            plannerMessage=remove ? "Vorlage gelöscht" : "Vorlage gespeichert";
        }
        hud.QueueRedraw();
    }

    private void PlannerInput(InputEvent input)
    {
        if (input is InputEventKey { Pressed:true,Echo:false,Keycode:Key.Escape })
        {
            if (planName.Visible) planName.Hide();
            else if (choosingPreset) choosingPreset=false;
            else ClosePlanner();
            plannerMessage="";
        }
        else if (input is InputEventMouseMotion motion) cursor=motion.Position;
        else if (input is InputEventMouseButton { Pressed:true } click)
        {
            cursor=click.Position;
            if (click.ButtonIndex==MouseButton.Left && !click.CtrlPressed)
            {
                PlannerClick();
                if (!PlannerOpen) dismissedByClick=true;
            }
            else if (choosingPreset && click.ButtonIndex is MouseButton.WheelDown or MouseButton.WheelUp)
                PagePresets(click.ButtonIndex==MouseButton.WheelDown ? 1 : -1);
        }
        else return;
        hud.QueueRedraw();
    }

    private void PagePresets(int direction) =>
        presetOffset=Math.Clamp(presetOffset+direction,0,Math.Max(0,PresetCount-PresetPage));

    private void PlannerClick()
    {
        if (PlanClose.HasPoint(cursor)) { ClosePlanner(); return; }
        if (orphan!=null) { SuccessionClick(orphan); return; }
        if (planName.Visible)
        {
            if (NameCancel.HasPoint(cursor)) { planName.Hide(); plannerMessage=""; }
            else if (NameSave.HasPoint(cursor)) SavePreset();
            else if (NameDelete.HasPoint(cursor) && NamedPreset>=PlatoonBook.FirstCustom) SavePreset(true);
            return;
        }
        if (choosingPreset)
        {
            if (PresetArrow(false).HasPoint(cursor)) { PagePresets(-PresetPage); return; }
            if (PresetArrow(true).HasPoint(cursor)) { PagePresets(PresetPage); return; }
            choosingPreset=false;
            if (NewRoster.HasPoint(cursor))
            {
                selectedPreset=null;
                editingRoster=true;
                fillRest=false;
                SetRoster([]);
                return;
            }
            for (int i=0;i<PresetPage && i+presetOffset<PresetCount;i++)
                if (PresetRow(i).HasPoint(cursor))
                {
                    selectedPreset=PresetAt(i+presetOffset);
                    var roster=selectedPreset.Roster;
                    editingRoster=!roster.IsEmpty;
                    fillRest=roster.Length==Platoon.Limit;
                    SetRoster(roster);
                    return;
                }
            return;
        }
        if (PresetButton.HasPoint(cursor)) { choosingPreset=true; presetOffset=0; return; }
        if (PlanFree.HasPoint(cursor))
        {
            draft=draft with { TakeFree=!draft.TakeFree };
            UpdateQuote();
        }
        else if (PlanSubmit.HasPoint(cursor) && MaySubmit) SubmitPlan();
        else if (editingRoster)
        {
            if (PlanFill.HasPoint(cursor)) { fillRest=!fillRest; SetRoster(draft.Roster); }
            else if (PlanSave.HasPoint(cursor) && !draft.Roster.IsEmpty)
            {
                plannerMessage="";
                confirmingDelete=false;
                planName.Text=platoonBook.Presets.Skip(PlatoonBook.FirstCustom)
                    .FirstOrDefault(p=>p.Name==PresetName)?.Name ?? "";
                planName.Position=NameBox.Position;
                planName.Size=NameBox.Size;
                planName.Show();
                planName.GrabFocus();
                planName.SelectAll();
            }
            else
                for (int i=0;i<PlatoonPlan.Types.Length;i++)
                    foreach (bool plus in new[]{false,true})
                        if (AdjustButton(i,plus).HasPoint(cursor))
                            AdjustRoster(PlatoonPlan.Types[i],plus);
        }
    }
}
