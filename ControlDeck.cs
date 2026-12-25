using System.Numerics;
using Raylib_cs;

// The control deck: a low console on the table in front of the cube, joined to the puck by a cord at its back,
// in the style of a late-1970s home console. Seen from the side:
//  - a thick wood front leaning back a little, its top edge beveled
//  - a black top of fine rounded ribs, sloping gently up and back
//  - a step up to a raised control panel at the back, sloped toward the camera, set down inside a rim, a brass line round it
//  - a black cheek at each end, standing a little proud of all of it
// Shaped after photos of late-1970s consoles (birb-references/control-deck, numbers 1 and 2); parts built by DeckMesh.
// The control panel holds the box's controls, left to right:
//  - the power button: a chunky red domed push button in a black collar (like an arcade fire button), the crest
//    (CrestShape) on its top, lit in the hologram color while the box is on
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
    private const float CheekWidth = 0.15f;            // the black pieces at the two ends
    private const float CheekBevel = 0.022f;
    private const int Ribs = 10;
    private const float RibStartZ = 8.40f, RibStartY = 0.51f;    // the ribbed top's floor, from behind the wood front...
    private const float RibEndZ = 7.46f, RibEndY = 0.545f;       // ...up to the step
    private const float RibHeight = 0.055f;
    private const float RibShare = 0.86f;              // the share of each step that is rib; the rest is groove
    private const int RibCurveSteps = 8;
    private const float PanelFrontZ = 7.40f, PanelFrontY = 0.66f;  // the control panel, from the top of the step...
    private const float PanelBackZ = 6.10f, PanelBackY = 1.06f;    // ...to just short of the back edge
    private const float BackTopY = 0.98f;              // the back edge, rounded down a little from the panel

    // THE PANEL'S EDGE, as profiles for DeckMesh.Rim: (how far in from the outside, height above the panel)
    private const float LineInset = 0.085f;            // where the rim ends and the brass line starts
    private static readonly Vector2[] RimProfile = { new(0f, -0.05f), new(0f, 0.045f), new(0.012f, 0.056f), new(0.05f, 0.056f), new(0.062f, 0.05f), new(LineInset, -0.01f) };
    private static readonly Vector2[] LineProfile = { new(0f, -0.01f), new(0f, 0.014f), new(0.008f, 0.02f), new(0.026f, 0.02f), new(0.034f, 0.014f), new(0.034f, -0.01f) };

    // THE SOFT SHADOW on the table round its foot
    private const float ShadowReach = 0.75f;

    // WHERE THINGS SIT ON THE PANEL (x across)
    public const float PowerX = -3.2f;
    public const float RockerX = -0.85f;

    // POWER BUTTON
    private const float CollarRadius = 0.42f, CollarLength = 0.06f;
    private const float CapRadius = 0.3f, CapLength = 0.12f;
    private const float DomeHeight = 0.04f;            // how far the top swells above the cap's side
    private const float PushTravel = 0.06f;            // how far the cap sinks when pressed (Projector.ButtonPush)
    private static readonly Vector2[] CollarProfile = { new(0f, -0.01f), new(0.01f, 0.035f), new(0.035f, CollarLength), new(0.07f, 0.066f), new(0.095f, 0.055f), new(0.11f, 0f) };
    private static readonly Vector2[] CapProfile =    // up its side, round the edge and over the dome to the middle
    {
        new(0f, -0.05f), new(0f, 0.085f), new(0.008f, 0.108f), new(0.026f, 0.125f), new(0.055f, 0.136f),
        new(0.12f, 0.148f), new(0.2f, 0.156f), new(CapRadius, CapLength + DomeHeight),
    };
    private const float HitHalf = 0.42f;
    private const float LogoHalfHeight = 0.19f;        // the crest on the cap
    private const float GlowStrength = 0.6f;           // the soft glow round it, against the crest's own light
    private static readonly Color DimLogo = new Color(236, 214, 196, 255);    // printed cream on the red while off

    // COLORS (room.fs adds the surfaces: satin plastic body, Bakelite collar, veneer front, brass line, glazed red cap, cloth cord)
    private static readonly Color Body = new Color(34, 32, 32, 255);
    internal static readonly Color Panel = new Color(17, 16, 17, 255);        // the sunk panel the controls and words sit on
    private static readonly Color Wood = new Color(158, 90, 46, 255);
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

    private Model body, wood, leftCheek, rightCheek, rim, line, collar, cap;
    private Texture2D glowTexture;    // the crest blurred, its glow on the cap
    private Texture2D logoTexture;    // white; tinted cream while the box is off and the hologram color while it is on

    // A spot on the control panel: x across, v up the panel. Controls sit on it with their own z pointing along FaceNormal.
    public static Vector3 FacePoint(float x, float v) => FaceCenter + Vector3.UnitX * x + FaceUp * v;

    public void Load(Shader roomShader)
    {
        Vector3 at = new Vector3(0f, Backdrop.TableY, 0f);
        body = DeckMesh.Slab(SideProfile(), at, Width / 2f - CheekWidth + 0.01f, 0f, roomShader);
        wood = DeckMesh.Slab(DeckMesh.Rounded((8.40f, 0.07f, 0f), (8.68f, 0.07f, 0.02f), (8.60f, 0.47f, 0.02f), (8.50f, 0.585f, 0.03f), (8.40f, 0.585f, 0.02f)),
                             at, Width / 2f - CheekWidth, 0f, roomShader);
        Vector2[] cheek = DeckMesh.Rounded((8.74f, 0f, 0.02f), (8.65f, 0.53f, 0.03f), (8.53f, 0.63f, 0.05f), (7.47f, 0.665f, 0.05f), (7.39f, 0.745f, 0.04f),
                                           (6.10f, 1.135f, 0.06f), (5.95f, 1.03f, 0.06f), (5.95f, 0f, 0.02f));
        leftCheek = DeckMesh.Slab(cheek, at - Vector3.UnitX * (Width - CheekWidth) / 2f, CheekWidth / 2f, CheekBevel, roomShader);
        rightCheek = DeckMesh.Slab(cheek, at + Vector3.UnitX * (Width - CheekWidth) / 2f, CheekWidth / 2f, CheekBevel, roomShader);
        float halfX = Width / 2f - CheekWidth, halfV = PanelLength / 2f;
        rim = DeckMesh.Rim(halfX, halfV, 0.02f, RimProfile, roomShader);
        line = DeckMesh.Rim(halfX - LineInset, halfV - LineInset, 0.02f, LineProfile, roomShader);
        collar = DeckMesh.Rim(CollarRadius, CollarRadius, CollarRadius, CollarProfile, roomShader);
        cap = DeckMesh.Rim(CapRadius, CapRadius, CapRadius, CapProfile, roomShader);
        logoTexture = CrestShape.MakeTexture();
        glowTexture = CrestShape.MakeGlow();
    }

    public void Unload()
    {
        foreach (Model part in new[] { body, wood, leftCheek, rightCheek, rim, line, collar, cap }) Raylib.UnloadModel(part);
        Raylib.UnloadTexture(logoTexture);
        Raylib.UnloadTexture(glowTexture);
    }

    // The body's side profile as (z, height) points: the plain part behind the wood front, back along the ribbed top
    // (each rib a rounded bump, then a groove), up the step, along the control panel, down the back, and along the bottom.
    private static Vector2[] SideProfile()
    {
        List<Vector2> points = new() { new(8.62f, 0f), new(8.62f, 0.1f), new(8.42f, 0.1f), new(8.42f, 0.5f) };
        float period = (RibStartZ - RibEndZ) / Ribs;
        for (int i = 0; i < Ribs; i++)
            for (int k = 0; k <= RibCurveSteps; k++)
            {
                float a = MathF.PI * k / RibCurveSteps, start = RibStartZ - i * period;
                float z = start - period * RibShare * (1f - MathF.Cos(a)) / 2f;
                float floor = RibStartY + (RibEndY - RibStartY) * (RibStartZ - z) / (RibStartZ - RibEndZ);
                points.Add(new Vector2(z, floor + RibHeight * MathF.Sqrt(MathF.Max(0f, MathF.Sin(a)))));
            }
        points.Add(new Vector2(RibEndZ, RibEndY));
        points.Add(new Vector2(PanelFrontZ + 0.02f, RibEndY));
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

        // The black body with its cheeks, the rim and the sunk panel in it, and the power button's collar
        Vector3 b = FacePoint(PowerX, 0f);
        DrawTableShadow();
        Vector3 middle = FacePoint(0f, 0f);
        backdrop.SetMaterial(RoomMaterial.Satin);
            foreach (Model part in new[] { body, leftCheek, rightCheek }) Raylib.DrawModel(part, Vector3.Zero, 1f, Body);
            UnitShapes.ModelTurned(rim, middle, FaceRot, Body);
            shapes.BoxTurned(middle, new Vector3(Width - CheekWidth * 2f - 0.1f, PanelLength - 0.1f, 0.004f), Panel, FaceRot);
        backdrop.SetMaterial(RoomMaterial.Bakelite);
            UnitShapes.ModelTurned(collar, b, FaceRot, Body);

        // The wood front, and the brass line round the panel
        backdrop.SetMaterial(RoomMaterial.Veneer);
            Raylib.DrawModel(wood, Vector3.Zero, 1f, Wood);
        backdrop.SetMaterial(RoomMaterial.Brass);
            UnitShapes.ModelTurned(line, middle, FaceRot, Palette.MetalBrass);

        // The cord from the puck's foot to the deck's back, lying on the table
        float cordFrom = Pedestal.HalfSize;
        backdrop.SetMaterial(RoomMaterial.Cloth);
            shapes.CylinderAlong(new Vector3(0f, Backdrop.TableY + 0.07f, cordFrom), Vector3.UnitZ, 0.07f, BackZ - cordFrom + 0.1f, Cord);

        // The red cap with its domed top, sinking when pressed
        float push = projector.ButtonPush * PushTravel;
        Vector3 capBase = b + FaceNormal * (CollarLength - push);
        Vector3 capTop = capBase + FaceNormal * CapLength;
        backdrop.SetMaterial(RoomMaterial.Glaze);
            UnitShapes.ModelTurned(cap, capBase, FaceRot, CapRed);
        backdrop.SetMaterial(RoomMaterial.Paint);

        // The Birb Cube logo on the dome: printed cream while off, then the hologram color
        Vector3 domeTop = capTop + FaceNormal * DomeHeight;
        DrawLogo(logoTexture, domeTop + FaceNormal * 0.003f, Palette.Mix(DimLogo, glowColor, projector.Lens));

        // Its glow, lit with the box and a little on hover so it reads as a button
        float glow = MathF.Min(1f, projector.Lens + (projector.LogoHovered ? 0.35f : 0f));
        if (glow > 0f)
        {
            HologramRenderer.BeginGlowDrawing();
                DrawLogo(logoTexture, domeTop + FaceNormal * 0.007f, Raylib.Fade(glowColor, glow));
                DrawLogo(glowTexture, domeTop + FaceNormal * 0.010f, Raylib.Fade(glowColor, glow * GlowStrength), grow: CrestShape.GlowGrow);
            HologramRenderer.EndGlowDrawing();
        }
    }

    // A soft dark patch on the table round the deck's foot, fading outward.
    private static void DrawTableShadow()
    {
        float y = Backdrop.TableY + 0.018f, x0 = -Width / 2f + 0.1f, x1 = Width / 2f - 0.1f, z0 = BackZ + 0.1f, z1 = FrontZ;
        Vector3[] inner = { new(x0, y, z0), new(x0, y, z1), new(x1, y, z1), new(x1, y, z0) };
        const int Steps = 6;
        List<(Vector3 P, Vector3 Out)> ring = new();
        for (int c = 0; c < 4; c++)
            for (int k = 0; k <= Steps; k++)
            {
                float a = -MathF.PI / 2f - (c + (float)k / Steps) * MathF.PI / 2f;
                ring.Add((inner[c], new Vector3(MathF.Cos(a), 0f, MathF.Sin(a))));
            }
        Rlgl.Begin(DrawMode.Quads);
        for (int i = 0; i < ring.Count; i++)
        {
            var (p, o) = ring[i]; var (q, w) = ring[(i + 1) % ring.Count];
            float[] share = { 0f, 0.35f, 1f }; int[] dark = { 150, 60, 0 };    // how far out, and how dark there
            for (int s = 0; s < 2; s++)
            {
                Vector3 a = p + o * ShadowReach * share[s], b = p + o * ShadowReach * share[s + 1], c = q + w * ShadowReach * share[s + 1], d = q + w * ShadowReach * share[s];
                Rlgl.Color4ub(0, 0, 0, (byte)dark[s]); Rlgl.Vertex3f(a.X, a.Y, a.Z);
                Rlgl.Color4ub(0, 0, 0, (byte)dark[s + 1]); Rlgl.Vertex3f(b.X, b.Y, b.Z); Rlgl.Vertex3f(c.X, c.Y, c.Z);
                Rlgl.Color4ub(0, 0, 0, (byte)dark[s]); Rlgl.Vertex3f(d.X, d.Y, d.Z);
            }
        }
        Rlgl.End();
        Rlgl.DrawRenderBatchActive();
    }

    // The logo as a textured square on the cap, keeping the image's shape and standing in face space.
    // center: where its middle floats, just off the cap. grow: 1 is its normal size.
    private static void DrawLogo(Texture2D picture, Vector3 center, Color tint, float grow = 1f)
    {
        float halfHeight = LogoHalfHeight * grow;
        Vector3 right = Vector3.UnitX * (halfHeight * picture.Width / picture.Height);
        Vector3 up = FaceUp * halfHeight;

        Rlgl.SetTexture(picture.Id);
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
