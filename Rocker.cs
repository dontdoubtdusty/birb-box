using System.Numerics;
using Raylib_cs;

// The BIRB / SHOP rocker switch on the control deck's panel (ControlDeck), beside the power button.
// A chunky lit panel rocker: one curved paddle that tips side to side, the left half for the birds, the right for the shop.
// The half for the scene the box is showing (or heading to) is pushed in and lit from inside in the hologram color;
// the other half sticks out, dark smoked resin. Pressing the raised half switches scenes (the fog swallow in BoxMode).
// It only works while the box is fully on. It snaps over on a spring, so it overshoots a little and settles.
//
// It sits in a brass bezel, like the other fittings, with a thick black Bakelite frame inside it; the paddle stands
// proud of the frame, and its pushed-in end sinks into it. The words BIRB and SHOP are brass lettering on the deck
// either side; the lit side's word glows.
// Rocker space ("local"): X to the right along the deck, Y up the panel, Z straight out of it, (0, 0, 0) on the panel
// at the middle of the switch. ControlDeck.FaceRot and FacePoint turn it into room space. The deck never moves,
// so neither does the switch.
// State (hover, tilt) changes in Update; Draw only reads it.
public class Rocker
{
    // SIZES (rocker space units)
    private const float BezelWidth = 1.34f, BezelHeight = 0.66f, BezelDepth = 0.05f;
    private const float BezelSink = 0.02f;          // how far the bezel's back sinks into the deck
    private const float FrameWidth = 1.18f, FrameHeight = 0.52f;
    private const float FrameTop = 0.11f;           // the frame's top, out from the panel; the paddle tips around a line here
    private const float PaddleHalfWidth = 0.5f, PaddleHeight = 0.38f;
    private const float PaddleBottom = -0.04f;      // the paddle's underside, below the pivot (so a pushed-in end sinks into the frame)
    private const float PaddleMiddle = 0.07f;       // its top surface above the pivot: lowest in the middle...
    private const float PaddleCurve = 0.05f;        // ...rising this much more at each end (a shallow dish)
    private const float SeamGap = 0.006f;           // half the gap between the two halves
    private const int CurveSteps = 10;

    // THE WORDS either side, on the deck
    private const float WordGap = 1.15f;            // from the switch's middle to each word's middle, along the panel
    private const float WordWidth = 0.7f, WordHeight = 0.24f;
    private const float WordLift = 0.012f;          // a hair out from the panel
    internal static readonly Color WordBrass = new Color(170, 134, 78, 255);

    // FEEL: a spring that snaps the paddle over, overshoots a little and settles
    private const float TiltDegrees = 10f;          // how far each half sticks out or sinks in
    private const float Stiffness = 1600f;          // how hard the spring pulls (higher snaps faster)
    private const float Damping = 40f;              // how quickly the wobble dies (lower overshoots more)
    private const float HeldShare = 0.35f;          // holding the raised half down tips it this share of the way over

    // COLORS (room.fs: brass bezel, Bakelite frame, glazed resin paddle)
    internal static readonly Color Frame = new Color(16, 14, 13, 255);
    private static readonly Color Smoke = new Color(40, 38, 44, 255);           // the paddle unlit: dark smoked resin
    private const float LitShare = 0.85f;           // how far a lit half's color goes toward the hologram color

    // LABELS: one texture, BIRB in the left half, SHOP in the right; each half matches a word's shape
    private const int LabelWidth = 512, LabelHeight = 88;
    private RenderTexture2D labels;
    private Model leftHalf, rightHalf;              // the paddle's two halves, built around the pivot

    // STATE
    public BoxScene? Hovered { get; private set; }  // the half the mouse is over, if any
    private float tilt;                             // degrees; positive pushes the right (SHOP) half in
    private float tiltSpeed;                        // degrees per second, for the spring

