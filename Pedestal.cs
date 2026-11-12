using System.Numerics;
using Raylib_cs;

// The Halo Puck under the hologram: a small, dark walnut puck on the table with a brass emitter on top,
// and a satin brass compass ring floating above it at the rim height.
//  - the puck: a brass foot band, a round walnut body with a softened top edge (one lathe mesh each)
//  - the emitter on top: a short brass housing holding the projector lens, throwing the beams up to the cube (see FieldEdges)
//  - a little bird inlaid flush in the walnut at the front: mother-of-pearl, with an abalone wing and a dark wood eye
//    (InlayMesh). Decoration only: the power button and the rocker are on the control deck (ControlDeck).
//  - the ring floats on its own (nothing touches it): a faint glow under it while the box is on. Its size follows the
//    cube's width, so the cube is never narrower than the ring. On it, turning with the hologram: notches around its
//    side, the compass letters and build name printed on its top.
// The puck itself never turns, so the logo always faces the player.
// Angles are measured around the puck; PI/2 is straight out the front (+Z), where the logo is.
//
// It's a real object in the room: drawn right after the Backdrop, lit by room.fs (walnut, brass and pearl materials),
// and the hologram is laid over it afterward. The lights built into it (lens, ring glow)
// follow the power.
public class Pedestal
{
    // PUCK: the radius of its body. (It used to be the old cabinet's radius, borrowed from the cube's size.)
    public const float HalfSize = 1.5f;
    private const float FootHeight = 0.2f;        // the brass band at the bottom
    private const float FootFlare = 1.08f;        // the foot's radius as a share of the body's
    private const float PuckTop = -1.2f;          // the top of the walnut body, in room height (the table is Backdrop.TableY)
    private const float TopBevel = 0.07f;         // how much the top edge is rounded off

    // RING: floats where the old rim was (top at 0, which is also where the cube's lift is measured from).
    private const float RingBottom = -0.25f;
    private const float RingTop = 0f;
    private const float RingShare = 0.91f;        // the ring's outer radius as a share of the cube's half width
    private const float RingInnerShare = 0.865f;  // its inner radius as a share of the outer one (keeps the letters' proportions)
    private const float LightReachPast = 0.3f;    // the lens light reaches this far past the ring's outer edge

    // EMITTER: a brass housing on the puck top; the lens sits in it
    private const float EmitterRadius = 0.55f;
    private const float EmitterHeight = 0.25f;
    private const float LensRadius = 0.26f;
    private const float LensRise = 0.35f;         // the lens's middle, above the puck top

    // BIRD INLAY: a songbird facing right, as an outline about 1 across and 0.5 tall, centered on the front
    private const float InlayWidth = 0.8f;        // room units across
    private const float InlayY = -1.9f;           // its middle's height
    private static readonly Color Pearl = new Color(236, 230, 218, 255);
    private static readonly Color Abalone = new Color(104, 146, 156, 255);
    private static readonly Color EyeWood = new Color(34, 21, 13, 255);
    private static readonly Vector2[] BirdOutline =
    {
        new(0.50f, 0.17f), new(0.38f, 0.12f), new(0.34f, 0.07f), new(0.33f, 0.00f), new(0.28f, -0.10f),     // beak, throat, breast
        new(0.18f, -0.18f), new(0.05f, -0.22f), new(-0.10f, -0.20f), new(-0.20f, -0.14f),                  // belly
        new(-0.36f, -0.12f), new(-0.50f, -0.14f), new(-0.48f, -0.06f), new(-0.30f, -0.02f),                // tail
        new(-0.18f, 0.06f), new(-0.05f, 0.13f), new(0.12f, 0.18f), new(0.20f, 0.25f), new(0.27f, 0.27f),   // back, nape, crown
        new(0.34f, 0.24f), new(0.38f, 0.21f),                                                              // forehead
    };
    private static readonly Vector2[] WingOutline =
    {
        new(0.14f, 0.08f), new(0.02f, 0.10f), new(-0.12f, 0.06f), new(-0.25f, -0.03f),
        new(-0.14f, -0.06f), new(0.00f, -0.09f), new(0.12f, -0.06f), new(0.17f, 0.02f),
    };
    private static readonly Vector2 EyeSpot = new(0.30f, 0.19f);
    private const float EyeRadius = 0.022f;

