using Godot;
using Redoubt;

public partial class Main
{
    // A compact marker used to rebuild several antialiased strokes and
    // polygons per moving unit per frame. Draw the same symbols once,
    // with an empty border for linear filtering between atlas cells.
    private const int BadgeSize = 18, BadgeScale = 3, BadgePixels = BadgeSize*BadgeScale;
    private ViewportTexture badgeAtlas = null!;

    private void SetupBadges()
    {
        var kinds = System.Enum.GetValues<Kind>();
        var atlas = new SubViewport
        {
            Disable3D = true, TransparentBg = true, GuiDisableInput = true,
            Msaa2D = Viewport.Msaa.Msaa4X, Size = new(kinds.Length*BadgePixels,2*BadgePixels),
            RenderTargetUpdateMode = SubViewport.UpdateMode.Once
        };
        var icons = new Node2D();
        icons.Draw += () =>
        {
            foreach (var kind in kinds)
            {
                if (!kind.Mobile() && kind!=Kind.Balloon) continue;
                for (int row=0; row<2; row++)
                {
                    var center = new Vector2((int)kind+.5f,row+.5f)*BadgePixels;
                    icons.DrawCircle(center,8*BadgeScale,Ink);
                    MapIcon(icons,kind,center,.32f*BadgeScale,row==0 ? Mine : Enemy);
                }
            }
        };
        atlas.AddChild(icons);
        AddChild(atlas);
        badgeAtlas = atlas.GetTexture();
    }

    private void DrawBadge(Kind kind, Vector2 center, bool own)
    {
        var source = new Rect2((int)kind*BadgePixels,own ? 0 : BadgePixels,BadgePixels,BadgePixels);
        var size = Vector2.One*BadgeSize;
        canvas.DrawTextureRectRegion(badgeAtlas,new(center-size*.5f,size),source);
    }

    // At overview zoom the small map markers still need the team's colour.
    private static void MapIcon(CanvasItem canvas, Kind kind, Vector2 at, float scale, Color color)
    {
        canvas.DrawSetTransform(at,0,Vector2.One*scale);
        var center=Vector2.Zero;
        void Stroke(float x, float y, float x2, float y2, float width = 2) =>
            canvas.DrawLine(new(x,y),new(x2,y2),color,width,true);
        void Circle(float x, float y, float radius, bool fill = false) =>
            canvas.DrawCircle(center + new Vector2(x, y), radius, color, fill, fill ? -1 : 2, true);
        void Block(float x, float y, float w, float h) => canvas.DrawRect(new(x,y,w,h),color);
        switch (kind)
        {
            case Kind.Officer:
                canvas.DrawColoredPolygon([center+new Vector2(-19,-11),center+new Vector2(19,-11),
                    center+new Vector2(12,1),center+new Vector2(-12,1)],color);
                Stroke(-12,6,12,6,4);
                Stroke(-8,11,8,11,2);
                break;
            case Kind.Medic:
                Stroke(-6,-9,-6,-14,3);
                Stroke(-6,-14,6,-14,3);
                Stroke(6,-14,6,-9,3);
                canvas.DrawRect(new Rect2(center+new Vector2(-16,-8),new Vector2(32,21)),color,false,3);
                Stroke(-10,5,7,-2,5);
                break;
            case Kind.Infantry:
                canvas.DrawArc(center, 13, Mathf.Pi, Mathf.Tau, 32, color, 5, true);
                Block(-20, -1, 40, 4);
                Stroke(-11, 6, 0, 13, 3);
                Stroke(0, 13, 11, 6, 3);
                break;
            case Kind.Sniper:
                Circle(0, 0, 13);
                Circle(0, 0, 2, true);
                for (int s = -1; s <= 1; s += 2)
                {
                    Stroke(0, 18 * s, 0, 6 * s);
                    Stroke(18 * s, 0, 6 * s, 0);
                }
                break;
            case Kind.Flame:
                canvas.DrawColoredPolygon([center + new Vector2(-12, 4), center + new Vector2(-7, -9),
                    center + new Vector2(-4, -3), center + new Vector2(2, -18), center + new Vector2(7, -1),
                    center + new Vector2(10, -6), center + new Vector2(13, 6), center + new Vector2(7, 13),
                    center + new Vector2(1, 16), center + new Vector2(4, 8), center + new Vector2(0, 1),
                    center + new Vector2(-4, 9), center + new Vector2(-2, 15), center + new Vector2(-9, 12)], color);
                break;
            case Kind.Pioneer:
                Stroke(13, -13, -6, 5, 3);
                Stroke(8, -17, 17, -8, 3);
                Stroke(8, -17, 6, -8);
                Stroke(17, -8, 8, -6);
                canvas.DrawColoredPolygon([center + new Vector2(-13, 0), center + new Vector2(-2, 11),
                    center + new Vector2(-9, 17), center + new Vector2(-19, 17),
                    center + new Vector2(-19, 7)], color);
                break;
            case Kind.Light:
            case Kind.Field:
            case Kind.Heavy:
                Circle(-6, 6, 8);
                Circle(-6, 6, 2, true);
                Stroke(-4, -1, 17, -13, kind == Kind.Light ? 4 : kind == Kind.Field ? 6 : 9);
                Stroke(1, 3, 17, 12, 3);
                for (int i = 0; i <= kind - Kind.Light; i++)
                    Block(-19 + i * 5, -12, 3, 5);
                break;
            case Kind.Barracks:
                Stroke(-21,-6,-10,-15,3);
                Stroke(-10,-15,11,-15,3);
                Stroke(11,-15,20,-6,3);
                Block(-18,-5,36,3);
                Block(-18,-4,4,18);
                Block(14,-4,4,18);
                Block(-5,1,10,13);
                Block(-12,1,4,5);
                Block(8,1,4,5);
                Block(-20,13,40,3);
                break;
            case Kind.Factory:
                Block(-18,-16,6,30);
                Stroke(-12,0,1,-9,3);
                Stroke(1,-9,1,0,3);
                Stroke(1,0,17,-9,3);
                Block(16,-9,3,23);
                Block(-20,12,40,3);
                Block(-7,4,6,4);
                Block(5,4,6,4);
                Block(-20,-18,10,3);
                break;
            case Kind.Airfield:
                Stroke(-19, -3, 0, -13, 3);
                Stroke(19, -3, 0, -13, 3);
                Block(-17, -4, 5, 16);
                Block(12, -4, 5, 16);
                Stroke(-20, 13, 20, 13);
                Stroke(-7, 8, -4, 1);
                Stroke(7, 8, 4, 1);
                break;
            case Kind.Balloon:
                var skin = new Vector2[32];
                for (int i = 0; i < skin.Length; i++)
                {
                    float t = Mathf.Tau * i / skin.Length;
                    skin[i] = center + new Vector2(18 * Mathf.Cos(t), 8 * Mathf.Sin(t) - 5).Rotated(-.15f);
                }
                canvas.DrawColoredPolygon(skin, color);
                Stroke(-16, 0, -19, 5, 4);
                Stroke(-19, 5, -12, 8, 3);
                Stroke(-10, 0, -2, 10, 1.5f);
                Stroke(10, -2, 2, 10, 1.5f);
                Block(-4, 10, 8, 6);
                break;
            case Kind.Biplane:
                Stroke(0, -15, 0, 13, 5);
                Stroke(-18, -7, 18, -7, 4);
                Stroke(-18, -2, 18, -2, 2);
                Stroke(-8, 10, 8, 10, 3);
                Stroke(-7, -16, 7, -16);
                break;
        }
        canvas.DrawSetTransform(Vector2.Zero);
    }
}
