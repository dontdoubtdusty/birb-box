using System.Numerics;
using Raylib_cs;

// The control deck: a low console on the table in front of the cube, joined to the puck by a cord at its back,
// in the style of a late-1970s home console. Seen from the side:
//  - a short upright front with a walnut strip across it
//  - a ribbed black top sloping gently up and back
//  - a step up to a raised control panel at the back, sloped toward the camera, edged with a brass pinstripe
// The control panel holds the box's controls, left to right:
//  - the power button: a chunky red domed push button in a black collar (like an arcade fire button), the Birb Cube
//    logo on its top, lit in the hologram color while the box is on
//  - the BIRB / SHOP rocker (its own file, Rocker, which reads this panel for where to stand)
//  - the day dial (DayDial)
// It sits past the cube's front edge so it is in view at any angle, and near the hands.
// Face space (the control panel): x runs along the deck's width (right is +), v runs up the panel (toward the back is +).
// The deck never moves. This file holds shape, drawing and the power button's hit test; the rocker's feel is in Rocker.
public class ControlDeck
{
    // SHAPE: the side profile, as (z, height above the table). The table is at Backdrop.TableY, its front edge at z = 9;
    // the cube's front edge is at about 5, its turned corners at 7.1 up high.
    private const float Width = 8.0f;
    private const float BackZ = 6.0f, FrontZ = 8.6f;
    private const float FrontHeight = 0.34f;           // the upright front, where the walnut strip is
    private const float RibStartZ = 8.52f, RibStartY = 0.40f;    // the ribbed top, from just behind the front edge...
    private const float RibEndZ = 7.45f, RibEndY = 0.55f;        // ...up to the step
    private const int Ribs = 8;
    private const float GrooveShare = 0.35f;           // the share of each rib's length that is groove
    private const float GrooveDepth = 0.035f;
    private const float PanelFrontZ = 7.40f, PanelFrontY = 0.66f;  // the control panel, from the top of the step...
    private const float PanelBackZ = 6.10f, PanelBackY = 1.06f;    // ...to just short of the back edge
    private const float BackTopY = 0.98f;              // the back edge, rounded down a little from the panel

    // TRIM
    private const float StripInset = 0.08f;            // the walnut strip's margin from the front's ends
    private const float StripBottom = 0.05f, StripTop = 0.31f;
    private const float PinInset = 0.1f;               // the brass pinstripe's margin from the panel's edges
    private const float PinWidth = 0.025f;

    // WHERE THINGS SIT ON THE PANEL (x across)
    public const float PowerX = -3.2f;
    public const float RockerX = -0.6f;

    // POWER BUTTON
    private const float CollarRadius = 0.42f, CollarLength = 0.06f;
    private const float CapRadius = 0.3f, CapLength = 0.12f;
    private const float DomeHeight = 0.04f;            // how far the top swells above the cap's side
    private const float PushTravel = 0.06f;            // how far the cap sinks when pressed (Projector.ButtonPush)
    private const float HitHalf = 0.42f;
    private const float LogoHalfHeight = 0.16f;        // the logo on the cap (it is a little taller than wide)
    private static readonly Color DimLogo = new Color(236, 214, 196, 255);    // printed cream on the red while off

    // COLORS (room.fs adds the surfaces: Bakelite body and collar, walnut strip, brass pinstripe, glazed red cap, cloth cord)
    private static readonly Color Body = new Color(24, 22, 22, 255);
    private static readonly Color CapRed = new Color(200, 34, 30, 255);
    private static readonly Color Cord = new Color(28, 24, 22, 255);

    // THE PANEL'S FRAME: slope angle, then its directions in the room. Its local axes are right (x), up the panel (y)
    // and out of it (z, the normal). FaceRot turns face space into room space.
    private static readonly float Slope = MathF.Atan2(PanelBackY - PanelFrontY, PanelFrontZ - PanelBackZ);
    public static readonly Vector3 FaceNormal = new Vector3(0f, MathF.Cos(Slope), MathF.Sin(Slope));
    public static readonly Vector3 FaceUp = new Vector3(0f, MathF.Sin(Slope), -MathF.Cos(Slope));
    public static readonly Quaternion FaceRot = Quaternion.CreateFromAxisAngle(Vector3.UnitX, Slope - MathF.PI / 2f);
    private static readonly Vector3 FaceCenter = new Vector3(0f, Backdrop.TableY + (PanelFrontY + PanelBackY) / 2f, (PanelFrontZ + PanelBackZ) / 2f);
    private static readonly float PanelLength = MathF.Sqrt(MathF.Pow(PanelFrontZ - PanelBackZ, 2f) + MathF.Pow(PanelBackY - PanelFrontY, 2f));

