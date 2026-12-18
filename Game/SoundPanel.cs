using Godot;
using System;

public partial class Lobby
{
    private readonly SoundBank sounds=new();
    private readonly ColorRect soundShade=new() { Color=new("071110e8"),Visible=false };
    private readonly AudioStreamPlayer sample=new();
    private readonly Label soundHint=new();
    private readonly CheckBox[] switches=new CheckBox[SoundBank.Names.Length];
    private readonly HSlider[] faders=new HSlider[SoundBank.Names.Length];
    private readonly Button[] auditions=new Button[SoundBank.Names.Length];
    private Control? previousFocus;
    private Button soundDone=null!;
    private Sound? audition;
    private double sampleLeft;
    private bool resumeAfterSound, soundSaveFailed;

    private void SetupSound()
    {
        if (!sounds.IsTest) sounds.Load();
        sounds.Prepare();
        sounds.ApplyMix();
        // Catch overlapping peaks without raising the level of quiet effects.
        AudioServer.AddBusEffect(0,new AudioEffectHardLimiter { CeilingDb=-1 });
        var sound=Choice("Ton    F4",322,24,124,ToggleSound);
        sound.AddThemeStyleboxOverride("normal",Box(ink));
        var layer=new CanvasLayer { Layer=22 };
        GetParent().CallDeferred(Node.MethodName.AddChild,layer);
        layer.AddChild(soundShade);
        layer.AddChild(sample);
        soundShade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var sheet=new Panel();
        soundShade.AddChild(sheet);
        sheet.SetAnchorsAndOffsetsPreset(LayoutPreset.Center);
        sheet.OffsetLeft=-405; sheet.OffsetRight=405;
        const int firstRow=133, rowHeight=39, masterGap=18;
        int height=firstRow+switches.Length*rowHeight+masterGap+56;
        sheet.OffsetTop=-height/2f; sheet.OffsetBottom=height/2f;
        sheet.AddThemeStyleboxOverride("panel",Box(ink,1));
        void Caption(string value,int x,int y,int size,Color color)
        {
            var label=new Label { Text=value, Position=new(x,y) };
            label.AddThemeFontSizeOverride("font_size",size);
            label.AddThemeColorOverride("font_color",color);
            sheet.AddChild(label);
        }
        Caption("REDOUBT     /     EINSTELLUNGEN",37,22,14,accent);
        Caption("Ton und Lautstärke",36,46,28,light);
        Caption("Einzeln abschalten oder die Lautstärke anpassen. Die Regler behalten ihren Wert.",38,95,16,paper);
        soundDone=new Button { Text="Fertig    Esc",Position=new(607,37),Size=new(161,44) };
        soundDone.AddThemeStyleboxOverride("normal",Box(accent));
        soundDone.AddThemeColorOverride("font_color",ink);
        soundDone.AddThemeColorOverride("font_focus_color",ink);
        soundDone.Pressed+=ToggleSound;
        sheet.AddChild(soundDone);
        Control previous=soundDone;
        void Link(Control next)
        {
            previous.FocusNext=previous.GetPathTo(next);
            next.FocusPrevious=next.GetPathTo(previous);
            previous=next;
        }
        foreach (var id in Enum.GetValues<Sound>())
        {
            int i=(int)id;
            int y=firstRow+i*rowHeight+(i>0 ? masterGap : 0);
            var check=switches[i]=new CheckBox { Text=SoundBank.Names[i], ButtonPressed=sounds.Enabled[i],
                Position=new(33,y), Size=new(254,rowHeight) };
            var slider=faders[i]=new HSlider { Position=new(309,y+6),Size=new(258,27),
                MinValue=0,MaxValue=100,Step=1,Value=sounds.Levels[i],TooltipText=SoundBank.Names[i] };
            var value=new Label { Position=new(573,y+7),Size=new(70,24),HorizontalAlignment=HorizontalAlignment.Right };
            var button=auditions[i]=new Button { Text="Anhören",Position=new(663,y+1),Size=new(106,37),Visible=i>0 };
            sheet.AddChild(check);
            sheet.AddChild(slider);
            sheet.AddChild(value);
            sheet.AddChild(button);
            Link(check);
            Link(slider);
            if (i>0) Link(button);
            check.AddThemeColorOverride("font_color",i==0 ? accent : light);
            button.AddThemeStyleboxOverride("normal",Box(new Color("405452")));
            void RefreshRow()
            {
                value.Text=$"{sounds.Levels[i]} %";
                value.Modulate=sounds.Enabled[i] ? light : new("879594");
            }
            RefreshRow();
            check.Toggled+=enabled=>{sounds.Enabled[i]=enabled; RefreshRow(); ApplySound();};
            slider.ValueChanged+=level=>{sounds.Levels[i]=(int)level; RefreshRow(); ApplySound();};
            button.Pressed+=()=>PlaySample(id);
        }
        Link(soundDone);
        sheet.AddChild(new ColorRect { Color=new("657064"),Position=new(38,firstRow+rowHeight+masterGap/2),Size=new(730,1) });
        soundHint.Position=new(38,height-53);
        soundHint.AddThemeColorOverride("font_color",paper);
        sheet.AddChild(soundHint);
    }

    private void ApplySound()
    {
        sounds.ApplyMix();
        foreach (var id in Enum.GetValues<Sound>())
            auditions[(int)id].Disabled=sounds.Gain(id)==0;
        if (audition is Sound active && sounds.Gain(active)<=0) StopSample();
        soundHint.Text=sounds.Gain(Sound.Master)==0 ? "Gesamter Ton aus" :
            "Erneut auf „Anhören“ klicken, um eine andere Aufnahme zu hören.";
    }

    private void StopSample()
    {
        sample.Stop();
        audition=null;
    }

    private void PlaySample(Sound id)
    {
        StopSample();
        if (sounds.Gain(id)<=0) return;
        audition=id;
        sampleLeft=3;
        sample.Stream=sounds.Sample(id);
        sample.Bus=SoundBank.Bus(id);
        sample.Play();
    }

    private void ToggleSound()
    {
        StopSample();
        if (soundShade.Visible)
        {
            if (!sounds.Save() && !soundSaveFailed)
            {
                soundSaveFailed=true;
                soundHint.Text="Speichern fehlgeschlagen. Esc schließt ohne dauerhafte Änderung.";
                return;
            }
            soundSaveFailed=false;
            soundShade.Hide();
            if (game!=null)
            {
                game.SoundOpen=false;
                if (resumeAfterSound) game.Current.Match.Paused=false;
            }
            if (previousFocus!=null && IsInstanceValid(previousFocus) && previousFocus.IsVisibleInTree()) previousFocus.GrabFocus();
            return;
        }
        previousFocus=GetViewport().GuiGetFocusOwner();
        resumeAfterSound = game is { Connection:null } && !game.Current.Match.Paused && !game.Current.Ended;
        if (game!=null)
        {
            game.PrepareHelp();
            game.SoundOpen=true;
            if (resumeAfterSound) game.Current.Match.Paused=true;
        }
        ApplySound();
        soundShade.Show();
        soundDone.GrabFocus();
    }

    private bool HandleSound(InputEvent input)
    {
        if (input is InputEventKey { Pressed:true,Echo:false } key &&
            (key.Keycode==Key.F4 && !key.AltPressed && !key.MetaPressed && !reference.Visible ||
            soundShade.Visible && key.Keycode==Key.Escape))
        {
            ToggleSound();
            GetViewport().SetInputAsHandled();
            return true;
        }
        return soundShade.Visible;
    }
}
