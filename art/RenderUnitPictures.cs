// SPDX-FileCopyrightText: 2026 dr-dimitri
// SPDX-License-Identifier: MIT
// Run with Godot .NET --fixed-fps 60 --path Game -- --einheitenbilder.
// Only the resulting PNG is needed by the exported game.
using Godot;
using Redoubt;
using System;
using System.Threading.Tasks;
using Side = Redoubt.Side;
using static UnitPictures;

internal static class RenderUnitPictures
{
    public static async Task Run(Node root)
    {
        try
        {
            var studio = new SubViewport
            {
                OwnWorld3D=true, TransparentBg=true, Size=new(Tile*3,Tile*3),
                Msaa3D=Viewport.Msaa.Msaa4X, RenderTargetUpdateMode=SubViewport.UpdateMode.Always
            };
            root.AddChild(studio);
            var camera = new Camera3D
            {
                Projection=Camera3D.ProjectionType.Orthogonal, Near=.01f, Far=12,
                Environment = new Godot.Environment
                {
                    AmbientLightSource=Godot.Environment.AmbientSource.Color,
                    AmbientLightColor=new("d6e5ff"), AmbientLightEnergy=.85f,
                    SsaoEnabled=true, SsaoRadius=.05f, SsaoIntensity=2, SsaoPower=1.6f
                }
            };
            studio.AddChild(camera);
            studio.AddChild(new DirectionalLight3D
            {
                RotationDegrees=new(-27,-36,0), LightColor=new("ffe0b6"), LightEnergy=3.4f,
                ShadowEnabled=true, DirectionalShadowMaxDistance=9,
                DirectionalShadowMode=DirectionalLight3D.ShadowMode.Orthogonal
            });
            studio.AddChild(new DirectionalLight3D
            {
                RotationDegrees=new(-24,135,0), LightColor=new("fff0cb"), LightEnergy=3.8f
            });
            var body = new MeshInstance3D();
            studio.AddChild(body);
            var soldiers = new FigureMesh();
            var models = new Models();
            int rows=(Tiles.Length+Columns-1)/Columns;
            using var atlas=Image.CreateEmpty(Columns*Tile,rows*Tile,false,Image.Format.Rgba8);
            for (int i=0;i<Tiles.Length;i++)
            {
                var (kind,flag)=Tiles[i];
                var side=flag==Flag.BlackWhiteRed ? Side.Gold : Side.Blue;
                body.Mesh=kind.GroundTroop() ? soldiers.Get(kind,side,FigureMesh.Quality.Fine) :
                    models.Get(kind,side,FigureMesh.Quality.Fine,kind.Barrier() ? 5 : 0);
                if (kind.GroundTroop())
                    Portrait(body,camera,kind);
                else
                {
                    body.SetInstanceShaderParameter("ensign",(int)flag);
                    Model(body,camera,kind);
                }
                await root.ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var frame=studio.GetTexture().GetImage();
                if (frame.IsEmpty() || !frame.GetUsedRect().HasArea())
                    throw new InvalidOperationException($"Leeres Bild für {kind} / {flag}");
                frame.Resize(Tile,Tile,Image.Interpolation.Lanczos);
                atlas.BlitRect(frame,new(0,0,Tile,Tile),Origin(i));
            }
            if (atlas.SavePng("res://Workshop/Units.png")!=Error.Ok)
                throw new InvalidOperationException("Einheitenbilder konnten nicht gespeichert werden");
            GD.Print($"{Tiles.Length} Einheitenbilder gerendert");
            root.GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PrintErr(error);
            root.GetTree().Quit(1);
        }
    }

    // Crop the fine torso at shoulder or chest height. Different views
    // keep the pack, armband and collar visible on the small buttons.
    private static void Portrait(MeshInstance3D body, Camera3D camera, Kind kind)
    {
        var (yaw,height,span,face,gaze) = kind switch
        {
            Kind.Sniper => (235,154,70,2,0f),
            Kind.Flame => (77,150,78,1,.54f),
            Kind.Pioneer => (304,146,84,0,-.7f),
            Kind.Officer => (151,160,51,2,-.12f),
            Kind.Medic => (125,146,87,1,.45f),
            _ => (210,158,57,0,-.08f)
        };
        body.RotationDegrees=new(0,yaw,0);
        body.SetInstanceShaderParameter("portrait",(float)face);
        body.SetInstanceShaderParameter("posture",new Vector4(0,0,gaze,0));
        body.SetInstanceShaderParameter("motion",new Vector4(0,0,kind==Kind.Sniper ? 1 : 0,0));
        camera.RotationDegrees=new(-1,0,0);
        camera.Position=new Vector3(kind==Kind.Sniper ? 14 : 0,height,0)*FigureMesh.Scale+camera.Basis.Z*3;
        camera.Size=span*FigureMesh.Scale;
    }

    private static void Model(MeshInstance3D body,Camera3D camera,Kind kind)
    {
        body.RotationDegrees=new(0,kind switch
        {
            Kind.Biplane=>145, Kind.Balloon=>108, Kind.Wire or Kind.Sandbags=>-18,
            Kind.HQ or Kind.Barracks or Kind.Factory or Kind.Airfield=>-23, _=>-112
        },0);
        camera.RotationDegrees=new(kind==Kind.Balloon ? -7 : kind.Outpost() ? -31 : -24,0,0);
        var view=camera.Basis.Inverse()*body.Basis;
        // Fit the projected silhouette, leaving out the balloon's mooring.
        var bounds=new Rect2();
        bool first=true;
        foreach (var point in body.Mesh.GetFaces())
        {
            if (kind==Kind.Balloon && point.Y<1.6f) continue;
            var v=view*point;
            var p=new Vector2(v.X,v.Y);
            bounds=first ? new(p,Vector2.Zero) : bounds.Expand(p);
            first=false;
        }
        var center=bounds.GetCenter();
        camera.Position=camera.Basis*new Vector3(center.X,center.Y,4);
        camera.Size=Math.Max(bounds.Size.X,bounds.Size.Y)*1.19f;
    }
}
