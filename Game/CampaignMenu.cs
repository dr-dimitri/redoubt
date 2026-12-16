using Godot;
using Redoubt;
using System;
using System.Linq;

public partial class Lobby
{
    private bool campaign, moving;
    private int missionIndex;
    private CampaignMission Stage => CampaignMission.All[missionIndex];
    private readonly Button[] chapters=new Button[CampaignMission.All.Count];
    private readonly int[] stars=new int[CampaignMission.All.Count];
    private int Unlocked => Math.Min(stars.TakeWhile(n=>n>0).Count(),stars.Length-1);
    private string CampaignFile => sounds.IsTest
        ? "user://somme-test.cfg" : "user://somme.cfg";
    private Texture2D ChapterPreview => Stage.Id switch
    {
        Chapter.Beaumont => trenchPreviews[0], Chapter.Pozieres => trenchPreviews[1],
        Chapter.LaBoisselle => previews[2], Chapter.Longueval => previews[3], _ => previews[4]
    };
    private void SetupCampaign()
    {
        if (!sounds.IsTest) ReadCampaign();
        for (int i=0;i<chapters.Length;i++)
        {
            int index=i;
            var button=Choice("",46,200+55*i,526,()=>{missionIndex=index; Refresh();});
            button.AddThemeColorOverride("font_disabled_color",new Color("606966"));
            button.AddThemeStyleboxOverride("disabled",Box(new Color("ccc2a8")));
            chapters[i]=button;
        }
    }

    private void ReadCampaign()
    {
        using var config=new ConfigFile();
        if (config.Load(CampaignFile)!=Error.Ok) return;
        foreach (var m in CampaignMission.All)
            stars[(int)m.Id]=Math.Clamp(config.GetValue("Sterne",m.Id.ToString(),0).AsInt32(),0,3);
    }

    private string SaveCampaign(CampaignRun run)
    {
        int i=(int)run.Mission.Id;
        stars[i]=Math.Max(run.Stars,stars[i]);
        using var config=new ConfigFile();
        foreach (var m in CampaignMission.All)
            config.SetValue("Sterne",m.Id.ToString(),stars[(int)m.Id]);
        return config.Save(CampaignFile)==Error.Ok ?
            $"Bestwert {stars[i]}/3   ·   Kampagne {stars.Sum()}/15 Sterne" : "Fortschritt nur für diese Sitzung gespeichert";
    }

    private void RefreshCampaign()
    {
        foreach (var b in levels) b.Disabled=campaign && !Stage.Opponent;
        for (int i=0;i<chapters.Length;i++)
        {
            var b=chapters[i];
            b.Visible=campaign;
            if (!campaign) continue;
            b.Disabled=i>Unlocked;
            string state=b.Disabled ? "Gesperrt" : stars[i]>0 ? $"{stars[i]}/3 Sterne" : "Offen";
            b.Text=$"{i+1:00}      {CampaignMission.All[i].Map.Name}      ·      {state}";
        }
        if (campaign) Highlight(chapters,missionIndex);
    }

    private void PaintCampaign()
    {
        panel.DrawRect(new Rect2(0,0,610,638),paper);
        Label("KAMPAGNE    /    FÜNF SCHAUPLÄTZE",46,178,16,ink,true);
        Label($"{stars.Sum()} / 15 Sterne",435,178,17,ink,true);
        Label("Zusatzsterne bei einem Sieg",46,501,20,ink,true);
        Label("01     "+Stage.SpeedGoal,46,536,17,ink);
        Label("02     "+Stage.Bonus,46,566,17,ink);
        Label("Die Reihenfolge folgt dem Spielverlauf. Jede Mission startet neu.",46,614,15,ink);
    }
}
