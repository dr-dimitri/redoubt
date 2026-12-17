using Godot;
using Redoubt;
using System;
using System.Linq;
using System.Threading.Tasks;

// Optional experiment with the Metal template. The standard export never
// installs a compositor or a per-frame callback for these measurements.
internal partial class FrameOptions : CompositorEffect
{
    internal static readonly StringName Request = "request_frame_options";
    internal sealed record Options(Vector2I Size, Rect2I Scissor, bool Compact);
    internal volatile Options? Pending;
    internal Action<RenderSceneBuffersRD>? Inspect;

    public override void _RenderCallback(int effectCallbackType, RenderData renderData)
    {
        // The render thread only reads the immutable snapshot.
        if (Pending is { } frame && renderData.GetRenderSceneBuffers() is RenderSceneBuffersRD buffers)
        {
            buffers.Call(Request,frame.Size,frame.Scissor,frame.Compact);
            Inspect?.Invoke(buffers);
        }
    }
}

public partial class Main
{
    private void SetupFrameOptions(string[] args)
    {
        bool clip = args.Contains("--scissor"), compact = args.Contains("--kompakt-ao");
        if (!clip && !compact) return;
        if (!ClassDB.ClassHasMethod("RenderSceneBuffersRD",FrameOptions.Request))
        {
            GD.PushError("Für --scissor und --kompakt-ao wird das Metal-Versuchstemplate benötigt.");
            return;
        }
        var effect = new FrameOptions { EffectCallbackType = CompositorEffect.EffectCallbackTypeEnum.PreOpaque };
        camera.Compositor = new Compositor { CompositorEffects = [effect] };
        var viewport = GetViewport();
        Vector2I previous = default;
        void Prepare()
        {
            var size = GetWindow().Size;
            bool stable = previous==size;
            previous = size;
            if (!stable || viewport.UseXR || viewport.DebugDraw is not
                (Viewport.DebugDrawEnum.Disabled or Viewport.DebugDrawEnum.Ssao))
            {
                effect.Pending = null;
                return;
            }
            Rect2I scissor = default;
            if (clip && viewport.DebugDraw==Viewport.DebugDrawEnum.Disabled &&
                !Stopped && !Tactical && !Inspecting && header.IsVisibleInTree() &&
                orders.IsVisibleInTree() && groups.IsVisibleInTree())
            {
                // Godot 4.8 FXAA follows an edge up to 18.5 physical pixels
                // (QUALITY(0)..QUALITY(10) in tonemap.glsl). Allow for
                // bilinear taps and rounding even on a small window.
                var transform = viewport.GetFinalTransform()*hud.GetGlobalTransformWithCanvas();
                var area = (transform*FieldArea).Grow(21);
                var start = (Vector2I)area.Position.Floor();
                var end = (Vector2I)area.End.Ceil();
                scissor = new Rect2I(start,end-start).Intersection(new Rect2I(default,size));
            }
            if (effect.Pending is not { } last || last.Size!=size || last.Scissor!=scissor)
                effect.Pending = new(size,scissor,compact);
        }
        RenderingServer.FramePreDraw += Prepare;
        TreeExiting += () => RenderingServer.FramePreDraw -= Prepare;
    }

    private async Task CheckFrameOptions(string output, bool compact)
    {
        var effect = camera.Compositor?.CompositorEffects.FirstOrDefault() as FrameOptions;
        // Freeze shader time too. Wind, water and clouds must be at the
        // same phase in each pair. The timed interval has already ended.
        double speed = Engine.TimeScale;
        Engine.TimeScale = 0;
        async Task Compare(string name)
        {
            string file = $"{Location.Name}-{name}";
            await SaveFigures(output,file);
            if (effect==null) return;
            GD.Print($"BILD {name} · Ausschnitt {effect.Pending?.Scissor}");
            effect.Enabled = false;
            await SaveFigures(output,file+"-Referenz");
            effect.Enabled = true;
        }
        try
        {
            await Compare("Gefecht");
            var soldier = view.Own.First(p=>p.Kind.GroundTroop() && OnMap(Marker(p)));
            session.Select([soldier.Id],false);
            hud.QueueRedraw();
            await Compare("Auswahl");
            folded = true;
            ResizeCamera();
            hud.QueueRedraw();
            await Compare("Eingeklappt");
            Pause();
            await Compare("Pause");
            Resume();
            folded = false;
            ResizeCamera();
            hud.Hide();
            GetViewport().DebugDraw = Viewport.DebugDrawEnum.Ssao;
            await Compare("AO");
            GetViewport().DebugDraw = Viewport.DebugDrawEnum.Disabled;
            if (compact) await CheckAoBuffers();
        }
        finally
        {
            Engine.TimeScale = speed;
        }
    }

    // Exercise buffer reallocation on an odd physical size even on Retina
    // displays that round window dimensions to an even number of pixels.
    private async Task CheckAoBuffers()
    {
        var size = new Vector2I(2049,1201);
        var probe = new SubViewport { Size=size, RenderTargetUpdateMode=SubViewport.UpdateMode.Always };
        var effect = new FrameOptions { EffectCallbackType = CompositorEffect.EffectCallbackTypeEnum.PreOpaque };
        Vector2I actual = default;
        effect.Inspect = buffers =>
        {
            // PreOpaque still sees the allocation of the preceding frame.
            if (!buffers.HasTexture("rb_ssao","final")) return;
            using var format = buffers.GetTextureFormat("rb_ssao","final");
            actual = new((int)format.Width,(int)format.Height);
        };
        var copy = new Camera3D { Projection=camera.Projection, Size=camera.Size, Transform=camera.Transform,
            Compositor=new Compositor { CompositorEffects=[effect] } };
        probe.AddChild(copy);
        AddChild(probe);
        void Quality(bool low) => RenderingServer.EnvironmentSetSsaoQuality(low ?
            RenderingServer.EnvironmentSsaoQuality.Low : RenderingServer.EnvironmentSsaoQuality.Medium,
            true,.5f,low ? 1 : 2,50,300);
        async Task Check(bool low, bool request)
        {
            actual = default;
            Quality(low);
            effect.Pending = new(size,default,request);
            for (int i=0; i<4; i++)
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            var expected = low && request ? (size+new Vector2I(3,3))/4 : size;
            if (actual!=expected) throw new Exception($"SSAO-Puffer {actual} statt {expected}");
            GD.Print($"SSAO OK · {size} · Low {low} · Anforderung {request} · {actual}");
        }
        try
        {
            await Check(true,true);
            await Check(false,true);
            await Check(true,true);
            await Check(true,false);
        }
        finally
        {
            var window = GetWindow().Size;
            Quality((long)window.X*window.Y>=4_000_000);
            probe.QueueFree();
        }
    }
}
