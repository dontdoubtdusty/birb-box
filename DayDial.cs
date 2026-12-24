using System.Numerics;
using Raylib_cs;

// The day dial on the control deck's right: a drum dial, a painted band that scrolls sideways behind a window of glass
// past a fixed center pointer, like the date wheel of an old odometer. The band runs night blue, dawn rose, day gold,
// dusk amber and back to night, with the sun riding on it at noon and the moon at midnight, so the time of day
// reads from position and picture, not color alone. Its colors follow today's real sunrise and sunset (WorldClock), so
// the gold stretches in summer and shrinks in winter. The window shows a stretch of the day (Span hours); the
// band goes dark with the box when it is switched off.
// It doesn't show the weather (decided Nov 9: the HUD says it, and the dial stays about the sun and moon).
// Drawn in the room pass with the deck, in face space (see ControlDeck): X across, v up the slope, out along the normal.
// The frame is two rims (DeckMesh). The rest is flat colored quads drawn back to front just above the face, each on its own
// layer so none flickers, and needs no shader or texture.
public class DayDial
{
    // WHERE AND HOW BIG (on the deck's face)
    private const float X = 2.35f;                    // across the deck, in the free space right of the rocker
    private const float Width = 2.2f, Height = 0.7f;  // the window's glass
    private const float FrameWidth = 0.15f, FrameHeight = 0.14f;    // the frame's reach past the glass, at the ends and above and below
    private const float StepInset = 0.066f;           // where the dark step starts, inside the brass
    private static readonly Vector2[] RimProfile = { new(0f, -0.02f), new(0f, 0.07f), new(0.012f, 0.092f), new(0.03f, 0.1f), new(0.06f, 0.092f), new(0.07f, 0.07f) };    // (how far in, height), for DeckMesh.Rim
    private static readonly Vector2[] StepProfile = { new(0f, 0.076f), new(0.03f, 0.074f), new(0.036f, 0.045f), new(0.066f, 0.042f), new(0.086f, 0f) };
    private static readonly Color StepBlack = new Color(26, 24, 24, 255);
    private Model rim, step;
    private const float Span = 10f;                   // hours the window shows at once

    // LAYERS (distance out of the face; later ones sit in front)
    private const float BandZ = 0.012f, TickZ = 0.016f, OrbZ = 0.02f, GlassZ = 0.041f, PointerZ = 0.025f, ShadeZ = 0.028f;

    // THE BAND
    private const int Segments = 60;                  // the band is drawn in this many strips across the window
    private const float RoseHours = 1.5f;             // how long after sunrise (and before sunset) the rose stays before it becomes gold
    private static readonly Color Night = new Color(24, 34, 88, 255);
    private static readonly Color Rose = new Color(216, 112, 132, 255);
    private static readonly Color Gold = new Color(238, 192, 92, 255);
    private static readonly Color Amber = new Color(224, 132, 60, 255);
    private const float OffLevel = 0.25f;             // how bright the band is with the box off (1 at full power)

    // SUN, MOON, TICKS, POINTER
    private const float OrbRadius = 0.15f, MoonRadius = 0.13f;
    private static readonly Color SunCore = new Color(255, 232, 140, 255);
    private static readonly Color SunHalo = new Color(255, 200, 90, 90);
    private static readonly Color MoonFace = new Color(226, 232, 246, 255);
    private const float TickEvery = 3f;               // hours between small marks along the bottom edge
    private static readonly Color Tick = new Color(20, 14, 8, 170);
    private static readonly Color Pointer = new Color(206, 62, 48, 255);
    private static readonly Color Glass = new Color(255, 255, 255, 26);