    // Satin brass and walnut throughout (Palette.MetalBrass, Palette.Walnut); room.fs gives them their surfaces.
    private static readonly Color Seam = Palette.BrassDark;
    private static readonly Color Glass = new Color(16, 24, 28, 255);
    private static readonly Color Engraving = Palette.BrassDark;

    // The foot, body and ring are each one mesh, built once at load (see LatheMesh). The ring is built with an outer
    // radius of 1 and scaled when drawn, since its size follows the cube.
    private Model footModel, bodyModel, ringModel;
    private Model inlayBody, inlayWing, inlayEye;    // the bird, bent onto the puck's front (see InlayMesh)

    // Both strips wrap once around the ring: the notches around its side, the letters and name on its top.
    private const int BezelTextureWidth = 2048, BezelTextureHeight = 64;
    private const int TopTextureWidth = 4096, TopTextureHeight = 112;
    private RenderTexture2D bezelTexture;
    private RenderTexture2D topTexture;

    public void Load(Shader roomShader)
    {
        bezelTexture = Raylib.LoadRenderTexture(BezelTextureWidth, BezelTextureHeight);
        topTexture = Raylib.LoadRenderTexture(TopTextureWidth, TopTextureHeight);
        Raylib.SetTextureFilter(bezelTexture.Texture, TextureFilter.Bilinear);
        Raylib.SetTextureFilter(topTexture.Texture, TextureFilter.Bilinear);
        Raylib.SetTextureWrap(bezelTexture.Texture, TextureWrap.Repeat);    // so the strips can scroll around
        Raylib.SetTextureWrap(topTexture.Texture, TextureWrap.Repeat);
        RenderNotches(bezelTexture);
        RenderTop(topTexture, GameEngine.Version.ToUpper());

        BuildBody(roomShader);
        BuildInlay(roomShader);
    }

    public void Unload()
    {
        Raylib.UnloadRenderTexture(bezelTexture);
        Raylib.UnloadRenderTexture(topTexture);
        Raylib.UnloadModel(footModel);
        Raylib.UnloadModel(bodyModel);
        Raylib.UnloadModel(ringModel);
        Raylib.UnloadModel(inlayBody);
        Raylib.UnloadModel(inlayWing);
        Raylib.UnloadModel(inlayEye);
    }

    // The inlaid bird: pearl body, abalone wing on it, dark wood eye on top, each a hair prouder than the last
    // so they never flicker against each other.
    private void BuildInlay(Shader roomShader)
    {
        float front = MathF.PI / 2f;
        inlayBody = InlayMesh.Build(BirdOutline, InlayWidth, front, InlayY, HalfSize + 0.004f, roomShader);
        inlayWing = InlayMesh.Build(WingOutline, InlayWidth, front, InlayY, HalfSize + 0.008f, roomShader);
        inlayEye = InlayMesh.Build(InlayMesh.Circle(EyeSpot, EyeRadius), InlayWidth, front, InlayY, HalfSize + 0.012f, roomShader);
    }

    // The three pieces as side profiles (radius, height), spun into meshes.
    private void BuildBody(Shader roomShader)
    {
        const int Segments = 128;
        float r = HalfSize;
        float footTop = Backdrop.TableY + FootHeight;

        // The brass foot band: up its outside, then in across its top ledge
        footModel = LatheMesh.Build(new[]
        {
            new Vector2(r * FootFlare, Backdrop.TableY),
            new Vector2(r * FootFlare, footTop),
            new Vector2(r, footTop),
        }, Segments, roomShader);

        // The walnut body: up its side, round the top edge, in across the flat top to the middle
        bodyModel = LatheMesh.Build(new[]
        {
            new Vector2(r, footTop),
            new Vector2(r, PuckTop - TopBevel),
            new Vector2(r - TopBevel, PuckTop),
            new Vector2(0f, PuckTop),
        }, Segments, roomShader);

        // The brass ring at unit size: under its bottom, up its outside, across its top, down its inner wall
        ringModel = LatheMesh.Build(new[]
        {
            new Vector2(RingInnerShare, RingBottom),
            new Vector2(1f, RingBottom),
            new Vector2(1f, RingTop),
            new Vector2(RingInnerShare, RingTop),
            new Vector2(RingInnerShare, RingBottom),
        }, Segments, roomShader);
    }

