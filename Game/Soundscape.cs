using Godot;
using Redoubt;
using System;
using System.Linq;

public partial class Main
{
    internal SoundBank Sounds { get; init; }=null!;
    internal bool SoundOpen { get; set; }
    internal event Action? OpenSound;
    private readonly bool hasOutput=DisplayServer.GetName()!="headless";
    private int heardUntil=-1, nextStep, nextGear, nextOrder;
    private float tension;
    private MusicTrack music=null!;

    private void SetupSounds()
    {
        if (!hasOutput) return;
        SetupSpatial();
        music=new MusicTrack();
        AddChild(music.Current);
        AddChild(music.Incoming);
    }

    internal void ResetSounds()
    {
        if (!hasOutput) return;
        foreach (var slot in sources) slot.Player.Stop();
        music.Stop();
        heardUntil=-1;
        nextStep=nextGear=nextOrder=0;
        tension=0;
    }

    private float DistanceToFocus(Cell cell) =>
        (cell.X-focus.X)*(cell.X-focus.X)+(cell.Y-focus.Z)*(cell.Y-focus.Z);

    private static bool MovementOrder(Piece unit,PlatoonOrder? mission,BattleView after)
    {
        if (mission!=null)
            return mission.Task==Mission.Patrol || mission.Task!=Mission.Defend && mission.Goal!=unit.Cell;
        if (unit.Target is not Cell goal || goal==unit.Cell || !unit.Kind.Mobile()) return false;
        if (unit.Assignment is { } order)
            return order.Kind is OrderKind.Advance or OrderKind.Patrol or OrderKind.Retreat
                or OrderKind.Cover or OrderKind.Capture;
        // A right click can also request treatment, repair or an attack.
        return unit.PatientOrder==null && unit.RepairOrder==null && !after.Contacts.Any(p=>p.Occupies(goal)) &&
            (unit.Entering || !after.StandingHouse(goal));
    }

    private void ConfirmOrder(BattleView after)
    {
        if (!hasOutput || Stopped || view.Tick<nextOrder || Sounds.Gain(Sound.Master)<=0 ||
            sources.Any(s=>s.Id is Sound.Order or Sound.Move && s.Player.Playing)) return;
        // The officer can receive a new destination before any individual target changes.
        var platoon=after.Platoons.Except(view.Platoons).FirstOrDefault();
        var changed=platoon?.Leader is int leader ? after.Own.Where(p=>p.Id==leader) : after.Own.Except(view.Own);
        var unit=changed.Where(p=>session.Selection.Contains(p.Id) && !p.Underground(after.Tick))
            .MinBy(p=>DistanceToFocus(p.Cell));
        if (unit==null) return;
        var voice=MovementOrder(unit,platoon?.Order,after) ? Sound.Move : Sound.Order;
        if (Sounds.Gain(voice)<=0) return;
        nextOrder=view.Tick+5;
        EmitAt(voice,unit.Cell);
    }

    private void Listen(BattleView previous)
    {
        if (!hasOutput || Stopped || Sounds.Gain(Sound.Master)<=0) return;
        for (int i=0;i<view.Control.Length;i++)
        {
            if (view.Control[i]==Player && previous.Control[i]!=Player)
                EmitAt(Sound.Capture,Location.Zones[i].Cell);
            if (previous.Control[i]==Player && view.Control[i]!=Player)
                EmitAt(Sound.Loss,Location.Zones[i].Cell);
        }
        ImpactsAt(view,previous);
        if (view.Tick<nextStep || camera.Size>=22 || Tactical) return;
        // A group moving together should not produce dozens of simultaneous steps.
        var movers=view.Own.Where(p=>p.Kind.GroundTroop() && !p.Underground(view.Tick) &&
            previous.Own.Any(old=>old.Id==p.Id && old.Cell!=p.Cell) && FieldArea.HasPoint(Screen(p.Cell)))
            .OrderBy(p=>DistanceToFocus(p.Cell));
        Cell? first=null;
        foreach (var mover in movers)
        {
            var cell=mover.Cell;
            if (first is Cell other && cell.Within(other,3)) continue;
            EmitAt(Sound.Steps,cell);
            if (view.Tick>=nextGear)
            {
                EmitAt(Sound.Gear,cell);
                nextGear=view.Tick+Random.Shared.Next(3,6);
            }
            nextStep=view.Tick+2;
            if (first!=null) break;
            first=cell;
        }
    }