    // Draws the dial: the brass frame (room-lit), then the band, sun and moon, ticks, glass and pointer.
    // projector: the band's brightness follows its lens, so it is dim with the box off.
    public void Draw(Backdrop backdrop, WorldClock clock, Projector projector)
    {
        float level = OffLevel + (1f - OffLevel) * projector.Lens;
        DrawFrame(backdrop);

        DrawBand(clock, level);
        DrawTicks(clock.Hour);
        DrawSunAndMoon(clock, level);

        // The pointer, behind the glass
        Rect(-0.014f, -Height / 2f, 0.014f, Height / 2f, PointerZ, Pointer);
        // Lit from behind: bright in the middle, falling off into the frame's shadow at the edges
        Shade(-Width / 2f, Height / 2f, Width / 2f, Height / 2f - 0.17f, 130, 0, down: true, ShadeZ);
        Shade(-Width / 2f, -Height / 2f, Width / 2f, -Height / 2f + 0.12f, 70, 0, down: true, ShadeZ + 0.003f);
        Shade(-Width / 2f, Height / 2f, -Width / 2f + 0.35f, -Height / 2f, 75, 0, down: false, ShadeZ + 0.006f);
        Shade(Width / 2f, Height / 2f, Width / 2f - 0.35f, -Height / 2f, 75, 0, down: false, ShadeZ + 0.009f);
        // The glass: a slanted streak of reflected light
        Streak(-0.72f, 0.26f, 34);
        Streak(-0.36f, 0.07f, 22);
    }

    // ---------------- THE FRAME ----------------

    // A brass rim round the window and a dark step down inside it, so the band looks set deep behind the glass.
    public void Load(Shader roomShader)
    {
        float halfW = Width / 2f + FrameWidth, halfH = Height / 2f + FrameHeight;
        rim = DeckMesh.Rim(halfW, halfH, 0.05f, RimProfile, roomShader);
        step = DeckMesh.Rim(halfW - StepInset, halfH - StepInset, 0.03f, StepProfile, roomShader);
    }

    public void Unload()
    {
        Raylib.UnloadModel(rim);
        Raylib.UnloadModel(step);
    }

    private void DrawFrame(Backdrop backdrop)
    {
        backdrop.SetMaterial(RoomMaterial.Brass);
            UnitShapes.ModelTurned(rim, ControlDeck.FacePoint(X, 0f), ControlDeck.FaceRot, Palette.MetalBrass);
        backdrop.SetMaterial(RoomMaterial.Satin);
            UnitShapes.ModelTurned(step, ControlDeck.FacePoint(X, 0f), ControlDeck.FaceRot, StepBlack);
        backdrop.SetMaterial(RoomMaterial.Paint);
    }

    // ---------------- THE BAND ----------------

    // How far an hour of the day is from the hour on the pointer, in hours (-12 to 12): the band wraps round the day.
    private static float Offset(float hour, float now)
    {
        float d = (hour - now) % 24f;
        if (d > 12f) d -= 24f;
        if (d < -12f) d += 24f;
        return d;
    }

    // Across the window, in the dial's own units, from an offset in hours.
    private static float XOf(float offsetHours) => offsetHours / Span * Width;

    // The band's color at an hour of the day, from today's sunrise and sunset: night, then rose at sunrise, gold through
    // the day, amber at sunset, then night again. Between the marks the colors blend smoothly.
    private static Color BandColor(float hour, WorldClock clock)
    {
        float rise = clock.Sunrise, set = clock.Sunset;
        (float At, Color Color)[] keys =
        {
            (0f, Night), (clock.FirstGlow, Night), (rise, Rose), (rise + RoseHours, Gold),
            (set - RoseHours, Gold), (set, Amber), (clock.LastGlow, Night), (24f, Night),
        };
        for (int i = 1; i < keys.Length; i++)
        {
            if (hour > keys[i].At) continue;
            float span = keys[i].At - keys[i - 1].At;
            float t = span <= 0f ? 1f : MathEx.Smooth((hour - keys[i - 1].At) / span);
            return Palette.Mix(keys[i - 1].Color, keys[i].Color, t);
        }
        return Night;
    }

    private static Color Dim(Color c, float level) => new Color((int)(c.R * level), (int)(c.G * level), (int)(c.B * level), (int)c.A);

