using Godot;
using Redoubt;
using System;
using System.Linq;
using System.Threading.Tasks;

// Run from --sommetest with simulation processing suspended. Capture only
// the game's mixer output. No microphone or system volume changes.
public partial class Main
{
    internal bool PlayingAt(Sound id,Cell at) => sources.Any(s=>s.Id==id && s.Player.Playing &&
        s.Player.Position.X==at.X && s.Player.Position.Z==at.Y);

    // The front test has selected a single squad and stopped the simulation clock.
    internal void CheckOrderVoices(Piece own)
    {
        var goal=Location.Zones[1].Cell;
        void Order(OrderKind kind,Cell? point=null,Cell? end=null)
        {
            IssueOrder([own.Id],kind,point:point,end:end);
            view=session.View;
        }

        void Expect(Sound? expected)
        {
            var playing=sources.SingleOrDefault(s=>s.Player.Playing);
            if (playing?.Id!=expected || playing!=null && (playing.Player.Position.X!=own.Cell.X ||
                playing.Player.Position.Z!=own.Cell.Y || playing.Player.PitchScale!=1 ||
                playing.Player.Bus!=SoundBank.Bus(playing.Id)))
                throw new Exception($"Stimme · erwartet {expected}, gehört {playing?.Id}");
        }

        ResetSounds();
        GiveOrder(new Cell(-1,-1));
        Expect(null);
        GiveOrder(goal);
        Expect(Sound.Move);
        nextOrder=0;
        Order(OrderKind.Stop);
        Expect(Sound.Move); // No second voice over a call already in progress.
        ResetSounds();
        Sounds.Enabled[(int)Sound.Move]=false;
        GiveOrder(goal);
        Expect(null);
        Order(OrderKind.Hold);
        Expect(Sound.Order);
        ResetSounds();
        Sounds.Enabled[(int)Sound.Move]=true;
        Sounds.Enabled[(int)Sound.Order]=false;
        Order(OrderKind.Advance,goal);
        Expect(Sound.Move);
        ResetSounds();
        Order(OrderKind.Patrol,goal,own.Cell);
        Expect(Sound.Move);
        ResetSounds();
        Order(OrderKind.Stop);
        Expect(null);
        Sounds.Enabled[(int)Sound.Order]=true;
        GD.Print("STIMMEN OK · Ziel, Halt, Stellung, Vorrücken, Patrouille, getrennte Schalter und Sprechpause");
    }