    public void Load(Shader roomShader)
    {
        labels = Raylib.LoadRenderTexture(LabelWidth, LabelHeight);
        Raylib.SetTextureFilter(labels.Texture, TextureFilter.Bilinear);
        Raylib.BeginTextureMode(labels);
            Raylib.ClearBackground(Color.Blank);
            DrawLabelWord("BIRB", 0);
            DrawLabelWord("SHOP", LabelWidth / 2);
        Raylib.EndTextureMode();

        leftHalf = ExtrudeMesh.Build(HalfProfile(-1f), Vector3.Zero, Vector3.UnitX, Vector3.UnitZ, PaddleHeight / 2f, roomShader);
        rightHalf = ExtrudeMesh.Build(HalfProfile(1f), Vector3.Zero, Vector3.UnitX, Vector3.UnitZ, PaddleHeight / 2f, roomShader);
        tilt = -TiltDegrees;    // the box starts on the birbs
    }

    public void Unload()
    {
        Raylib.UnloadRenderTexture(labels);
        Raylib.UnloadModel(leftHalf);
        Raylib.UnloadModel(rightHalf);
    }

    // White text centered in one half of the label texture, shrunk until it fits with a margin.
    private static void DrawLabelWord(string word, int left)
    {
        int half = LabelWidth / 2;
        int size = 60;
        while (size > 20 && (UiText.Measure(word, size) > half * 0.8f || size * 1.1f > LabelHeight * 0.9f)) size -= 2;
        int x = left + (half - UiText.Measure(word, size)) / 2;
        int y = (LabelHeight - (int)(size * 1.1f)) / 2;
        UiText.Draw(word, x, y, size, Color.White);
    }

    // The top of the paddle above the pivot, at x across it: a shallow dish, higher toward the ends.
    private static float PaddleTop(float x) => PaddleMiddle + PaddleCurve * (x / PaddleHalfWidth) * (x / PaddleHalfWidth);

    // One half of the paddle's profile as (x, out) points: side: -1 left, 1 right.
    private static Vector2[] HalfProfile(float side)
    {
        List<Vector2> points = new()
        {
            new Vector2(side * SeamGap, PaddleBottom),
            new Vector2(side * PaddleHalfWidth, PaddleBottom),
        };
        for (int i = CurveSteps; i >= 0; i--)
        {
            float x = side * (SeamGap + (PaddleHalfWidth - SeamGap) * i / CurveSteps);
            points.Add(new Vector2(x, PaddleTop(x)));
        }
        return points.ToArray();
    }

    // ---------------- WHERE IT IS (shared by Update and Draw) ----------------

    // Rocker space to room space: a point, and a direction.
    private static Vector3 Origin => ControlDeck.FacePoint(ControlDeck.RockerX, 0f);
    private static Vector3 ToRoom(Vector3 local) => Origin + Vector3.Transform(local, ControlDeck.FaceRot);
    private static Vector3 DirToRoom(Vector3 local) => Vector3.Transform(local, ControlDeck.FaceRot);

    private static void Vertex(Vector3 v) => Rlgl.Vertex3f(v.X, v.Y, v.Z);

    // The paddle's own turn in rocker space: tipped around the panel's up axis, so one half sticks out and the other sinks in.
    private static Quaternion TipTurn(float tiltDegrees) => Quaternion.CreateFromAxisAngle(Vector3.UnitY, tiltDegrees * Raylib.DEG2RAD);

    // Which half a room-space ray points at, if it hits the switch at all.
    // The ray is moved into rocker space, where the switch is a plain box.
    public static bool RayHits(Ray roomRay, out BoxScene half)
    {
        Quaternion unturn = Quaternion.Inverse(ControlDeck.FaceRot);
        Ray local = new Ray(Vector3.Transform(roomRay.Position - Origin, unturn), Vector3.Transform(roomRay.Direction, unturn));
        Vector3 min = new Vector3(-BezelWidth / 2f, -BezelHeight / 2f, -0.05f);
        Vector3 max = new Vector3(BezelWidth / 2f, BezelHeight / 2f, FrameTop + PaddleMiddle + PaddleCurve + 0.15f);    // reaches past the raised end
        RayCollision hit = Raylib.GetRayCollisionBox(local, new BoundingBox(min, max));
        half = hit.Point.X < 0f ? BoxScene.Birds : BoxScene.Store;
        return hit.Hit;
    }

