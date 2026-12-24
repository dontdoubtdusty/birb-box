using System.Numerics;
using Raylib_cs;

// The BIRB / SHOP rocker switch on the control deck's panel (ControlDeck), beside the power button.
// A chunky lit panel rocker, shaped after a 1970s amplifier's mains switch: one bent block of clear plastic that tips side to
// side, the left half for the birds, the right for the shop. The half for the scene the box is showing (or heading to) is
// pushed in, and a lamp in the hologram color shines through it (the Lamp material in room.fs, with rows of small molded
// dots); the other half sticks out, dark. Pressing the raised half switches scenes (the fog swallow in BoxMode).
// It only works while the box is fully on. It snaps over on a spring, so it overshoots a little and settles.
//
// It sits in a beveled brass bezel over a dark well; the raised end stands proud of the bezel, the pushed-in end lies just
// above it. The words BIRB and SHOP are brass lettering on the deck either side; the lit side's word glows.
// Rocker space ("local"): X to the right along the deck, Y up the panel, Z straight out of it, (0, 0, 0) on the panel
// at the middle of the switch. ControlDeck.FaceRot and FacePoint turn it into room space. The deck never moves,
// so neither does the switch.
// State (hover, tilt) changes in Update; Draw only reads it.
public class Rocker
{
    // SIZES (rocker space units)
    private const float BezelWidth = 1.46f, BezelHeight = 0.76f;
    private static readonly Vector2[] BezelProfile =    // for DeckMesh.Rim: (how far in from the outside, height above the panel)
        { new(0f, -0.02f), new(0f, 0.075f), new(0.012f, 0.095f), new(0.03f, 0.102f), new(0.075f, 0.092f), new(0.095f, 0.075f), new(0.105f, -0.02f) };
    private const float PivotHeight = 0.09f;        // the line the paddle tips around, out from the panel
    private const float PaddleHalfWidth = 0.57f, PaddleHeight = 0.5f;
    private const float PaddleBottom = -0.16f;      // the paddle's underside, below the pivot (deep enough that the raised end still reaches into the bezel)
    private const float PaddleMiddle = 0.015f;     // its top surface above the pivot: lowest in the middle...
    private const float PaddleCurve = 0.115f;      // ...rising this much more at each end, in two nearly flat slopes
    private const float PaddleBend = 0.0775f;       // how softly the slopes meet in the middle (0 is a sharp crease)
    private const float PaddleBevel = 0.03f;        // its rounded edges

    // THE WORDS either side, on the deck
    private const float WordGap = 1.34f;            // from the switch's middle to each word's middle, along the panel
    private const float WordWidth = 1.12f, WordHeight = 0.385f;
    private const float WordLift = 0.012f;          // a hair out from the panel
    internal static readonly Color WordBrass = new Color(170, 134, 78, 255);

    // FEEL: a spring that snaps the paddle over, overshoots a little and settles
    private const float TiltDegrees = 10f;          // how far each half sticks out or sinks in
    private const float Stiffness = 1600f;          // how hard the spring pulls (higher snaps faster)
    private const float Damping = 40f;              // how quickly the wobble dies (lower overshoots more)
    private const float HeldShare = 0.35f;          // holding the raised half down tips it this share of the way over

    // COLORS (room.fs: brass bezel, a dark well inside it, and the Lamp material for the paddle)
    private static readonly Color Well = new Color(6, 5, 5, 255);
    private static readonly Color Smoke = new Color(20, 18, 20, 255);           // the paddle's plastic: dark smoked resin...
    private const float SmokeTint = 0.2f;           // ...this far toward the hologram color, lit or not
    private const float LampX = 0.3f;               // the lamp inside, this far from the middle toward the pressed end

    // LABELS: one texture, BIRB in the left half, SHOP in the right; each half matches a word's shape
    private const int LabelWidth = 1024, LabelHeight = 176;
    private RenderTexture2D labels;
    private Model paddle, bezel;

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

        paddle = DeckMesh.Paddle(PaddleTop, PaddleHalfWidth, PaddleHeight / 2f, PaddleBottom, PaddleBevel, roomShader);
        bezel = DeckMesh.Rim(BezelWidth / 2f, BezelHeight / 2f, 0.035f, BezelProfile, roomShader);
        tilt = -TiltDegrees;    // the box starts on the birbs
    }

    public void Unload()
    {
        Raylib.UnloadRenderTexture(labels);
        Raylib.UnloadModel(paddle);
        Raylib.UnloadModel(bezel);
    }

    // White text centered in one half of the label texture, shrunk until it fits with a margin.
    private static void DrawLabelWord(string word, int left)
    {
        int half = LabelWidth / 2;
        int size = 120;
        while (size > 40 && (UiText.Measure(word, size) > half * 0.8f || size * 1.1f > LabelHeight * 0.9f)) size -= 2;
        int x = left + (half - UiText.Measure(word, size)) / 2;
        int y = (LabelHeight - (int)(size * 1.1f)) / 2;
        UiText.Draw(word, x, y, size, Color.White);
    }

    // The top of the paddle above the pivot, at x across it: two slopes rising from a soft bend in the middle.
    private static float PaddleTop(float x) => PaddleMiddle + PaddleCurve * (MathF.Sqrt(x * x + PaddleBend * PaddleBend) - PaddleBend) / PaddleHalfWidth;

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
        Vector3 max = new Vector3(BezelWidth / 2f, BezelHeight / 2f, PivotHeight + PaddleMiddle + PaddleCurve + 0.15f);    // reaches past the raised end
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
        return ToRoom(Vector3.UnitZ * PivotHeight + capRight * (side * x) + capOut * PaddleTop(x));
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
        Vector3 pivot = ToRoom(Vector3.UnitZ * PivotHeight);

        // The brass bezel set into the deck, and the dark well inside it
        backdrop.SetMaterial(RoomMaterial.Brass);
            UnitShapes.ModelTurned(bezel, ToRoom(Vector3.Zero), faceTurn, Palette.MetalBrass);
        backdrop.SetMaterial(RoomMaterial.Bakelite);
            shapes.BoxTurned(ToRoom(Vector3.UnitZ * 0.006f), new Vector3(BezelWidth - 0.15f, BezelHeight - 0.15f, 0.008f), Well, faceTurn);
        // One clear block in the light's color, the lamp under its pressed end
        float litSide = lit == BoxScene.Birds ? -1f : 1f;
        backdrop.SetLamp(new Vector3(litSide * LampX, 0f, 0.05f), new Vector3(glowColor.R, glowColor.G, glowColor.B) / 255f * power);
        backdrop.SetMaterial(RoomMaterial.Lamp);
            UnitShapes.ModelTurned(paddle, pivot, paddleTurn, Palette.Mix(Smoke, glowColor, SmokeTint));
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
                Vector3 center = new Vector3(side * PaddleHalfWidth / 2f, 0f, PivotHeight + 0.02f);
                GlowQuad(center, PaddleHalfWidth + 0.12f, PaddleHeight + 0.12f, Raylib.Fade(glowColor, 0.05f * glow));
                GlowQuad(center + Vector3.UnitZ * 0.002f, PaddleHalfWidth + 0.3f, PaddleHeight + 0.26f, Raylib.Fade(glowColor, 0.06f * glow));
            }
            DrawWord(lit, Raylib.Fade(glowColor, 0.7f * power), lift: 0.004f);
        HologramRenderer.EndGlowDrawing();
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
