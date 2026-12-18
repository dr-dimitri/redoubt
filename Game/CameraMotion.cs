using Godot;
using Redoubt;

public partial class Main
{
    // Keep input in viewport pixels and zoom in log space. An equal number
    // of wheel steps in each direction returns to the same scale.
    private Vector2 pendingPan, zoomAnchor;
    private bool trackpad;
    private float ScrollScale => Mathf.SmoothStep(2, 24, camera.Size);
    private float? desiredZoom;
    private readonly record struct CameraTrip(Vector3 From, Vector3 To, float Size);
    private CameraTrip? trip;
    private float tripTime;
    private bool edgeActive;
    private Vector2 edgeSpeed;

    private void StopEdge()
    {
        edgeActive = false;
        edgeSpeed = Vector2.Zero;
    }

    private void RearmEdge()
    {
        // AdvanceCamera finishes a minimap trip before scrolling. Remember
        // a pointer that already reached the edge during that transition.
        if (drag==null && lineDrag==null && (!Stopped || Inspecting))
            edgeActive=true;
    }

    private void ScrollEdge(float dt)
    {
        if (!edgeActive) return;
        // The narrow outer margin crosses the HUD. Give it full speed
        // even when the pointer stops short of the very last pixel.
        var window = GetViewport().GetVisibleRect();
        if (cursor!=cursor.Clamp(window.Position,window.End))
        {
            StopEdge();
            return;
        }
        const float margin = 8;
        bool onMap = OnMap(cursor);
        var field = FieldArea;
        float band = Mathf.Clamp(field.Size.Y*.055f,28,44);
        Vector2 Toward(Vector2 outer,Vector2 inner)
        {
            float Strength(float edge,float distance) =>
                edge<margin ? 1 : onMap ? Mathf.SmoothStep(0,band,band-distance) : 0;
            return new(Strength(outer.X,inner.X),Strength(outer.Y,inner.Y));
        }
        var heading = (Toward(window.End-cursor,field.End-cursor) -
            Toward(cursor-window.Position,cursor-field.Position)).LimitLength();
        if (!onMap && heading==Vector2.Zero)
        {
            StopEdge();
            return;
        }
        dt = Mathf.Min(.06f,dt);
        float speed = 1.3f * Mathf.Lerp(460,710,ScrollScale);
        edgeSpeed = edgeSpeed.Lerp(heading*speed,1-Mathf.Exp(-dt/.105f));
        if (edgeSpeed.LengthSquared()>.25f)
            Pan(edgeSpeed*dt);
    }

    private void StopCamera()
    {
        StopEdge();
        trip = null;
        pendingPan = Vector2.Zero;
        desiredZoom = null;
    }

    private void DragMap(Vector2 amount)
    {
        StopEdge();
        trip = null;
        trackpad = false;
        if (amount.X*pendingPan.X < 0)
            pendingPan.X = 0;
        if (amount.Y*pendingPan.Y < 0)
            pendingPan.Y = 0;
        pendingPan = (pendingPan+amount).LimitLength(115);
    }

    private void ScrollTrackpad(Vector2 delta)
    {
        StopEdge();
        trip = null;
        trackpad = true;
        // macOS already sends momentum events. Keep a short, bounded distance
        // in screen pixels and let small opposite deltas brake it smoothly.
        float scale = ScrollScale;
        pendingPan = (pendingPan + delta * Mathf.Lerp(2.8f, 6, scale))
            .LimitLength(Mathf.Lerp(44, 80, scale));
    }

    private void RotateMap(float radians)
    {
        yaw = Mathf.Wrap(yaw + radians, -Mathf.Pi, Mathf.Pi);
        ResizeCamera();
    }

    private void RequestZoom(float amount, Vector2 position)
    {
        StopEdge();
        trip = null;
        cursor = position;
        RearmEdge();
        zoomAnchor = position;
        float start = desiredZoom ?? camera.Size;
        if ((start-camera.Size)*amount < 0)
            start = camera.Size;
        desiredZoom = Mathf.Clamp(start*Mathf.Exp(amount),.92f,overview);
    }

    private void MapTrip(Cell destination)
    {
        StopCamera();
        trip = new CameraTrip(focus,new Vector3(destination.X,0,destination.Y),camera.Size);
        tripTime = 0;
    }

    // Runs at render rate, independently of the four simulation steps per second.
    internal void AdvanceCamera(float dt)
    {
        if (trip is CameraTrip jump)
        {
            tripTime += dt;
            float t = Mathf.SmoothStep(0,.36f,tripTime);
            focus = jump.From.Lerp(jump.To,t);
            camera.Size = Mathf.Lerp(jump.Size,Mathf.Min(jump.Size,10),t);
            Aim();
            if (t >= 1)
                trip = null;
            return;
        }
        if (desiredZoom==null && pendingPan==Vector2.Zero)
            ScrollEdge(dt);
        if (desiredZoom is float target)
        {
            float remaining = Mathf.Log(target/camera.Size);
            float step = Mathf.Clamp(remaining*(1-Mathf.Exp(-dt/.085f)),-3.6f*dt,3.6f*dt);
            if (Mathf.Abs(remaining-step)<.0003f)
            {
                desiredZoom = null;
                step = remaining;
            }
            Zoom(Mathf.Exp(step),zoomAnchor);
        }
        if (pendingPan != Vector2.Zero)
        {
            var step = pendingPan*(1-Mathf.Exp(-dt/(trackpad ? .095f : .062f)));
            pendingPan -= step;
            if (pendingPan.LengthSquared()<.01f)
            {
                step += pendingPan;
                pendingPan = Vector2.Zero;
            }
            Pan(step);
        }
    }
}
