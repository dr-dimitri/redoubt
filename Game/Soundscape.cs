using Godot;
using Redoubt;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class Main
{
    internal SoundBank Sounds { get; init; }=null!;
    private readonly Dictionary<Sound,AudioStreamPlayer> players=[];
    private int heardUntil=-1, nextStep, nextBoom, nextOrder;
    private readonly bool hasOutput=DisplayServer.GetName()!="headless";
    private float tension;
    private readonly float[] intensity=new float[SoundBank.Names.Length];
    internal bool WarningPlaying => players[Sound.Warning].Playing;
    internal bool SoundOpen { get; set; }
    internal event Action? OpenSound;

    private void SetupSounds()
    {
        foreach (var id in Enum.GetValues<Sound>())
        {
            if (id==Sound.Master) continue;
            var channel=new AudioStreamPlayer { Stream=Sounds.Stream(id) };
            players[id]=channel;
            AddChild(channel);
        }
    }

    internal void ResetSounds()
    {
        foreach (var channel in players.Values) channel.Stop();
        Sounds.SilenceVoice();
        heardUntil=-1;
        nextStep=nextBoom=nextOrder=0;
        tension=0;
    }

    private void Cue(Sound id,float strength=1)
    {
        float gain=Sounds.Gain(id)*strength;
        if (!hasOutput || gain<=0 || Stopped) return;
        if (id==Sound.Order && Sounds.Speak()) return;
        var channel=players[id];
        intensity[(int)id]=strength;
        channel.VolumeLinear=gain;
        channel.StreamPaused=false;
        channel.Play();
    }

    private void ConfirmOrder(BattleView after)
    {
        if (view.Tick<nextOrder || view.Own.SequenceEqual(after.Own) && view.Platoons.SequenceEqual(after.Platoons))
            return;
        nextOrder=view.Tick+4;
        Cue(Sound.Order);
    }

    private void Listen(BattleView previous)
    {
        for (int i=0;i<view.Control.Length;i++)
        {
            if (view.Control[i]==Player && previous.Control[i]!=Player) Cue(Sound.Capture);
            if (previous.Control[i]==Player && view.Control[i]!=Player) Cue(Sound.Loss);
        }
        if (view.Tick>=nextBoom && (view.Impacts.Length>0 || view.Explosions.Count>0))
        {
            nextBoom=view.Tick+10;
            Cue(Sound.Distance);
        }
        if (view.Tick<nextStep || camera.Size>=22 || Tactical) return;
        if (!view.Own.Any(p=>p.Kind.GroundTroop() && !p.Underground(view.Tick) && FieldArea.HasPoint(Screen(p.Cell)) &&
            previous.Own.Any(old=>old.Id==p.Id && old.Cell!=p.Cell))) return;
        nextStep=view.Tick+2;
        float close=1-Mathf.SmoothStep(4,22,camera.Size);
        Cue(Sound.Steps,close);
        if (view.Tick%4<2) Cue(Sound.Gear,close);
    }

    private void Mix(float delta)
    {
        if (!hasOutput) return;
        foreach (var (id,channel) in players)
        {
            if (Stopped || Sounds.Gain(id)<=0)
            {
                if (Sounds.Gain(id)<=0) channel.Stop();
                else if (channel.Playing) channel.StreamPaused=true;
                continue;
            }
            if (channel.StreamPaused) channel.StreamPaused=false;
            if (id is not (Sound.Music or Sound.Wind or Sound.Rain))
            {
                if (channel.Playing) channel.VolumeLinear=intensity[(int)id]*Sounds.Gain(id);
                continue;
            }
            float gain=Sounds.Gain(id);
            if (id==Sound.Music)
            {
                bool busy=view.Impacts.Length>0 || view.Captures.Any(c=>c.Contested || c.Claimant==Player.Other());
                tension=Mathf.MoveToward(tension,busy ? 1 : 0,delta*(busy ? .65f : .15f));
                channel.PitchScale=1+.08f*tension;
                gain*=.5f+.5f*tension;
            }
            channel.VolumeLinear=gain;
            if (!channel.Playing) channel.Play();
        }
        if (Stopped)
        {
            if (!SoundOpen) Sounds.SilenceVoice();
            return;
        }
        if (view.Tick>=heardUntil && view.Own.Any(p=>p.WarningUntil>view.Tick && !p.Underground(view.Tick)))
        {
            heardUntil=view.Tick+Battle.WarningTicks;
            Cue(Sound.Warning,.42f);
        }
    }
}