    // Where a fingertip goes to press this half: on its top, halfway out, as the paddle is tipped right now.
    public Vector3 FacePoint(BoxScene half, out Vector3 facing)
    {
        Quaternion tip = TipTurn(tilt);
        Vector3 capRight = Vector3.Transform(Vector3.UnitX, tip);
        Vector3 capOut = Vector3.Transform(Vector3.UnitZ, tip);
        float side = half == BoxScene.Birds ? -1f : 1f;
        float x = PaddleHalfWidth / 2f;
        facing = DirToRoom(capOut);
        return ToRoom(Vector3.UnitZ * FrameTop + capRight * (side * x) + capOut * PaddleTop(x));
    }

    // ---------------- UPDATE (no drawing) ----------------

    // heading: the scene the box is showing or switching to; its half is the one pushed in.
    // hovered: the half under the mouse. holding: the mouse is held down on it and the switch can move.
    // The tilt follows a spring toward its target, in small steps so a slow frame can't make it fly off.
    public void Update(float dt, BoxScene heading, BoxScene? hovered, bool holding)
    {
        Hovered = hovered;
        float target = heading == BoxScene.Birds ? -TiltDegrees : TiltDegrees;
        if (holding && hovered != null && hovered != heading) target *= 1f - HeldShare * 2f;    // starts to give

        const float MaxStep = 1f / 240f;
        int steps = Math.Max(1, (int)MathF.Ceiling(MathF.Min(dt, 0.1f) / MaxStep));
        float step = MathF.Min(dt, 0.1f) / steps;
        for (int i = 0; i < steps; i++)
        {
            tiltSpeed += (Stiffness * (target - tilt) - Damping * tiltSpeed) * step;
            tilt += tiltSpeed * step;
        }
    }

    // ---------------- DRAW (in the room pass, inside BeginMode3D) ----------------

    // lit: the half for the scene the box is on (or heading to). power: the projector's Lens level; the light follows it.
    // glowColor: the hologram color, which the lit half shines in.
    public void Draw(Backdrop backdrop, BoxScene lit, float power, Color glowColor)
    {
        UnitShapes shapes = backdrop.Shapes;
        Quaternion faceTurn = ControlDeck.FaceRot;
        Quaternion tip = TipTurn(tilt);
        Quaternion paddleTurn = Quaternion.Concatenate(tip, faceTurn);    // tipped in rocker space first, then onto the panel
        Vector3 pivot = ToRoom(Vector3.UnitZ * FrameTop);

        // Brass bezel set into the deck, the thick black frame in it, and the paddle's two halves
        backdrop.SetMaterial(RoomMaterial.Brass);
            shapes.BoxTurned(ToRoom(Vector3.UnitZ * (BezelDepth / 2f - BezelSink)), new Vector3(BezelWidth, BezelHeight, BezelDepth), Palette.MetalBrass, faceTurn);
        backdrop.SetMaterial(RoomMaterial.Bakelite);
            shapes.BoxTurned(ToRoom(Vector3.UnitZ * (FrameTop / 2f)), new Vector3(FrameWidth, FrameHeight, FrameTop), Frame, faceTurn);
        backdrop.SetMaterial(RoomMaterial.Glaze);
            UnitShapes.ModelTurned(leftHalf, pivot, paddleTurn, HalfColor(BoxScene.Birds, lit, power, glowColor));
            UnitShapes.ModelTurned(rightHalf, pivot, paddleTurn, HalfColor(BoxScene.Store, lit, power, glowColor));
        backdrop.SetMaterial(RoomMaterial.Paint);

        // The brass words on the deck either side
        DrawWord(BoxScene.Birds, WordBrass);
        DrawWord(BoxScene.Store, WordBrass);

        // Light spilling from inside: a soft pool on the frame around the lit half, a hint on the hovered half,
        // and the lit side's word glows
        HologramRenderer.BeginGlowDrawing();
            for (int i = 0; i < 2; i++)
            {
                BoxScene half = i == 0 ? BoxScene.Birds : BoxScene.Store;
                float glow = (half == lit ? power : 0f) + (half == Hovered ? 0.25f : 0f);
                if (glow <= 0f) continue;
                glow = MathF.Min(1f, glow);
                float side = i == 0 ? -1f : 1f;
                Vector3 center = new Vector3(side * PaddleHalfWidth / 2f, 0f, FrameTop + 0.003f);
                GlowQuad(center, PaddleHalfWidth + 0.12f, PaddleHeight + 0.12f, Raylib.Fade(glowColor, 0.2f * glow));
                GlowQuad(center + Vector3.UnitZ * 0.002f, PaddleHalfWidth + 0.3f, PaddleHeight + 0.26f, Raylib.Fade(glowColor, 0.07f * glow));
            }
            DrawWord(lit, Raylib.Fade(glowColor, 0.7f * power), lift: 0.004f);
        HologramRenderer.EndGlowDrawing();
    }