    // Notches every 10 degrees, taller every 30, tallest at the four compass points.
    // They line up with the letters on top, which sit at the same spots on their strip.
    private static void RenderNotches(RenderTexture2D target)
    {
        const int Notches = 36;
        float spacing = BezelTextureWidth / (float)Notches;

        Raylib.BeginTextureMode(target);
            Raylib.ClearBackground(Color.Blank);
            for (int i = 0; i < Notches; i++)
            {
                int x = (int)(i * spacing);
                int height = i % 9 == 0 ? 56 : i % 3 == 0 ? 40 : 22;
                // Drawn at both ends too, so a notch on the seam isn't cut in half
                Raylib.DrawRectangle(x - 3, (BezelTextureHeight - height) / 2, 6, height, Engraving);
                Raylib.DrawRectangle(x - 3 + BezelTextureWidth, (BezelTextureHeight - height) / 2, 6, height, Engraving);
            }
        Raylib.EndTextureMode();
    }

    // The top of the ring: the four letters a quarter turn apart, and the build name between N and W.
    // Left to right the letters go N W S E: as the hologram turns right, the letter on its left side
    // comes to the front, so the front letter shows the direction you're looking into the box.
    private static void RenderTop(RenderTexture2D target, string name)
    {
        string[] letters = { "N", "W", "S", "E" };
        float quarter = TopTextureWidth / 4f;
        const int LetterSize = 90;

        Raylib.BeginTextureMode(target);
            Raylib.ClearBackground(Color.Blank);
            for (int i = 0; i < 4; i++)
            {
                int half = UiText.Measure(letters[i], LetterSize) / 2;
                int y = (TopTextureHeight - LetterSize) / 2;
                // Drawn at both ends too, so N on the seam isn't cut in half
                UiText.Draw(letters[i], (int)(i * quarter) - half, y, LetterSize, Engraving);
                UiText.Draw(letters[i], (int)(i * quarter) - half + TopTextureWidth, y, LetterSize, Engraving);
            }

            // Shrink the name until it fits in the gap between two letters
            int size = 60;
            while (size > 10 && UiText.Measure(name, size) > quarter - 260) size -= 2;
            int width = UiText.Measure(name, size);
            UiText.Draw(name, (int)(quarter / 2f) - width / 2, (TopTextureHeight - size) / 2, size, Engraving);
        Raylib.EndTextureMode();
    }

    // ---------------- WHERE THINGS ARE ----------------

    // The ring's outer radius: a share of the cube's half width, so the Width slider can't make the cube narrower than it.
    public static float RingOuter(ViewWindow view) => view.HalfWidth * RingShare;

    // Where the projector lens sits, in room space: in the emitter on top of the puck.
    public static Vector3 LensSpot() => new Vector3(0f, PuckTop + LensRise, 0f);

    // How far from the middle the lens's light reaches (room.fs): enough to light the puck's top and the ring's underside.
    public static float LightReach(ViewWindow view) => RingOuter(view) + LightReachPast;

    // A spot on top of the ring, just in from its outer edge, at this angle (PI/2 is the front).
    // outward: straight out from the middle at that spot.
    public static Vector3 RingTopSpot(ViewWindow view, float angle, out Vector3 outward)
    {
        outward = new Vector3(MathF.Cos(angle), 0f, MathF.Sin(angle));
        float radius = RingOuter(view) - 0.2f;
        return outward * radius + new Vector3(0f, RingTop, 0f);
    }

    // ---------------- DRAW (in the room pass, inside BeginMode3D) ----------------