    // The band as strips across the window, each blending from the color at its left edge to the color at its right.
    private static void DrawBand(WorldClock clock, float level)
    {
        Vector3 normal = ControlDeck.FaceNormal;
        float half = Height / 2f;
        Rlgl.Begin(DrawMode.Quads);
        for (int i = 0; i < Segments; i++)
        {
            float x0 = -Width / 2f + Width * i / Segments, x1 = -Width / 2f + Width * (i + 1) / Segments;
            Color c0 = Dim(BandColor(Wrap24(clock.Hour + x0 / Width * Span), clock), level);
            Color c1 = Dim(BandColor(Wrap24(clock.Hour + x1 / Width * Span), clock), level);
            Vector3 a = Spot(x0, half, normal, BandZ), b = Spot(x0, -half, normal, BandZ);
            Vector3 c = Spot(x1, -half, normal, BandZ), d = Spot(x1, half, normal, BandZ);
            Rlgl.Color4ub(c0.R, c0.G, c0.B, 255); Rlgl.Vertex3f(a.X, a.Y, a.Z);    // top left, bottom left, bottom right, top right
            Rlgl.Color4ub(c0.R, c0.G, c0.B, 255); Rlgl.Vertex3f(b.X, b.Y, b.Z);
            Rlgl.Color4ub(c1.R, c1.G, c1.B, 255); Rlgl.Vertex3f(c.X, c.Y, c.Z);
            Rlgl.Color4ub(c1.R, c1.G, c1.B, 255); Rlgl.Vertex3f(d.X, d.Y, d.Z);
        }
        Rlgl.End();
    }

    private static float Wrap24(float hour) => ((hour % 24f) + 24f) % 24f;

    // Small dark marks along the bottom edge every few hours, to read the band by.
    private static void DrawTicks(float now)
    {
        float first = MathF.Floor((now - Span / 2f) / TickEvery) * TickEvery;
        for (float hour = first; hour <= now + Span / 2f + TickEvery; hour += TickEvery)
        {
            float x = XOf(hour - now);
            if (MathF.Abs(x) > Width / 2f) continue;
            Rect(x - 0.008f, -Height / 2f, x + 0.008f, -Height / 2f + 0.07f, TickZ, Tick);
        }
    }

    // ---------------- THE SUN AND THE MOON ----------------

    // The sun sits on the band at noon, the moon at midnight, each drawn wherever it is in the window (or not at all).
    private static void DrawSunAndMoon(WorldClock clock, float level)
    {
        float sunX = XOf(Offset(12f, clock.Hour));
        if (MathF.Abs(sunX) < Width / 2f + OrbRadius)
        {
            Disc(sunX, 0.02f, OrbRadius * 1.6f, OrbZ, Dim(SunHalo, level));
            Disc(sunX, 0.02f, OrbRadius, OrbZ + 0.002f, Dim(SunCore, level));
        }

        float moonX = XOf(Offset(0f, clock.Hour));
        if (MathF.Abs(moonX) < Width / 2f + MoonRadius)
        {
            // The moon's phase: a pale disc with a night-colored disc slid across it, more of it uncovered as the moon fills.
            // Waxing (before full) shows its right side, waning its left.
            Disc(moonX, 0f, MoonRadius, OrbZ, Dim(MoonFace, level));
            float slide = clock.MoonLit * MoonRadius * 1.9f * (clock.MoonPhase < 0.5f ? -1f : 1f);
            Disc(moonX + slide, 0f, MoonRadius, OrbZ + 0.002f, Dim(Night, level));
        }
    }

    // A dark patch fading from one edge (x0 or v0) to the opposite one.
    private static void Shade(float x0, float v0, float x1, float v1, int from, int to, bool down, float z)
    {
        Vector3 n = ControlDeck.FaceNormal;
        (float X, float V, int A)[] c = { (x0, v0, from), (x0, v1, down ? to : from), (x1, v1, to), (x1, v0, down ? from : to) };
        if ((x1 > x0) != (v1 < v0)) Array.Reverse(c);
        Rlgl.Begin(DrawMode.Quads);
        foreach (var (x, v, a) in c) { Vector3 p = Spot(x, v, n, z); Rlgl.Color4ub(6, 4, 8, (byte)a); Rlgl.Vertex3f(p.X, p.Y, p.Z); }
        Rlgl.End();
    }

