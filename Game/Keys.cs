using Godot;
using System.IO;
using System.Linq;

public partial class Lobby
{
    private readonly Control reference = new() { Visible=false, MouseFilter=MouseFilterEnum.Stop };
    private bool resumeAfterKeys, allKeys;
    private Rect2 SwitchKeys => new(SheetOrigin+new Vector2(719,28),new Vector2(281,42));
    private static readonly string[][] bindings = ReadKeys();
    private static string[][] ReadKeys()
    {
        using var stream = typeof(Lobby).Assembly.GetManifestResourceStream("Tasten")!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().ReplaceLineEndings("\n").Trim().Split("\n\n")
            .Select(block=>block.Split('\n')).ToArray();
    }

    private Vector2 SheetOrigin => (reference.Size-new Vector2(1240,754))*.5f;
    private Rect2 CloseKeys => new(SheetOrigin+new Vector2(1020,28),new Vector2(182,42));

    private void SetupKeys()
    {
        var layer = new CanvasLayer { Layer=20 };
        GetParent().CallDeferred(Node.MethodName.AddChild,layer);
        layer.AddChild(reference);
        reference.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        reference.Draw += DrawKeys;
    }

    private void ToggleKeys()
    {
        if (reference.Visible)
        {
            reference.Hide();
            if (resumeAfterKeys && game!=null)
                game.Current.Match.Paused = false;
            return;
        }
        resumeAfterKeys = game is { Connection:null } && !game.Current.Match.Paused && !game.Current.Match.Finished;
        game?.PrepareHelp();
        if (resumeAfterKeys)
            game!.Current.Match.Paused = true;
        reference.Show();
        reference.QueueRedraw();
    }

    private bool HandleKeys(InputEvent input)
    {
        if (input is InputEventKey {Pressed:true,Echo:false,Keycode:Key.F1})
            ToggleKeys();
        else if (!reference.Visible)
            return false;
        else if (input is InputEventKey {Pressed:true,Echo:false,Keycode:Key.Tab} ||
            input is InputEventMouseButton {Pressed:true,ButtonIndex:MouseButton.Left} change &&
            SwitchKeys.HasPoint(change.Position))
        {
            allKeys=!allKeys;
            reference.QueueRedraw();
        }
        else if (input is InputEventKey {Pressed:true,Echo:false,Keycode:Key.Escape or Key.Enter} ||
            input is InputEventMouseButton {Pressed:true,ButtonIndex:MouseButton.Left} click &&
            CloseKeys.HasPoint(click.Position))
            ToggleKeys();
        GetViewport().SetInputAsHandled();
        return true;
    }

    private void DrawKeys()
    {
        var o = SheetOrigin;
        var muted = new Color("b8c5c0");
        var rule = new Color("41534f");
        void Text(string value,float x,float y,int size,Color tone,bool strong=false) =>
            reference.DrawString(strong ? bold : ThemeDB.FallbackFont,o+new Vector2(x,y),value,
                HorizontalAlignment.Left,-1,size,tone);
        reference.DrawRect(new Rect2(Vector2.Zero,reference.Size),new Color("071110e6"));
        var sheet = new Rect2(o,new(1240,754));
        reference.DrawRect(sheet,ink);
        reference.DrawRect(sheet,accent,false,1.5f);
        Text("REDOUBT     /     SOMME 1916",38,36,14,accent,true);
        Text(allKeys ? "Tastenbelegung" : "Erste Handgriffe",37,75,31,light,true);
        reference.DrawRect(SwitchKeys,new Color("374746"));
        Text(allKeys ? "Erste Handgriffe     Tab" : "Alle Tasten     Tab",740,55,17,accent,true);
        reference.DrawRect(CloseKeys,new Color("374746"));
        Text("Schließen    F1 / Esc",1035,55,15,light,true);
        if (!allKeys)
        {
            void Row(int y,string action,string meaning)
            {
                Text(action,51,y,20,light,true);
                Text(meaning,402,y,20,muted);
            }
            void Heading(int y,string heading)
            {
                Text(heading,50,y,22,accent,true);
                reference.DrawLine(o+new Vector2(51,y+12),o+new Vector2(1186,y+12),rule,2);
            }
            Heading(135,"01     Auswählen und beauftragen");
            Row(192,"Klick oder Rahmen ziehen","Wähle Trupps auf der Karte. Links findest du Gruppen, Züge und Gebäude.");
            Row(236,"Rechtsklick oder Ctrl-Klick","Auf den Boden klicken schickt die Auswahl dorthin.");
            Row(280,"Rauten A, B und C","Klick zentriert die Kamera. Rechtsklick oder Ctrl-Klick gibt den Auftrag.");
            Row(324,"Zielbuchstaben","Klicke die Raute an. Die Buchstaben sind keine Befehlstasten.");
            Heading(393,"02     Orientieren und korrigieren");
            Row(448,"Trackpad","Mit zwei Fingern wischen verschiebt die Karte. Spreizen zoomt.");
            Row(492,"C   /   H   /   Tab","C zeigt die Auswahl, H das HQ. Halte Tab für die ganze Karte.");
            Row(536,"Esc   /   S   /   J","Esc verwirft die Zielwahl, S hält an, J gibt Halt oder Stellung frei.");
            Row(580,"Leertaste   /   F4","Spiel pausieren oder fortsetzen. F4 öffnet die Tonregler.");
            Row(624,"R   ·   Neu starten","Im Gefecht erst bestätigen. In Übungen und nach Spielende sofort.");
        }
        else for (int col=0;col<3;col++)
        {
            float x=38+col*397, y=116;
            int rows=bindings[2*col].Length+bindings[2*col+1].Length-2;
            float spacing=Mathf.Min(24,(670-y-50)/rows);
            for (int part=0;part<2;part++)
            {
                var block = bindings[2*col+part];
                Text(block[0],x,y,18,accent,true);
                reference.DrawLine(o+new Vector2(x,y+10),o+new Vector2(x+367,y+10),rule);
                for (int i=1;i<block.Length;i++)
                {
                    var pair = block[i].Split('|');
                    y+=spacing;
                    Text(pair[0],x,y+3,14,light,true);
                    Text(pair[1],x+(col==2 ? 146 : 134),y+3,14,muted);
                }
                y+=50;
            }
        }
        if (allKeys) Text("R im Gefecht bestätigen, sonst sofort neu starten.",831,686,12,muted);
        Text("Gelernte KI   ·   Aus lässt F2 unverändert. Ein nutzt das Modell für Gegner und freie Trupps auf Stufe 4. Automatisch / CPU / GPU in der Pause.",38,707,14,accent);
        Text("Mac    ·    Cmd = Befehlstaste     /     Alt = Wahltaste     /     Shift = Umschalt     /     Ctrl + Klick = Rechtsklick",38,730,14,muted);
    }
}