    // shapes: the Backdrop's room-lit shapes. ringYaw: how far the ring is turned (the birds' or the
    // store's turn, whichever the box is showing). glowColor: the hologram color, for everything that lights up.
    // projector: how far the box is switched on; the built-in lights follow its Lens level.
    public void Draw(Backdrop backdrop, ViewWindow view, float ringYaw, Color glowColor, Projector projector)
    {
        UnitShapes shapes = backdrop.Shapes;
        float ringOuter = RingOuter(view);
        float ringInner = ringOuter * RingInnerShare;
        Vector3 lens = LensSpot();
        float power = projector.Lens;

        // The walnut body, and the inlay's dark wood eye
        backdrop.SetMaterial(RoomMaterial.Walnut);
            Raylib.DrawModel(bodyModel, Vector3.Zero, 1f, Palette.Walnut);
            Raylib.DrawModel(inlayEye, Vector3.Zero, 1f, EyeWood);
            DrawStats.CountModel();
            DrawStats.CountModel();
        // The inlaid bird: mother-of-pearl with an abalone wing
        backdrop.SetMaterial(RoomMaterial.Pearl);
            Raylib.DrawModel(inlayBody, Vector3.Zero, 1f, Pearl);
            Raylib.DrawModel(inlayWing, Vector3.Zero, 1f, Abalone);
            DrawStats.CountModel();
            DrawStats.CountModel();
        // The brass: the compass ring floating on its own (its model has an outer radius of 1), the foot band and the emitter
        backdrop.SetMaterial(RoomMaterial.Brass);
            Raylib.DrawModelEx(ringModel, Vector3.Zero, Vector3.UnitY, 0f, new Vector3(ringOuter, 1f, ringOuter), Palette.MetalBrass);
            Raylib.DrawModel(footModel, Vector3.Zero, 1f, Palette.MetalBrass);
            DrawStats.CountModel();
            DrawStats.CountModel();
            DrawEmitter(shapes, lens);
        backdrop.SetMaterial(RoomMaterial.Paint);

        // Unlit details: seams, printed markings and the lens
        Raylib.DrawCylinderWires(new Vector3(0, RingBottom, 0), ringOuter, ringOuter, 0.001f, 64, Seam);
        Raylib.DrawCylinderWires(new Vector3(0, RingTop, 0), ringOuter, ringOuter, 0.01f, 64, Seam);
        DrawRingMarkings(ringOuter, ringInner, ringYaw);
        Raylib.DrawSphereEx(lens, LensRadius, 14, 14, Palette.Mix(Glass, glowColor, power));

        // Glow: the lens's halo and the faint light under the ring that seems to hold it up
        HologramRenderer.BeginGlowDrawing();
            if (power > 0f)
            {
                Raylib.DrawSphereEx(lens, LensRadius * 2.4f, 12, 12, Raylib.Fade(glowColor, 0.4f * power));
            }
            if (projector.Beams > 0f)
            {
                Vector3 under = new Vector3(0, RingBottom - 0.03f, 0);
                float middle = (ringOuter + ringInner) / 2f;
                Raylib.DrawCylinderWires(under, ringOuter * 0.98f, ringOuter * 0.98f, 0.01f, 64, Raylib.Fade(glowColor, 0.35f * projector.Beams));
                Raylib.DrawCylinderWires(under, middle, middle, 0.01f, 64, Raylib.Fade(glowColor, 0.2f * projector.Beams));
                Raylib.DrawCylinderWires(under, ringInner * 1.02f, ringInner * 1.02f, 0.01f, 64, Raylib.Fade(glowColor, 0.35f * projector.Beams));
            }
        HologramRenderer.EndGlowDrawing();
    }

    // A short brass housing on the puck's top holding the lens, with a collar around the lens aimed at the cube.
    private static void DrawEmitter(UnitShapes shapes, Vector3 lens)
    {
        shapes.Cylinder(new Vector3(0f, PuckTop, 0f), EmitterRadius, EmitterHeight, Palette.MetalBrass);
        Vector3 aim = Vector3.Normalize(new Vector3(0f, HoloCamera.HoloLift, 0f) - lens);
        shapes.CylinderAlong(lens - aim * 0.12f, aim, LensRadius * 1.3f, 0.16f, Palette.MetalBrass);
    }

    // ---------------- RING MARKINGS ----------------

