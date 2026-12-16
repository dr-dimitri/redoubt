using Godot;
using Redoubt;
using System;
using System.Linq;
using System.Threading.Tasks;
using Side = Redoubt.Side;

public partial class Lobby
{
    // Use real viewport input and separate settings files. The check never
    // unlocks a mission or changes audio preferences in a player's profile.
    private async Task CheckSomme()
    {
        try
        {
            await CheckStartSize();
            if (OS.GetCmdlineUserArgs().Contains("--klein")) await TestWindow();
            void Hit(Control control) => Click(control.GetGlobalRect().GetCenter());
            void Motion(Vector2 pos)
            {
                using var input=new InputEventMouseMotion { Position=pos,GlobalPosition=pos };
                GetViewport().PushInput(input,true);
            }
            void Tab(bool down)
            {
                using var input=new InputEventKey { Pressed=down,Keycode=Key.Tab };
                GetViewport().PushInput(input,true);
            }
            async Task<Main> Open()
            {
                Hit(start);
                await Frame();
                var active=game!;
                active.SetProcess(false);
                Press(Key.Enter);
                Require(!active.Current.Match.Paused,"Losspielen");
                await Drawn();
                return active;
            }
            await Capture("Start");
            Press(Key.F4);
            await Drawn();
            Require(soundShade.Visible,"F4 im Menü");
            await Capture("Ton");
            foreach (var id in Enum.GetValues<Sound>())
            {
                int i=(int)id;
                Hit(switches[i]);
                Require(!sounds.Enabled[i] && sounds.Gain(id)==0,"Stumm "+id);
                Hit(switches[i]);
                faders[i].Value=50+i;
                if (i==0) continue;
                Require(Math.Abs(sounds.Gain(id)-.5f*(50+i)/100)<.001f,"Mischung "+id);
                Hit(auditions[i]);
                Require(sample.Playing && sample.Stream!=null,"Anhören "+id);
                var firstTake=sample.Stream;
                Hit(auditions[i]);
                Require(sample.Playing && firstTake!=sample.Stream,"Andere Hörprobe "+id);
                Hit(switches[i]);
                Require(!sample.Playing && sounds.Gain(Sound.Master)>0,"Stopp "+id);
                if (id!=Sound.Loss) Hit(switches[i]);
            }
            Hit(switches[0]);
            Require(Enum.GetValues<Sound>().All(id=>sounds.Gain(id)==0),"Gesamt aus");
            Hit(switches[0]);
            Press(Key.Escape);
            var saved=new SoundBank();
            saved.Load();
            // Start the shuffle check on a fresh cycle, independent of auditions.
            saved.Prepare();
            Require(saved.Levels.SequenceEqual(sounds.Levels) && saved.Enabled.SequenceEqual(sounds.Enabled),"Ton gespeichert");
            // Older profiles shared one setting for each pair of effects.
            using (var old=new ConfigFile())
            {
                old.SetValue("Wind","pegel",97);
                old.SetValue("Rain","aktiv",false);
                old.SetValue("Distance","aktiv",false);
                old.SetValue("Distance","pegel",23);
                old.SetValue("Order","aktiv",false);
                old.SetValue("Order","pegel",37);
                Require(old.Save("user://ton-test.cfg")==Error.Ok,"Alte Einstellungen");
                var imported=new SoundBank();
                imported.Load();
                Require(imported.Gain(Sound.Blast)==0 && imported.Levels[(int)Sound.Blast]==23 &&
                    imported.Gain(Sound.Steps)>0,"Stumm beim Umstieg");
                Require(!imported.Enabled[(int)Sound.Move] && imported.Levels[(int)Sound.Move]==37,
                    "Bewegungsrufe übernehmen die bisherige Stimmeinstellung");
                Require(sounds.Save(),"Testmischung wiederherstellen");
            }
            Require(SoundBank.Count(Sound.Order)==5 && SoundBank.Count(Sound.Move)==6,"Anzahl der Stimmen");
            foreach (var id in Enum.GetValues<Sound>().Where(id=>id!=Sound.Master))
            foreach (char ground in id==Sound.Steps ? ".=~" : ".")
            {
                AudioStream? last=null;
                for (int cycle=0;cycle<4;cycle++)
                {
                    var cycleFiles=new System.Collections.Generic.HashSet<AudioStream>();
                    for (int n=0;n<SoundBank.Count(id);n++)
                    {
                        var clip=saved.Next(id,ground);
                        Require(last!=clip && cycleFiles.Add(clip),"Wiederholung "+clip.ResourcePath);
                        if (id==Sound.Steps)
                            Require(clip.ResourcePath.Contains(SoundBank.Surface(ground)),"Untergrund "+ground);
                        if (id is Sound.Order or Sound.Move)
                            Require(clip is AudioStreamWav { MixRate:44100, Format:AudioStreamWav.FormatEnum.Format16Bits }
                                && clip.GetLength() is >.5 and <1.3,"Sprachaufnahme "+clip.ResourcePath);
                        last=clip;
                    }
                }
            }
            GD.Print("TON OK · Lautstärke, Schalter und wechselnde Aufnahmen");
            Hit(modes[3]);
            Hit(levels[0]);
            Hit(autonomy[0]);
            await Capture("Front-Menü");
            var front=await Open();
            await front.CheckSpatialAudio();
            var own=front.Current.View.Own.First(p=>p.Kind==Kind.Infantry);
            Click(front.Marker(own));
            Motion(front.MapBadge(1));
            await Drawn();
            Require(front.Walk is { Ticks:>0 } && front.Current.View.Own.Contains(own),"Weg ohne Auftrag");
            await Capture("Weg");
            front.CheckOrderVoices(own);
            Click(front.ZoneBadge(1),MouseButton.Right);
            Require(front.Current.View.Own.Single(p=>p.Id==own.Id).Assignment!=null,"Bestätigung");
            Press(Key.F4);
            Require(front.Current.Match.Paused && soundShade.Visible,"Ton hält Spiel an");
            Press(Key.Escape);
            Require(!front.Current.Match.Paused,"Ton setzt Spiel fort");
            front._Process(60);
            Require(front.Current.View.Front is { Next:0,Round:1 },"Vorankündigung");
            await Capture("Wechsel");
            front._Process(15);
            Require(front.Current.View.Front is { Round:2,Active:0 },"Zielwechsel");
            for (int i=0;i<5 && !front.Current.Ended;i++) front._Process(75);
            Require(front.Current.Ended,"zwei Rundensiege");
            await Capture("Rundenende");
            await LeaveMatch(front);

            Array.Clear(stars);
            Hit(modes[4]);
            Require(!chapters[0].Disabled && chapters.Skip(1).All(b=>b.Disabled),"Freischaltung");
            await Capture("Somme");
            var first=await Open();
            Press(Key.Q);
            Click(first.ZoneBadge(0),MouseButton.Right);
            first._Process(90);
            Require(first.Current.Ended && stars[0]>0 && stars[1]==0,"Erste Mission");
            await Frame();
            await Capture("Sterne");
            int best=stars[0];
            Array.Clear(stars);
            ReadCampaign();
            Require(stars[0]==best,"Fortschritt nach Laden");
            Click(first.DialogButton("Weiter   →"));
            await Frame();
            Require(game?.Stage?.Id==Chapter.Beaumont,"Zweite Mission");
            await LeaveMatch(game!);
            Hit(autonomy[3]);
            for (int chapter=1;chapter<chapters.Length;chapter++)
            {
                Require(!chapters[chapter].Disabled,"Mission freigeschaltet "+chapter);
                Hit(chapters[chapter]);
                var mission=await Open();
                await Capture("Mission-"+chapter);
                switch (mission.Stage!.Id)
                {
                    case Chapter.Beaumont:
                    case Chapter.Pozieres:
                        OrderReinforcements(mission);
                        break;
                    case Chapter.Longueval:
                        Press(Key.Q);
                        Click(mission.ZoneBadge(0),MouseButton.Right);
                        for (int t=0;t<65 && !mission.Current.Match.Campaign!.Bonus;t++) mission._Process(1);
                        Click(mission.ZoneBadge(1),MouseButton.Right);
                        break;
                    case Chapter.Serre:
                        foreach (var mark in mission.Markers.ToArray())
                        {
                            Click(mark.Label.GetCenter());
                            Click(mission.ZoneBadge(1),MouseButton.Right);
                        }
                        break;
                }
                for (int i=0;i<350 && !mission.Current.Ended;i++) mission._Process(1);
                await Frame();
                await Capture("Ergebnis-"+chapter);
                Require(stars[chapter]>0,"Kampagnensieg "+mission.Stage.Id);
                await LeaveMatch(mission);
            }
            GD.Print($"KAMPAGNE OK · {stars.Sum()}/15 Sterne");
            Hit(modes[2]);
            Hit(places[4]);
            var map=await Open();
            var markers=map.Markers.ToArray();
            Require(markers.Length==3 && Main.PlatoonCount(11,3)=="3/11" &&
                Main.PlatoonCount(11,11)=="11/11" && Main.PlatoonCount(9,0)=="9/11","Serre und Teilwahl");
            var box=markers[0].Label.GetCenter();
            Motion(box);
            await Capture("Zug");
            Click(box);
            Require(map.Current.Selection.Count==11,"Schild wählt Zug");
            Click(markers[1].Label.GetCenter(),shift:true);
            Require(map.Current.Selection.Count==22,"Zug hinzufügen");
            Click(markers[1].Label.GetCenter(),shift:true);
            Require(map.Current.Selection.Count==11,"Zug abwählen");
            Click(box,twice:true);
            Require(map.Current.Selection.Count==11 && map.CameraState.Item2<20,"Zug zentrieren");
            var camera=map.CameraState;
            var chosen=map.Current.Selection.ToArray();
            Tab(true);
            map._Process(.23);
            Require(map.Tactical,"Tab halten");
            Click(map.TacticalRect.GetCenter());
            await Capture("Karte");
            Tab(false);
            Require(!map.Tactical && map.CameraState.Item2==camera.Item2 && camera.Item1!=map.CameraState.Item1 &&
                map.Current.Selection.SetEquals(chosen),"Sprung mit Zoom und Auswahl");
            camera=map.CameraState;
            Tab(true);
            map._Process(.25);
            Tab(false);
            Require(map.CameraState==camera,"Zurück ohne Sprung");
            Press(Key.Space);
            await Frame();
            await Capture("Pause");
            Click(map.DialogButton("Ton   F4"));
            Require(soundShade.Visible,"Tonknopf in der Pause");
            Press(Key.Escape);
            Require(map.Current.Match.Paused,"Pausenzustand bleibt");
            await LeaveMatch(map);
            GD.Print("SOMMETEST OK");
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            GD.PrintErr(ex.ToString());
            GetTree().Quit(1);
        }
    }
}