    private Model body;
    private Texture2D logoTexture;    // white; tinted cream while the box is off and the hologram color while it is on

    // A spot on the control panel: x across, v up the panel. Controls sit on it with their own z pointing along FaceNormal.
    public static Vector3 FacePoint(float x, float v) => FaceCenter + Vector3.UnitX * x + FaceUp * v;

    public void Load(Shader roomShader)
    {
        body = ExtrudeMesh.Build(SideProfile(), new Vector3(0f, Backdrop.TableY, 0f), Vector3.UnitZ, Vector3.UnitY, Width / 2f, roomShader);
        logoTexture = Raylib.LoadTexture(Assets.PathTo("birbbox_logo_white.png"));
        Raylib.GenTextureMipmaps(ref logoTexture);
        Raylib.SetTextureFilter(logoTexture, TextureFilter.Trilinear);
    }

    public void Unload()
    {
        Raylib.UnloadModel(body);
        Raylib.UnloadTexture(logoTexture);
    }

    // The body's side profile as (z, height) points: up the front, back along the ribbed top (each rib a flat top
    // then a groove), up the step, along the control panel, down the back, and along the bottom.
    private static Vector2[] SideProfile()
    {
        List<Vector2> points = new()
        {
            new Vector2(FrontZ, 0f),
            new Vector2(FrontZ, FrontHeight),
        };

        // The ribbed top: heights follow the straight slope; grooves dip below it with near-upright walls
        float RibY(float z) => RibStartY + (RibEndY - RibStartY) * (RibStartZ - z) / (RibStartZ - RibEndZ);
        float period = (RibStartZ - RibEndZ) / Ribs;
        for (int i = 0; i < Ribs; i++)
        {
            float start = RibStartZ - i * period;
            float grooveFrom = start - period * (1f - GrooveShare);
            float grooveTo = start - period;
            points.Add(new Vector2(start, RibY(start)));
            points.Add(new Vector2(grooveFrom, RibY(grooveFrom)));
            points.Add(new Vector2(grooveFrom - 0.004f, RibY(grooveFrom) - GrooveDepth));
            points.Add(new Vector2(grooveTo + 0.004f, RibY(grooveTo) - GrooveDepth));
        }
        points.Add(new Vector2(RibEndZ, RibEndY));

        points.Add(new Vector2(PanelFrontZ, PanelFrontY));
        points.Add(new Vector2(PanelBackZ, PanelBackY));
        points.Add(new Vector2(BackZ, BackTopY));
        points.Add(new Vector2(BackZ, 0f));
        return points.ToArray();
    }

    // ---------------- THE POWER BUTTON ----------------

    // Is this room-space ray pointing at the deck's power button? The ray is moved into face space, where the button is a box.
    public static bool RayHitsPower(Ray roomRay)
    {
        Quaternion unturn = Quaternion.Inverse(FaceRot);
        Vector3 origin = FacePoint(PowerX, 0f);
        Ray local = new Ray(Vector3.Transform(roomRay.Position - origin, unturn), Vector3.Transform(roomRay.Direction, unturn));
        BoundingBox box = new BoundingBox(new Vector3(-HitHalf, -HitHalf, -0.05f), new Vector3(HitHalf, HitHalf, CollarLength + CapLength + DomeHeight + 0.1f));
        return Raylib.GetRayCollisionBox(local, box).Hit;
    }

    // Where a fingertip goes to press the button: the top of its dome, pointing out of the panel.
    public static Vector3 PowerFace(out Vector3 facing)
    {
        facing = FaceNormal;
        return FacePoint(PowerX, 0f) + FaceNormal * (CollarLength + CapLength + DomeHeight);
    }

    // ---------------- DRAW (in the room pass, inside BeginMode3D) ----------------