    // Both strips slide around together as the hologram turns.
    private void DrawRingMarkings(float outerRadius, float innerRadius, float yaw)
    {
        float front = MathF.PI / 2f;
        float fullTurn = MathF.PI * 2f;

        // u = which part of the strip shows at each angle. The strip is read left to right, and
        // left is the bigger angle, so u runs opposite to the angle. Adding yaw makes it turn with the box.
        Func<float, float> uAt = angle => (front - angle - yaw) / fullTurn;

        DrawBand(bezelTexture.Texture, RingBottom + 0.01f, RingTop - 0.01f, outerRadius + 0.005f, uAt, Color.White);
        DrawTopRing(topTexture.Texture, RingTop + 0.004f, innerRadius, outerRadius, uAt, Color.White);
    }

    private const int RingSegments = 128;

    // A strip of texture wrapped once around the ring, like a label on a can.
    // uAt tells which part of the texture goes at each angle.
    private static void DrawBand(Texture2D texture, float bottom, float top, float radius,
                                 Func<float, float> uAt, Color tint)
    {
        float step = MathF.PI * 2f / RingSegments;

        Rlgl.SetTexture(texture.Id);
        Rlgl.Begin(DrawMode.Quads);
        Rlgl.Color4ub(tint.R, tint.G, tint.B, tint.A);
        for (int i = 0; i < RingSegments; i++)
        {
            float a0 = i * step;
            float a1 = a0 + step;
            float x0 = MathF.Cos(a0) * radius, z0 = MathF.Sin(a0) * radius;
            float x1 = MathF.Cos(a1) * radius, z1 = MathF.Sin(a1) * radius;

            // Render textures are stored upside down, so the top edge uses v = 1.
            // Corners go counter-clockwise as seen from outside, so the band faces out.
            Rlgl.TexCoord2f(uAt(a1), 1); Rlgl.Vertex3f(x1, top, z1);
            Rlgl.TexCoord2f(uAt(a1), 0); Rlgl.Vertex3f(x1, bottom, z1);
            Rlgl.TexCoord2f(uAt(a0), 0); Rlgl.Vertex3f(x0, bottom, z0);
            Rlgl.TexCoord2f(uAt(a0), 1); Rlgl.Vertex3f(x0, top, z0);
        }
        Rlgl.End();
        Rlgl.SetTexture(0);
    }

    // A flat ring of texture lying face-up, from innerRadius to outerRadius, like print on a record.
    // The top of the text points inward, so it reads upright from outside the ring.
    private static void DrawTopRing(Texture2D texture, float y, float innerRadius, float outerRadius,
                                    Func<float, float> uAt, Color tint)
    {
        float step = MathF.PI * 2f / RingSegments;

        Rlgl.SetTexture(texture.Id);
        Rlgl.Begin(DrawMode.Quads);
        Rlgl.Color4ub(tint.R, tint.G, tint.B, tint.A);
        Rlgl.Normal3f(0, 1, 0);
        for (int i = 0; i < RingSegments; i++)
        {
            float a0 = i * step;
            float a1 = a0 + step;
            float c0 = MathF.Cos(a0), s0 = MathF.Sin(a0);
            float c1 = MathF.Cos(a1), s1 = MathF.Sin(a1);

            // Render textures are stored upside down, so the inner edge (top of the text) uses v = 1.
            // Corners go counter-clockwise as seen from above, so the ring faces up.
            Rlgl.TexCoord2f(uAt(a0), 0); Rlgl.Vertex3f(c0 * outerRadius, y, s0 * outerRadius);
            Rlgl.TexCoord2f(uAt(a0), 1); Rlgl.Vertex3f(c0 * innerRadius, y, s0 * innerRadius);
            Rlgl.TexCoord2f(uAt(a1), 1); Rlgl.Vertex3f(c1 * innerRadius, y, s1 * innerRadius);
            Rlgl.TexCoord2f(uAt(a1), 0); Rlgl.Vertex3f(c1 * outerRadius, y, s1 * outerRadius);
        }
        Rlgl.End();
        Rlgl.SetTexture(0);
    }
}
