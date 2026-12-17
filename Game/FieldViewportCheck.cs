using Godot;
using System;
using System.Threading.Tasks;

public partial class Main
{
    // Test the production cameras with a frozen battle and identical cloud,
    // water and vegetation phases. Never read images during the timing run.
    private async Task CheckFieldViewport(string? output)
    {
        if (fieldViewport==null || !fieldRect.HasArea())
            throw new Exception("Für den Feldtest muss der 3D-Ausschnitt aktiv sein");
        double speed = Engine.TimeScale;
        Engine.TimeScale = 0;
        var window = GetWindow();

        async Task Draw(int frames)
        {
            for (int i=0;i<frames;i++)
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        }

        void Check(string state,bool active)
        {
            bool rendering = fieldViewport.RenderTargetUpdateMode!=SubViewport.UpdateMode.Disabled;
            if (active!=fieldRect.HasArea() || active!=window.Disable3D || active!=rendering)
                throw new Exception($"3D-Ausgabe bei {state} falsch");
            if (!active) return;
            var lens = fieldViewport.GetCamera3D();
            var size = window.Size;
            float pixel = camera.Size/size.Y;
            if (fieldRect.Size!=fieldViewport.Size || fieldRect.Size==size ||
                fieldViewport.Msaa3D!=window.Msaa3D || fieldViewport.ScreenSpaceAA!=window.ScreenSpaceAA ||
                !Mathf.IsEqualApprox(lens.Size/fieldRect.Size.Y,pixel))
                throw new Exception($"Auflösung oder Kantenglättung bei {state} falsch");
            var point = camera.ToGlobal(new(0,0,-50));
            var center = lens.UnprojectPosition(point)+(Vector2)fieldRect.Position;
            if (center.DistanceTo((Vector2)size*.5f)>.1f)
                throw new Exception($"Kameraversatz bei {state} · {center} statt {(Vector2)size*.5f}");
        }

        async Task Compare(string label)
        {
            await Draw(1);
            Check(label,true);
            using var first = window.GetTexture().GetImage();
            await Draw(15);
            Check(label,true);
            var rect = fieldRect;
            using var cropped = window.GetTexture().GetImage();
            fullFrame = true;
            await Draw(16);
            Check("Referenz",false);
            using var reference = window.GetTexture().GetImage();
            if (output!=null)
            {
                string path = $"{output}/{Location.Name}-{label}";
                if (cropped.SavePng(path+".png")!=Error.Ok || reference.SavePng(path+"-Referenz.png")!=Error.Ok)
                    throw new Exception("Feldaufnahme fehlgeschlagen");
            }
            if (first.GetSize()!=window.Size || cropped.GetSize()!=window.Size || reference.GetSize()!=window.Size)
                throw new Exception("Feldaufnahme hat falsche Größe");
            var bounds = window.GetFinalTransform()*hud.GetGlobalTransformWithCanvas()*FieldArea;
            static float Difference(Color diff) => (Mathf.Abs(diff.R)+Mathf.Abs(diff.G)+Mathf.Abs(diff.B))*85;
            double error=0, borderError=0, initialError=0;
            int samples=0, border=0;
            for (int y=(int)bounds.Position.Y;y<bounds.End.Y;y+=7)
            for (int x=(int)bounds.Position.X;x<Math.Min(window.Size.X,bounds.End.X);x+=7)
            {
                var original = reference.GetPixel(x,y);
                initialError+=Difference(first.GetPixel(x,y)-original);
                float e = Difference(cropped.GetPixel(x,y)-original);
                error+=e;
                samples++;
                if (x-bounds.Position.X<24 || y-bounds.Position.Y<24 || bounds.End.Y-y<24)
                {
                    borderError+=e;
                    border++;
                }
            }
            GD.Print($"FELD {label} {rect}, RGB {error/samples:F4}, Rand {borderError/border:F4}, erstes Bild {initialError/samples:F4}");
            if (samples==0 || border==0 || error/samples>3 || borderError/border>5 || initialError/samples>3)
                throw new Exception($"Abweichung im Spielfeld bei {label}");
            fullFrame = false;
        }

        try
        {
            await Compare("Gefecht");
            Pan(new(53,21));
            await Compare("Fahrt");
            folded = true;
            ResizeCamera();
            hud.QueueRedraw();
            await Compare("Eingeklappt");
            folded = false;
            ResizeCamera();
            foreach (float zoom in new[]{overview,5f,2f,10f})
            {
                camera.Size = zoom;
                Aim();
                troops.Update(view,false,0,zoom);
                hud.QueueRedraw();
                if (zoom==overview || zoom==5) await Compare(zoom==5 ? "Nah" : "Übersicht");
                else
                {
                    await Draw(1);
                    Check("Zoom "+zoom,zoom==10);
                }
            }
            tabSeconds = 1;
            hud.QueueRedraw();
            await Draw(2);
            Check("Karte",false);
            CancelTactical();
            hud.Hide();
            await Draw(2);
            Check("Ausgeblendet",false);
            hud.Show();
            Pause();
            await Draw(2);
            Check("Pause",false);
            Resume();
            await Draw(2);
            Check("Fortsetzen",true);
            GD.Print("SPIELFELD OK");
        }
        finally
        {
            fullFrame = false;
            Engine.TimeScale = speed;
        }
    }
}