    // A half's color: dark smoked resin, or lit from inside in the hologram color as the box powers up.
    private static Color HalfColor(BoxScene half, BoxScene lit, float power, Color glowColor)
    {
        return half == lit ? Palette.Mix(Smoke, glowColor, LitShare * power) : Smoke;
    }

    // A flat glowing rectangle facing straight out of the panel, centered at a rocker-space point.
    private static void GlowQuad(Vector3 center, float width, float height, Color color)
    {
        Vector3 right = Vector3.UnitX * (width / 2f);
        Vector3 up = Vector3.UnitY * (height / 2f);
        Rlgl.Begin(DrawMode.Quads);
            Rlgl.Color4ub(color.R, color.G, color.B, color.A);
            Vertex(ToRoom(center - right + up));    // top left, bottom left, bottom right, top right: faces out
            Vertex(ToRoom(center - right - up));
            Vertex(ToRoom(center + right - up));
            Vertex(ToRoom(center + right + up));
        Rlgl.End();
    }

    // One word flat on the deck, left of the switch for the birds, right for the shop, facing out of the panel.
    // lift: extra distance out.
    private void DrawWord(BoxScene half, Color tint, float lift = 0f)
    {
        float side = half == BoxScene.Birds ? -1f : 1f;
        DrawLabel(half, new Vector3(side * WordGap, 0f, WordLift + lift), tint);
    }

    // One half of the label texture as a WordWidth x WordHeight quad facing out of the panel, centered at a rocker-space point.
    // Render textures are stored upside down, so the top of the quad uses v = 1.
    private void DrawLabel(BoxScene half, Vector3 center, Color tint)
    {
        Vector3 right = Vector3.UnitX * (WordWidth / 2f);
        Vector3 up = Vector3.UnitY * (WordHeight / 2f);
        float u0 = half == BoxScene.Birds ? 0f : 0.5f;
        float u1 = u0 + 0.5f;

        Rlgl.SetTexture(labels.Texture.Id);
        Rlgl.Begin(DrawMode.Quads);
            Rlgl.Color4ub(tint.R, tint.G, tint.B, tint.A);
            Vector3 normal = DirToRoom(Vector3.UnitZ);
            Rlgl.Normal3f(normal.X, normal.Y, normal.Z);
            Rlgl.TexCoord2f(u0, 1); Vertex(ToRoom(center - right + up));
            Rlgl.TexCoord2f(u0, 0); Vertex(ToRoom(center - right - up));
            Rlgl.TexCoord2f(u1, 0); Vertex(ToRoom(center + right - up));
            Rlgl.TexCoord2f(u1, 1); Vertex(ToRoom(center + right + up));
        Rlgl.End();
        Rlgl.SetTexture(0);
    }
}
