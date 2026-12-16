using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

internal enum Sound { Master, Wind, Rain, Distance, Steps, Gear, Order, Capture, Loss, Warning, Music }

internal sealed partial class SoundBank
{
    internal static readonly string[] Names=["Gesamtlautstärke","Wind","Regen","Fernes Gefecht",
        "Schritte","Ausrüstung in Bewegung","Befehlsbestätigung","Abschnitt erobert","Abschnitt verloren",
        "Warnsignal","Musik"];
    internal readonly int[] Levels=[80,34,18,37,48,30,58,56,56,75,29];
    internal readonly bool[] Enabled=Enumerable.Repeat(true,Names.Length).ToArray();
    private readonly Dictionary<Sound,AudioStreamWav> streams=[];
    private string? voice;
    internal bool Speaking { get; private set; }
    internal bool GermanVoice => !string.IsNullOrEmpty(voice);
    internal bool IsTest { get; }=OS.GetCmdlineUserArgs().Any(a=>a is "--abnahme" or "--bedienung" or
        "--sommetest" or "--spiele" or "--pakettest" or "--benchmark" or "--uebungskarten" or "--la-boisselle" or "--ki-test");
    private string FileName => IsTest ? "user://ton-test.cfg" : "user://ton.cfg";

    internal void Load()
    {
        using var config=new ConfigFile();
        if (config.Load(FileName)!=Error.Ok) return;
        foreach (var id in Enum.GetValues<Sound>())
        {
            Enabled[(int)id]=config.GetValue(id.ToString(),"aktiv",true).AsBool();
            Levels[(int)id]=Math.Clamp(config.GetValue(id.ToString(),"pegel",Levels[(int)id]).AsInt32(),0,100);
        }
    }

    internal bool Save()
    {
        using var config=new ConfigFile();
        foreach (var id in Enum.GetValues<Sound>())
        {
            config.SetValue(id.ToString(),"aktiv",Enabled[(int)id]);
            config.SetValue(id.ToString(),"pegel",Levels[(int)id]);
        }
        return config.Save(FileName)==Error.Ok;
    }

    internal float Gain(Sound id) => Enabled[0] && Enabled[(int)id] ?
        Levels[0]*.01f*(id==Sound.Master ? 1f : Levels[(int)id]*.01f) : 0;

    internal void FindVoice() => voice=DisplayServer.TtsGetVoicesForLanguage("de").FirstOrDefault();

    internal bool Speak()
    {
        if (IsTest || !GermanVoice) return false;
        int volume=(int)Math.Round(100*Gain(Sound.Order));
        if (volume>0)
        {
            Speaking=true;
            DisplayServer.TtsSpeak("Verstanden.",voice!,volume,.94f,1.08f,1L,true);
        }
        return true;
    }

    internal void SilenceVoice()
    {
        if (Speaking) DisplayServer.TtsStop();
        Speaking=false;
    }

    // Original mono PCM at 22.05 kHz. Only the sound generator uses this
    // seed. Store the finished loops once, independently of match restarts.
    private const int Rate=22050;
    internal AudioStreamWav Stream(Sound id)
    {
        if (streams.TryGetValue(id,out var stream)) return stream;
        if (id==Sound.Warning) return streams[id]=WarningClip();
        bool loop=id is Sound.Wind or Sound.Rain or Sound.Music;
        float seconds=id switch
        {
            Sound.Music=>24, Sound.Wind=>12, Sound.Rain=>8, Sound.Distance=>2.8f,
            Sound.Steps=>.42f, Sound.Gear=>.54f, _=>.8f
        };
        int samples=(int)(seconds*Rate);
        var data=new byte[samples*2];
        var random=new Random(1916+(int)id);
        float low=0, mid=0, drops=0;
        static float Tone(float t,float hz) => MathF.Sin(MathF.Tau*t*hz);
        static float Chime(float t,float hz) => t<0 ? 0 :
            MathF.Min(t*90,1)*MathF.Exp(-6*t)*(.52f*Tone(t,hz)+.11f*Tone(t,hz*2.01f));
        ReadOnlySpan<float> bass=[110,87.31f,130.81f,98,110,87.31f,73.42f,82.41f];
        ReadOnlySpan<float> notes=[329.63f,293.66f,261.63f,196,220,261.63f,293.66f,246.94f];
        for (int i=0;i<samples;i++)
        {
            float t=(float)i/Rate;
            float noise=random.NextSingle()*2-1;
            low+=(noise-low)*.026f;
            mid+=(noise-mid)*.21f;
            float a;
            if (id==Sound.Music)
            {
                int bar=(int)(t/3);
                float beat=t%3, root=bass[bar];
                float bow=MathF.Sin(MathF.PI*beat/3);
                a=bow*(.205f*Tone(beat,root)+.082f*Tone(beat,root*2.004f)+.095f*Tone(beat,root*1.5f))
                    +.32f*Chime(beat-.35f,notes[bar])+.13f*Chime(beat-1.86f,notes[bar]*1.5f);
            }
            else
            {
                drops=random.NextSingle()<.003f ? 1 : drops*.991f;
                a=id switch
                {
                    Sound.Wind=>low*(1.2f+.42f*Tone(t,.25f)+.30f*Tone(t,.417f)),
                    Sound.Rain=>(noise-mid)*(.11f+drops*.19f)+mid*.24f,
                    Sound.Distance=>MathF.Exp(-1.6f*t)*(low*3.1f+.24f*Tone(t,63-4*t)),
                    Sound.Steps=>MathF.Exp(-15*t)*(.35f*Tone(t,103-65*t)+mid*1.4f),
                    Sound.Gear=>MathF.Exp(-8*t)*(mid*.58f+noise*.08f)+.24f*Chime(t-.08f,1300),
                    Sound.Capture=>Chime(t,392)+Chime(t-.16f,587.33f),
                    Sound.Loss=>Chime(t,329.63f)+Chime(t-.19f,220),
                    _=>Chime(t,512)+.7f*Chime(t-.095f,683)
                };
            }
            float fade=Math.Min(1,Math.Min(t,seconds-t)*(loop ? 5 : 160));
            short value=(short)(Math.Clamp(a*fade,-1,1)*30000);
            data[i*2]=(byte)value;
            data[i*2+1]=(byte)(value>>8);
        }
        return streams[id]=new AudioStreamWav { MixRate=Rate, Format=AudioStreamWav.FormatEnum.Format16Bits,
            Data=data, LoopEnd=samples, LoopMode=loop ? AudioStreamWav.LoopModeEnum.Forward : AudioStreamWav.LoopModeEnum.Disabled };
    }
}
