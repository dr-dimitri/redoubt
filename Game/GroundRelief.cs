using Godot;
using System.Collections.Generic;

internal sealed partial class Landscape
{
    internal const Mesh.ArrayFormat ScalarAttribute = (Mesh.ArrayFormat)((ulong)Mesh.ArrayCustomFormat.RFloat <<
        (int)Mesh.ArrayFormat.FormatCustom0Shift);

    private SubViewport relief = null!;
    private ShaderMaterial bakeRelief = null!;
    private (Transform3D, float, Vector2I, Viewport.Msaa) reliefProjection;
    private int stillFrames;

    // Share the terrain meshes with an unlit canvas. Its single RGBA16F
    // target holds only static detail, at the same resolution as the scene.
    // The ordinary material still handles weather, puddles and all damage.
    private void BuildRelief(List<ArrayMesh> tiles)
    {
        relief = new SubViewport
        {
            Disable3D = true, UseHdr2D = true, TransparentBg = true, Size = new(2,2),
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled
        };
        Ground.AddChild(relief);
        bakeRelief = GrainMaterial("res://GroundRelief.gdshader");
        bakeRelief.SetShaderParameter("soil_scan",soil.GetShaderParameter("soil_scan"));
        bakeRelief.SetShaderParameter("meadow_scan",soil.GetShaderParameter("meadow_scan"));
        foreach (var tile in tiles)
        {
            var sheet = new MeshInstance2D { Mesh = tile, Material = bakeRelief };
            relief.AddChild(sheet);
            // The vertex shader projects the mesh. Its XY bounds in world
            // units are unrelated to the part of the screen it covers.
            RenderingServer.CanvasItemSetCustomRect(sheet.GetCanvasItem(),true,new Rect2(0,0,1,1));
        }
        soil.SetShaderParameter("relief",relief.GetTexture());
    }

    // The active camera and the pixel grid must match the terrain shader,
    // including the first frame after changing the visible part of the map.
    internal void PrepareRelief(Camera3D camera, Vector2I size, Viewport.Msaa msaa)
    {
        const int settle = 12;
        var projection = (camera.GlobalTransform,camera.Size,size,msaa);
        if (reliefProjection!=projection)
        {
            if (stillFrames>=settle) soil.SetShaderParameter("reuse_relief",false);
            reliefProjection = projection;
            stillFrames = 0;
        }
        // Avoid rebuilding during motion, multisampling or oversized
        // windows. Bound the extra texture to 80 MiB (8 bytes/pixel).
        if (stillFrames>=settle || msaa!=Viewport.Msaa.Disabled ||
            size.X<2 || size.Y<2 || (long)size.X*size.Y>10*1024*1024) return;
        if (++stillFrames!=settle) return;
        relief.Size = size;
        bakeRelief.SetShaderParameter("world_to_clip",camera.GetCameraProjection() *
            new Projection(camera.GetCameraTransform().AffineInverse()));
        bakeRelief.SetShaderParameter("pixels",new Vector2(size.X,size.Y));
        relief.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        soil.SetShaderParameter("reuse_relief",true);
    }
}
