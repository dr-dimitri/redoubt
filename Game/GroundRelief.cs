using Godot;

internal sealed partial class Landscape
{
    internal const Mesh.ArrayFormat ScalarAttribute = (Mesh.ArrayFormat)((ulong)Mesh.ArrayCustomFormat.RFloat <<
        (int)Mesh.ArrayFormat.FormatCustom0Shift);

    // Share the terrain meshes with an unlit canvas. Its single RGBA16F
    // target holds only static detail, at the same resolution as the scene.
    // The ordinary material still handles weather, puddles and all damage.
    private void BuildRelief(Camera3D camera)
    {
        var target = new SubViewport
        {
            Disable3D = true, UseHdr2D = true, TransparentBg = true, Size = new(2,2),
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled
        };
        Ground.AddChild(target);
        var bake = GrainMaterial("res://GroundRelief.gdshader");
        bake.SetShaderParameter("soil_scan",soil.GetShaderParameter("soil_scan"));
        bake.SetShaderParameter("meadow_scan",soil.GetShaderParameter("meadow_scan"));
        foreach (var child in Ground.GetChildren())
        {
            if (child is not MeshInstance3D tile) continue;
            var sheet = new MeshInstance2D { Mesh = tile.Mesh, Material = bake };
            target.AddChild(sheet);
            // The vertex shader projects the mesh. Its XY bounds in world
            // units are unrelated to the part of the screen it covers.
            RenderingServer.CanvasItemSetCustomRect(sheet.GetCanvasItem(),true,new Rect2(0,0,1,1));
        }
        soil.SetShaderParameter("relief",target.GetTexture());

        var window = camera.GetWindow();
        (Transform3D, float, Vector2I, Viewport.Msaa) previous = default;
        int still = 0;
        const int settle = 12;
        void Prepare()
        {
            var size = window.Size;
            var projection = (camera.GlobalTransform,camera.Size,size,window.Msaa3D);
            if (previous!=projection)
            {
                if (still>=settle) soil.SetShaderParameter("reuse_relief",false);
                previous = projection;
                still = 0;
            }
            // Avoid rebuilding during motion, multisampling or oversized
            // windows. Bound the extra texture to 80 MiB (8 bytes/pixel).
            if (still>=settle || window.Msaa3D!=Viewport.Msaa.Disabled ||
                size.X<2 || size.Y<2 || (long)size.X*size.Y>10*1024*1024) return;
            if (++still!=settle) return;
            target.Size = size;
            bake.SetShaderParameter("world_to_clip",camera.GetCameraProjection() *
                new Projection(camera.GetCameraTransform().AffineInverse()));
            bake.SetShaderParameter("pixels",new Vector2(size.X,size.Y));
            target.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
            soil.SetShaderParameter("reuse_relief",true);
        }

        RenderingServer.FramePreDraw += Prepare;
        Ground.TreeExiting += () => RenderingServer.FramePreDraw -= Prepare;
    }
}
