using Godot;
using System.Linq;

public partial class Main
{
    // Keep the window camera and its projection for input, the HUD and sound.
    // The second camera shares the world and renders only the exposed pixels.
    private SubViewport? fieldViewport;
    private Rect2I fieldRect;
    private bool fullFrame;

    private void SetupField(string[] args)
    {
        var window = GetWindow();
        // The optional renderer probes and the empty HUD comparison
        // require the original, single viewport.
        bool enabled = !window.Disable3D && !args.Any(arg => arg is "--vollbild-3d" or
            "--scissor" or "--kompakt-ao" or "--join-outlines" or "--canvas-profile" ||
            arg.StartsWith("--canvas="));
        if (!enabled)
        {
            void PrepareRelief() => landscape.PrepareRelief(camera,window.Size,window.Msaa3D);
            RenderingServer.FramePreDraw += PrepareRelief;
            TreeExiting += () => RenderingServer.FramePreDraw -= PrepareRelief;
            return;
        }

        var field = new SubViewport
        {
            Size = new(2,2), GuiDisableInput = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled
        };
        var lens = new Camera3D { Projection = camera.Projection };
        field.AddChild(lens);
        AddChild(field);
        fieldViewport = field;
        var picture = new Node2D { TextureFilter = CanvasItem.TextureFilterEnum.Nearest };
        AddChild(picture);
        var texture = field.GetTexture();
        var item = picture.GetCanvasItem();
        Vector2I previous = default;
        void Prepare()
        {
            var size = window.Size;
            var rect = size==previous ? FieldPixels(window,size) : default;
            previous = size;
            if (rect!=fieldRect)
            {
                fieldRect = rect;
                RenderingServer.CanvasItemClear(item);
                window.Disable3D = rect.HasArea();
                if (rect.HasArea())
                {
                    field.Size = rect.Size;
                    field.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
                    // Set the canvas command here. QueueRedraw would leave
                    // the previous frame on screen for one more draw.
                    var transform = window.GetFinalTransform()*picture.GetGlobalTransformWithCanvas();
                    RenderingServer.CanvasItemAddTextureRect(item,transform.AffineInverse()*(Rect2)rect,texture.GetRid());
                }
                else field.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
                UpdateGroundArea();
            }
            var msaa = window.Msaa3D;
            if (!rect.HasArea())
            {
                landscape.PrepareRelief(camera,size,msaa);
                return;
            }
            if (field.Msaa3D!=msaa) field.Msaa3D = msaa;
            if (field.ScreenSpaceAA!=window.ScreenSpaceAA) field.ScreenSpaceAA = window.ScreenSpaceAA;
            // Orthographic Size is the vertical span. Translate along the
            // camera axes by the offset between the two pixel centres.
            float pixel = camera.Size / size.Y;
            Vector2 shift = (Vector2)rect.Position + ((Vector2)rect.Size - size)*.5f;
            var pose = camera.GlobalTransform.TranslatedLocal(new(shift.X*pixel,-shift.Y*pixel,0));
            if (pose!=lens.GlobalTransform)
            {
                lens.GlobalTransform = pose;
                lens.ForceUpdateTransform();
            }
            float span = pixel*rect.Size.Y;
            if (lens.Size!=span || lens.Near!=camera.Near || lens.Far!=camera.Far)
                lens.SetOrthogonal(span,camera.Near,camera.Far);
            landscape.PrepareRelief(lens,rect.Size,msaa);
        }

        RenderingServer.FramePreDraw += Prepare;
        TreeExiting += () =>
        {
            RenderingServer.FramePreDraw -= Prepare;
            if (fieldRect.HasArea()) window.Disable3D = false;
        };
    }

    private Rect2I FieldPixels(Window window, Vector2I size)
    {
        if (fullFrame || Stopped || Tactical || Inspecting || !header.IsVisibleInTree() ||
            !orders.IsVisibleInTree() || !groups.IsVisibleInTree() || window.UseXR ||
            window.DebugDraw!=Viewport.DebugDrawEnum.Disabled || window.Scaling3DScale!=1 ||
            size.X<2 || size.Y<2 || camera.Size<5) return default;
        var transform = window.GetFinalTransform()*hud.GetGlobalTransformWithCanvas();
        // Preserve the SSAO neighbourhood and the longest FXAA edge search.
        // Fixed zoom bands avoid resizing render buffers on each zoom frame.
        float span = camera.Size>=20 ? 20 : camera.Size>=10 ? 10 : 5;
        int guard = 21 + Mathf.CeilToInt(OcclusionRadius*size.Y/span);
        var area = (transform*FieldArea).Grow(guard);
        // Keep the four-pixel SSAO grid and its five rotation patterns aligned.
        var start = (Vector2I)(area.Position/20).Floor()*20;
        var end = (Vector2I)(area.End/4).Ceil()*4;
        var rect = new Rect2I(start,end-start).Intersection(new Rect2I(default,size));
        return rect.Size==size || rect.Size.X<2 || rect.Size.Y<2 ? default : rect;
    }
}