    private void ImpactsAt(BattleView seen,BattleView previous)
    {
        if (Sounds.Gain(Sound.Blast)>0)
            foreach (var cell in seen.BlastSounds(previous).OrderBy(DistanceToFocus).Take(4))
                EmitAt(Sound.Blast,cell);
        if (Sounds.Gain(Sound.Distance)<=0) return;
        // Only locate a muzzle if its crew is visible. An unseen MG
        // retains the anonymous impact sound at the visible target.
        var guns=seen.Own.Concat(seen.Contacts).Where(p=>p.Kind.Outpost() && p.LastAttack==seen.Tick)
            .OrderBy(p=>DistanceToFocus(p.Cell)).Take(2).ToArray();
        foreach (var gun in guns)
            EmitAt(Sound.Distance,gun.Cell,Sounds.Report(gun));
        if (guns.Length==2) return;
        var hits=seen.Impacts.Where(i=>!i.Melee && i.Loss==null &&
            !(i.Kind==Kind.Nest && guns.Any(g=>g.Cell==i.From)) &&
            !seen.Explosions.Any(e=>e.Born==seen.Tick && e.At==i.At)).Select(i=>i.At);
        foreach (var cell in seen.FiringGuns().Concat(hits).Distinct().Where(c=>!guns.Any(g=>g.Cell==c))
                     .OrderBy(DistanceToFocus).Take(2-guns.Length))
            EmitAt(Sound.Distance,cell);
    }

    private void Mix(float delta)
    {
        if (!hasOutput) return;
        bool busy=view.Impacts.Length>0 || view.Captures.Any(c=>c.Contested || c.Claimant==Player.Other());
        if (!Stopped) tension=Mathf.MoveToward(tension,busy ? 1 : 0,delta*(busy ? .65f : .15f));
        UpdateSpatial();
        music.Mix(Sounds,Stopped,.48f+.52f*tension);
        if (Stopped || view.Tick<heardUntil) return;
        var alerted=view.Own.Where(p=>p.WarningUntil>view.Tick && !p.Underground(view.Tick))
            .MinBy(p=>DistanceToFocus(p.Cell));
        if (alerted!=null)
        {
            heardUntil=view.Tick+Battle.WarningTicks;
            EmitAt(Sound.Warning,alerted.Cell);
        }
    }

    // Use audio playback time so pausing also freezes an in-progress crossfade.
    private sealed class MusicTrack
    {
        public AudioStreamPlayer Current=new() { Bus=SoundBank.Bus(Sound.Music) };
        public AudioStreamPlayer Incoming=new() { Bus=SoundBank.Bus(Sound.Music) };
        private const float FadeSeconds=2;

        public void Stop()
        {
            Current.Stop();
            Incoming.Stop();
        }

        public void Mix(SoundBank sounds,bool paused,float gain)
        {
            if (sounds.Gain(Sound.Music)<=0) { Stop(); return; }
            if (Current.StreamPaused!=paused && (Current.Playing || !paused)) Current.StreamPaused=paused;
            if (Incoming.StreamPaused!=paused && (Incoming.Playing || !paused)) Incoming.StreamPaused=paused;
            if (paused) return;
            if (!Current.Playing)
            {
                if (Incoming.Playing) (Current,Incoming)=(Incoming,Current);
                else
                {
                    Current.Stream=sounds.Next(Sound.Music);
                    Current.VolumeLinear=gain;
                    Current.Play();
                }
            }
            float remaining=(float)Current.Stream.GetLength()-Current.GetPlaybackPosition();
            if (remaining<=FadeSeconds && !Incoming.Playing)
            {
                Incoming.Stream=sounds.Next(Sound.Music);
                Incoming.VolumeDb=-80;
                Incoming.Play();
            }
            float angle=Mathf.Clamp(1-remaining/FadeSeconds,0,1)*Mathf.Pi*.5f;
            Current.VolumeLinear=Math.Max(.00001f,gain*Mathf.Cos(angle));
            if (Incoming.Playing) Incoming.VolumeLinear=Math.Max(.00001f,gain*Mathf.Sin(angle));
        }
    }
}