    // glowColor: the hologram color, which the logo lights in. projector: the button sinks with its press and lights with the lens.
    public void Draw(Backdrop backdrop, Color glowColor, Projector projector)
    {
        UnitShapes shapes = backdrop.Shapes;

        // The black body, and the power button's collar
        Vector3 b = FacePoint(PowerX, 0f);
        backdrop.SetMaterial(RoomMaterial.Bakelite);
            Raylib.DrawModel(body, Vector3.Zero, 1f, Body);
            DrawStats.CountModel();
            shapes.CylinderAlong(b - FaceNormal * 0.01f, FaceNormal, CollarRadius, CollarLength + 0.01f, Body);

        // The walnut strip across the front
        backdrop.SetMaterial(RoomMaterial.Walnut);
            shapes.Box(new Vector3(0f, Backdrop.TableY + (StripBottom + StripTop) / 2f, FrontZ + 0.015f),
                       new Vector3(Width - StripInset * 2f, StripTop - StripBottom, 0.03f), Palette.Walnut);

        // The brass pinstripe round the control panel
        backdrop.SetMaterial(RoomMaterial.Brass);
            DrawPinstripe(shapes);

        // The cord from the puck's foot to the deck's back, lying on the table
        float cordFrom = Pedestal.HalfSize;
        backdrop.SetMaterial(RoomMaterial.Cloth);
            shapes.CylinderAlong(new Vector3(0f, Backdrop.TableY + 0.07f, cordFrom), Vector3.UnitZ, 0.07f, BackZ - cordFrom + 0.1f, Cord);

        // The red cap with its domed top, sinking when pressed
        float push = projector.ButtonPush * PushTravel;
        Vector3 capBase = b + FaceNormal * (CollarLength - push);
        Vector3 capTop = capBase + FaceNormal * CapLength;
        backdrop.SetMaterial(RoomMaterial.Glaze);
            shapes.CylinderAlong(capBase, FaceNormal, CapRadius, CapLength, CapRed);
            shapes.BallTurned(capTop, new Vector3(CapRadius, CapRadius, DomeHeight), CapRed, FaceRot);
        backdrop.SetMaterial(RoomMaterial.Paint);

        // The Birb Cube logo on the dome: printed cream while off, then the hologram color
        Vector3 domeTop = capTop + FaceNormal * DomeHeight;
        DrawLogo(domeTop + FaceNormal * 0.003f, Palette.Mix(DimLogo, glowColor, projector.Lens));

        // Its glow, lit with the box and a little on hover so it reads as a button
        float glow = MathF.Min(1f, projector.Lens + (projector.LogoHovered ? 0.35f : 0f));
        if (glow > 0f)
        {
            HologramRenderer.BeginGlowDrawing();
                DrawLogo(domeTop + FaceNormal * 0.007f, Raylib.Fade(glowColor, glow));
                DrawLogo(domeTop + FaceNormal * 0.010f, Raylib.Fade(glowColor, glow * 0.25f), grow: 1.2f);
            HologramRenderer.EndGlowDrawing();
        }
    }

    // A thin brass line round the control panel, set in a little from its edges.
    private static void DrawPinstripe(UnitShapes shapes)
    {
        float halfX = Width / 2f - PinInset, halfV = PanelLength / 2f - PinInset;
        Vector3 lift = FaceNormal * 0.003f;
        Vector3 along = new Vector3(halfX * 2f + PinWidth, PinWidth, 0.006f);
        Vector3 upDown = new Vector3(PinWidth, halfV * 2f + PinWidth, 0.006f);
        shapes.BoxTurned(FacePoint(0f, halfV) + lift, along, Palette.MetalBrass, FaceRot);
        shapes.BoxTurned(FacePoint(0f, -halfV) + lift, along, Palette.MetalBrass, FaceRot);
        shapes.BoxTurned(FacePoint(-halfX, 0f) + lift, upDown, Palette.MetalBrass, FaceRot);
        shapes.BoxTurned(FacePoint(halfX, 0f) + lift, upDown, Palette.MetalBrass, FaceRot);
    }

    // The logo as a textured square on the cap, keeping the image's shape and standing in face space.
    // center: where its middle floats, just off the cap. grow: 1 is its normal size.
    private void DrawLogo(Vector3 center, Color tint, float grow = 1f)
    {
        float halfHeight = LogoHalfHeight * grow;
        Vector3 right = Vector3.UnitX * (halfHeight * logoTexture.Width / logoTexture.Height);
        Vector3 up = FaceUp * halfHeight;

        Rlgl.SetTexture(logoTexture.Id);
        Rlgl.Begin(DrawMode.Quads);
            Rlgl.Color4ub(tint.R, tint.G, tint.B, tint.A);
            Rlgl.Normal3f(FaceNormal.X, FaceNormal.Y, FaceNormal.Z);
            Vector3 tl = center - right + up, bl = center - right - up, br = center + right - up, tr = center + right + up;
            Rlgl.TexCoord2f(0, 0); Rlgl.Vertex3f(tl.X, tl.Y, tl.Z);
            Rlgl.TexCoord2f(0, 1); Rlgl.Vertex3f(bl.X, bl.Y, bl.Z);
            Rlgl.TexCoord2f(1, 1); Rlgl.Vertex3f(br.X, br.Y, br.Z);
            Rlgl.TexCoord2f(1, 0); Rlgl.Vertex3f(tr.X, tr.Y, tr.Z);
        Rlgl.End();
        Rlgl.SetTexture(0);
    }
}
