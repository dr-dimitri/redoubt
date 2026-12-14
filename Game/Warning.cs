using Godot;
using Redoubt;
using System;
using System.Linq;

public partial class Main
{
    private readonly AudioStreamPlayer warning = new() { VolumeDb=-13 };
    private int heardUntil = -1;
    internal bool WarningPlaying => warning.Playing;

    private void SetupWarning()
    {
        // Original wind noise and a descending tone, one cue per warning
        // window even if several squads hear the same incoming shot.
        const int rate = 22050;
        int length = rate*Battle.WarningTicks/Battle.TicksPerSecond;
        var data = new byte[length*2];
        var random = new Random(1916);
        float phase = 0, wind = 0;
        for (int i=0;i<length;i++)
        {
            float t = i/(float)length;
            phase += Mathf.Tau*(1240-830*t*t+16*MathF.Sin(t*20))/rate;
            wind = .88f*wind + .12f*(random.NextSingle()*2-1);
            float envelope = Mathf.SmoothStep(0,.17f,t)*(1-Mathf.SmoothStep(.84f,1,t));
            float sample = envelope*((.13f+.27f*t)*MathF.Sin(phase)+(.34f+.85f*t)*wind);
            short value = (short)(Math.Clamp(sample,-1,1)*32000);
            data[i*2] = (byte)value;
            data[i*2+1] = (byte)(value>>8);
        }
        warning.Stream = new AudioStreamWav { MixRate=rate, Format=AudioStreamWav.FormatEnum.Format16Bits, Data=data };
        AddChild(warning);
    }

    private void UpdateWarning()
    {
        warning.StreamPaused = Stopped;
        if (Stopped || view.Tick<heardUntil)
            return;
        if (view.Own.Any(p=>p.WarningUntil > view.Tick && !p.Underground(view.Tick)))
        {
            heardUntil = view.Tick+Battle.WarningTicks;
            warning.Play();
        }
    }
}