    internal async Task CheckSpatialAudio()
    {
        static void Check(bool ok,string detail)
        {
            if (!ok) throw new Exception($"Raumklang · {detail}");
        }
        var original=(focus,camera.Size,yaw,overhead);
        var tap=new AudioEffectCapture { BufferLength=2 };
        int index=AudioServer.GetBusEffectCount(0);
        AudioServer.AddBusEffect(0,tap);
        async Task Wait(double seconds) =>
            await ToSignal(GetTree().CreateTimer(seconds),SceneTreeTimer.SignalName.Timeout);
        async Task<Vector2> Measure()
        {
            tap.ClearBuffer();
            await Wait(.32);
            var buffer=tap.GetBuffer(tap.GetFramesAvailable());
            Check(buffer.Length>1000,"Keine Audiodaten");
            var sum=Vector2.Zero;
            foreach (var frame in buffer) sum+=frame*frame;
            return new(Mathf.Sqrt(sum.X/buffer.Length),Mathf.Sqrt(sum.Y/buffer.Length));
        }
        try
        {
            ResetSounds();
            var center=new Cell(view.Board.Width/2,view.Board.Height/2);
            var toRight=center with { X=center.X+6 };
            var toLeft=center with { X=center.X-6 };
            foreach (var side in Enum.GetValues<Redoubt.Side>())
            foreach (var kind in Positions.Where(k=>k.Outpost()))
            {
                var crew=new Piece(50,side,kind,toLeft,kind.Info().Health,LastAttack:view.Tick);
                var firing=view with { Own=side==Player ? [crew] : [], Contacts=side!=Player ? [crew] : [],
                    Impacts=kind==Kind.Nest ? [new(toLeft,center,kind,false)] : [] };
                ImpactsAt(firing,view);
                var source=sources.Single(s=>s.Player.Playing);
                Check(source.Id==Sound.Distance && source.Player.Stream.ResourcePath.EndsWith($"/{kind}{side}.wav") &&
                    PlayingAt(Sound.Distance,toLeft),$"Abschuss · {kind} {side}");
                source.Player.Stop();
            }
            yaw=0;
            camera.Size=12;
            focus=new(center.X,0,center.Y);
            Aim();
            await Wait(.15);
            Check(listener!.IsCurrent() && Screen(toRight).X>FieldArea.GetCenter().X,"Hörpunkt rechts");
            var blast=new Explosion(toRight,Kind.Field,view.Tick,1,toRight);
            var seen=view with { Explosions=[blast],Impacts=[new(center,toRight,Kind.Field,false)] };
            ImpactsAt(seen,view);
            var active=sources.Single(s=>s.Player.Playing);
            Check(active.Id==Sound.Blast && active.Player.Position.X==toRight.X,"Ein Ton am Ziel");
            var right=await Measure();
            ImpactsAt(seen with { Tick=view.Tick+1,Impacts=[] },seen);
            Check(sources.Count(s=>s.Player.Playing)==1,"Kein neuer Ton aus Rauch");
            active.Player.Stop();
            int level=Sounds.Levels[(int)Sound.Blast];
            Sounds.Levels[(int)Sound.Blast]=level/2;
            Sounds.ApplyMix();
            await Wait(.11);
            active.Player.Play();
            var quiet=await Measure();
            float ratio=quiet.Length()/right.Length();
            Check(ratio is >.39f and <.61f,$"Halbe Lautstärke {ratio}");
            active.Player.Stop();
            Sounds.Levels[(int)Sound.Blast]=level;
            Sounds.ApplyMix();
            RotateMap(Mathf.Pi);
            await Wait(.12);
            Check(Screen(toRight).X<FieldArea.GetCenter().X,"Tonquelle nach Drehung links");
            active.Player.Play();
            var left=await Measure();
            active.Player.Stop();
            GD.Print($"STEREO L/R · rechts {right} · gedreht {left}");
            Check(right.Y>right.X*1.35 && left.X>left.Y*1.35,"Kameradrehung");
            overhead=true;
            yaw=0;
            Aim();
            await Wait(.12);
            active.Player.Play();
            var top=await Measure();
            Check(top.Y>top.X*1.35,"Draufsicht");
            active.Player.Stop();
            camera.Size=overview;
            Aim();
            await Wait(.12);
            active.Player.Play();
            var far=await Measure();
            GD.Print($"ENTFERNUNG · nah {top.Length():0.00000} · fern {far.Length():0.00000}");
            Check(far.Length()<top.Length()*.9f && far.Length()>0,"Abstand und Zoom");
            EmitAt(Sound.Blast,toLeft);
            Check(sources.Count(s=>s.Id==Sound.Blast && s.Player.Playing)==2,"Zwei Quellen");
            session.Match.Paused=true;
            UpdateSpatial();
            Check(active.Player.StreamPaused,"Pause");
            session.Match.Paused=false;
            UpdateSpatial();
            Check(!active.Player.StreamPaused,"Fortsetzen");
            Sounds.Enabled[(int)Sound.Blast]=false;
            UpdateSpatial();
            Check(sources.All(s=>!s.Player.Playing),"Abschalten während eines Klangs");
            Sounds.Enabled[(int)Sound.Blast]=true;
            EmitAt(Sound.Steps,center);
            EmitAt(Sound.Gear,center);
            Check(sources.Count(s=>s.Player.Playing)==2,"Schritte und Ausrüstung");
            Sounds.Enabled[(int)Sound.Gear]=false;
            UpdateSpatial();
            Check(sources.Single(s=>s.Player.Playing).Id==Sound.Steps,"Nur Ausrüstung aus");
            Sounds.Enabled[(int)Sound.Gear]=true;
            Sounds.Enabled[0]=false;
            UpdateSpatial();
            Check(sources.All(s=>!s.Player.Playing),"Gesamt aus");
            Sounds.Enabled[0]=true;
            music.Mix(Sounds,false,1);
            await Wait(.08);
            music.Current.Seek((float)music.Current.Stream.GetLength()-1);
            await Wait(.12);
            music.Mix(Sounds,false,1);
            Check(music.Current.Playing && music.Incoming.Playing &&
                music.Current.Stream!=music.Incoming.Stream,"Überblendung");
            music.Mix(Sounds,true,1);
            Check(music.Current.StreamPaused && music.Incoming.StreamPaused,"Überblendung pausiert");
            music.Mix(Sounds,false,1);
            Check(!music.Current.StreamPaused && !music.Incoming.StreamPaused,"Überblendung läuft");
            ResetSounds();
            Check(!music.Current.Playing && !music.Incoming.Playing,"Neustart");
            GD.Print("RAUMKLANG OK");
            var args=OS.GetCmdlineUserArgs();
            if (args.Contains("--hoerprobe") &&
                args.FirstOrDefault(a=>a.StartsWith("--aufnahme=")) is string output)
            {
                camera.Size=12;
                overhead=false;
                Aim();
                await Wait(.15);
                await SoundExample(output.Split('=',2)[1],toRight,toLeft,center);
            }
        }
        finally
        {
            AudioServer.RemoveBusEffect(0,index);
            ResetSounds();
            (focus,camera.Size,yaw,overhead)=original;
            ResizeCamera();
        }
    }

    private async Task SoundExample(string folder,Cell right,Cell left,Cell center)
    {
        int index=AudioServer.GetBusEffectCount(0);
        using var recording=new AudioEffectRecord();
        AudioServer.AddBusEffect(0,recording);
        async Task Wait(double seconds) =>
            await ToSignal(GetTree().CreateTimer(seconds),SceneTreeTimer.SignalName.Timeout);
        try
        {
            recording.SetRecordingActive(true);
            await Wait(.18);
            EmitAt(Sound.Blast,right);
            await Wait(2.6);
            EmitAt(Sound.Blast,left);
            await Wait(2.9);
            EmitAt(Sound.Move,center);
            await Wait(1.34);
            for (int i=-3;i<=3;i++)
            {
                var cell=center with { X=center.X+i };
                EmitAt(Sound.Steps,cell);
                if (i%2==0) EmitAt(Sound.Gear,cell);
                await Wait(i%2==0 ? .414 : .468);
            }
            EmitAt(Sound.Order,center);
            await Wait(1.5);
            recording.SetRecordingActive(false);
            using var clip=recording.GetRecording();
            if (clip==null || !clip.Stereo || clip.SaveToWav($"{folder}/Raumklang.wav")!=Error.Ok)
                throw new Exception("Stereo-Hörprobe fehlt");
        }
        finally
        {
            AudioServer.RemoveBusEffect(0,index);
        }
    }
}
