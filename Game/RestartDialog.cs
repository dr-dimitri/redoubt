using Godot;
using Redoubt;

public partial class Main
{
    internal bool ConfirmingRestart { get; private set; }
    private bool restartPaused, confirmSelected;
    internal Rect2 RestartChoice(bool confirm) => new(Size*.5f+new Vector2(confirm ? 8 : -240,24),new(232,46));

    private void RequestRestart()
    {
        if (Connection!=null || ConfirmingRestart) return;
        if (Practice || Exercise!=null || session.Ended)
        {
            Restart();
            return;
        }
        restartPaused=session.Match.Paused;
        ConfirmingRestart=true;
        confirmSelected=false;
        session.Match.Paused=true;
        StopCamera();
        actions.Hide();
        hud.QueueRedraw();
    }

    private void CloseRestart(bool confirm)
    {
        ConfirmingRestart=false;
        if (confirm) Restart();
        else
        {
            session.Match.Paused=restartPaused;
            actions.Visible=restartPaused;
            if (restartPaused) actions.GetChild<Button>(0).GrabFocus();
        }
        hud.QueueRedraw();
    }

    // Consume every event before GUI focus, F1 and map input can act on it.
    internal bool RestartInput(InputEvent input)
    {
        if (!ConfirmingRestart) return false;
        if (input is InputEventKey { Pressed:true,Echo:false } key)
        {
            switch (key.Keycode)
            {
                case Key.Escape: CloseRestart(false); break;
                case Key.Left: confirmSelected=false; break;
                case Key.Right: confirmSelected=true; break;
                case Key.Tab: confirmSelected=!confirmSelected; break;
                case Key.Enter or Key.KpEnter or Key.Space: CloseRestart(confirmSelected); break;
            }
        }
        else if (input is InputEventMouseMotion motion) cursor=motion.Position;
        else if (input is InputEventMouseButton { Pressed:true,ButtonIndex:MouseButton.Left } click)
        {
            if (RestartChoice(false).HasPoint(click.Position)) CloseRestart(false);
            else if (RestartChoice(true).HasPoint(click.Position)) CloseRestart(true);
        }
        hud.QueueRedraw();
        return true;
    }

    private void DrawRestart()
    {
        var c=Size*.5f;
        Fill(new(Vector2.Zero,Size),new("07100fbf"));
        var rect=new Rect2(c-new Vector2(307,104),new(614,208));
        Fill(rect,Ink);
        Frame(rect,Brass,2);
        Text("Gefecht neu starten?",c.X,c.Y-51,26,Ivory,true);
        Text("Spielstand, Aufträge und Auswahlgruppen gehen verloren.",c.X,c.Y-14,17,Muted,true);
        foreach (bool confirm in new[]{false,true})
        {
            var button=RestartChoice(confirm);
            Fill(button,button.HasPoint(cursor) ? Hover : Slate);
            Frame(button,confirm==confirmSelected ? Brass : Trim,confirm==confirmSelected ? 3 : 1);
            Text(confirm ? "Neu starten" : "Abbrechen   Esc",button.GetCenter().X,button.GetCenter().Y+6,17,Ivory,true);
        }
    }
}