    // A slanted streak of light on the glass, fading toward the bottom.
    private static void Streak(float x, float width, byte alpha)
    {
        Vector3 n = ControlDeck.FaceNormal;
        float h = Height / 2f; const float Slant = 0.3f;
        Vector3 a = Spot(x + Slant, h, n, GlassZ), b = Spot(x, -h, n, GlassZ), c = Spot(x + width, -h, n, GlassZ), d = Spot(x + width + Slant, h, n, GlassZ);
        Rlgl.Begin(DrawMode.Quads);
            Rlgl.Color4ub(255, 255, 255, alpha); Rlgl.Vertex3f(a.X, a.Y, a.Z);
            Rlgl.Color4ub(255, 255, 255, (byte)(alpha / 4)); Rlgl.Vertex3f(b.X, b.Y, b.Z); Rlgl.Vertex3f(c.X, c.Y, c.Z);
            Rlgl.Color4ub(255, 255, 255, alpha); Rlgl.Vertex3f(d.X, d.Y, d.Z);
        Rlgl.End();
    }

    // ---------------- FLAT SHAPES IN FACE SPACE ----------------

    // A point on the window's plane: x across (from the window's middle), v up, and out of the face by z.
    private static Vector3 Spot(float x, float v, Vector3 normal, float z) =>
        ControlDeck.FacePoint(X + x, v) + normal * z;

    // A flat colored rectangle between two corners (x across, v up), z out of the face, facing out.
    private static void Rect(float x0, float v0, float x1, float v1, float z, Color color)
    {
        Vector3 n = ControlDeck.FaceNormal;
        Vector3 tl = Spot(x0, v1, n, z), bl = Spot(x0, v0, n, z), br = Spot(x1, v0, n, z), tr = Spot(x1, v1, n, z);
        Rlgl.Begin(DrawMode.Quads);
            Rlgl.Color4ub(color.R, color.G, color.B, color.A);
            Rlgl.Vertex3f(tl.X, tl.Y, tl.Z);
            Rlgl.Vertex3f(bl.X, bl.Y, bl.Z);
            Rlgl.Vertex3f(br.X, br.Y, br.Z);
            Rlgl.Vertex3f(tr.X, tr.Y, tr.Z);
        Rlgl.End();
    }

    // A flat round disc, kept inside the window's glass: any part of it past the left or right edge is pressed flat
    // against the edge by clamping its points to the glass.
    private static void Disc(float x, float v, float radius, float z, Color color)
    {
        const int Sides = 20;
        Vector3 n = ControlDeck.FaceNormal;
        float left = -Width / 2f, rightEdge = Width / 2f;
        Vector3 middle = Spot(Math.Clamp(x, left, rightEdge), v, n, z);
        Rlgl.Begin(DrawMode.Triangles);
        Rlgl.Color4ub(color.R, color.G, color.B, color.A);
        for (int i = 0; i < Sides; i++)
        {
            float a0 = i * MathF.Tau / Sides, a1 = (i + 1) * MathF.Tau / Sides;
            Vector3 p0 = Spot(Math.Clamp(x + MathF.Cos(a0) * radius, left, rightEdge), v + MathF.Sin(a0) * radius, n, z);
            Vector3 p1 = Spot(Math.Clamp(x + MathF.Cos(a1) * radius, left, rightEdge), v + MathF.Sin(a1) * radius, n, z);
            Rlgl.Vertex3f(middle.X, middle.Y, middle.Z);
            Rlgl.Vertex3f(p0.X, p0.Y, p0.Z);
            Rlgl.Vertex3f(p1.X, p1.Y, p1.Z);
        }
        Rlgl.End();
    }
}
