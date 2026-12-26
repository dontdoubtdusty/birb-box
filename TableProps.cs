using System.Numerics;
using Raylib_cs;
using BirbEngine;

// The things sitting on the dining table around the Birb Cube and the Gilded Granary.
// They're there to show how big the toys are, so they're kept to real sizes (1 unit is about 7.5 cm).
//
// Nothing can sit in front of the pedestals (the hologram scene is drawn over the room),
// so the mug takes the front-left corner, the books sit just behind it, the candle stands right behind the books
// (the radio sits beside the pedestal on the right; see Radio), and the rest sits along the sides and back.
// Only the steam and the candle's LED flame move; the room's light never changes.
public class TableProps
{
    private const float T = Backdrop.TableY;

    // WHERE THINGS SIT (on the tabletop)
    internal static readonly Vector3 MugSpot = new Vector3(9.2f, T, 6.6f);
    private static readonly Vector3 DrawingSpot = new Vector3(-11.8f, T, -4.8f);
    private static readonly Vector3 TabletSpot = new Vector3(-11.3f, T, -1.7f);
    private static readonly Vector3 BooksSpot = new Vector3(-11.4f, T, 2.8f);
    private static readonly Vector3 CandleSpot = new Vector3(-11.4f, T, 0.8f);    // right behind the books (their back edge is at z 1.7)

    // COLORS
    private static readonly Color MugRed = new Color(123, 23, 27, 255);    // #7B171B
    private static readonly Color MugCream = new Color(226, 206, 168, 255);    // inside the mug
    private static readonly Color Coffee = new Color(30, 16, 10, 255);
    private static readonly Color Steam = new Color(210, 215, 225, 255);
    private static readonly Color TabletBody = new Color(28, 30, 36, 255);
    private static readonly Color TabletScreen = new Color(28, 80, 96, 255);
    private static readonly Color TabletText = new Color(110, 205, 215, 255);
    private static readonly Color Pages = new Color(214, 204, 180, 255);
    private static readonly Color Paper = new Color(168, 163, 152, 255);    // unlit, so already dimmed for night
    private static readonly Color Wax = new Color(225, 215, 190, 255);
    private static readonly Color Flame = new Color(255, 210, 120, 255);

    private Model mugOutside, mugInside, mugHandle, mugCoffee, mugCoffeeSheen, mugShade, mugPrint;    // see MugMesh
    private Texture2D printPicture;

    // shader: the room's (room.fs).
    public void Load(Shader shader)
    {
        printPicture = Raylib.LoadTexture(Assets.PathTo("mug-print.png"));
        Raylib.GenTextureMipmaps(ref printPicture);
        Raylib.SetTextureFilter(printPicture, TextureFilter.Trilinear);
        Raylib.SetTextureWrap(printPicture, TextureWrap.Clamp);    // or its bottom row shows as a line along its top

        mugOutside = MugMesh.Outside(shader);
        mugInside = MugMesh.Inside(shader);
        mugHandle = MugMesh.Handle(shader);
        mugCoffee = MugMesh.Coffee(shader);
        mugCoffeeSheen = MugMesh.CoffeeSheen();
        mugShade = MugMesh.InsideShade();
        mugPrint = MugMesh.Print(printPicture);
    }

    public void Unload()
    {
        foreach (Model part in new[] { mugOutside, mugInside, mugHandle, mugCoffee, mugCoffeeSheen, mugShade, mugPrint }) Raylib.UnloadModel(part);
        Raylib.UnloadTexture(printPicture);
    }

    // The mug's solid parts in its own space, for tools/BirbCheck.
    internal (string Name, Model Part, Vector3 At)[] MugPartsForPreview() => new[]
    {
        ("outside", mugOutside, Vector3.Zero), ("handle", mugHandle, Vector3.Zero), ("inside", mugInside, Vector3.Zero), ("coffee", mugCoffee, Vector3.Zero),
    };

    // Each prop sets its material (room.fs) and leaves Paint set when done.
    public void Draw(Backdrop backdrop)
    {
        UnitShapes shapes = backdrop.Shapes;
        float time = (float)Input.GetTime();

        backdrop.SetMaterial(RoomMaterial.Glaze);
            DrawMug();
        backdrop.SetMaterial(RoomMaterial.Paint);
            DrawDrawing();
        backdrop.SetMaterial(RoomMaterial.Bakelite);
            DrawTablet(shapes);
        DrawBooks(backdrop);
        DrawCandleHolder(backdrop, time);
        backdrop.SetMaterial(RoomMaterial.Paint);

        // See-through things last, without writing depth, so they don't hide what's behind them
        Rlgl.DrawRenderBatchActive();
        Rlgl.DisableDepthMask();
            DrawSteam(time);
            DrawFlameHalo(time);
        Rlgl.DrawRenderBatchActive();
        Rlgl.EnableDepthMask();
    }

    // ---------------- MUG ----------------

    // The #7B171B diner mug, cream inside, with "I (cardinal heart) Birbs" on the front.
    internal const float MugShadowRadius = 0.42f;
    internal const float MugYaw = -20f;    // turned so the print faces the player's seat

    internal void DrawMug()
    {
        DrawMugPart(mugOutside, MugRed);
        DrawMugPart(mugHandle, MugRed);
        DrawMugPart(mugInside, MugCream);
        DrawMugPart(mugCoffee, Coffee);
        DrawMugPart(mugShade, Color.White);
        DrawMugPart(mugCoffeeSheen, Color.White);
        DrawMugPart(mugPrint, Color.White);
    }

    private static void DrawMugPart(Model part, Color color)
    {
        Raylib.DrawModelEx(part, MugSpot, Vector3.UnitY, MugYaw, Vector3.One, color);
        DrawStats.CountModel();
    }

    // Two thin wisps rising from the coffee: upright ribbons, solid along the middle and clear at both edges, that sway
    // more the higher they get, widen, and fade out. Slow gaps drift up through them so they come and go.
    private void DrawSteam(float time)
    {
        const int Wisps = 2, Steps = 28;
        const float Height = 1.7f, Strongest = 0.18f;
        Vector3 coffee = MugSpot + new Vector3(0, MugMesh.CoffeeAt + 0.03f, 0);

        Rlgl.Begin(DrawMode.Triangles);
        for (int w = 0; w < Wisps; w++)
        {
            for (int i = 0; i < Steps; i++)
            {
                (Vector3 low, float lowHalf, Color lowColor) = Wisp(w, (float)i / Steps);
                (Vector3 high, float highHalf, Color highColor) = Wisp(w, (i + 1f) / Steps);
                foreach (int side in new[] { -1, 1 })
                {
                    Vector3 lowEdge = low + Vector3.UnitX * (lowHalf * side), highEdge = high + Vector3.UnitX * (highHalf * side);
                    Color clear = Raylib.Fade(Steam, 0f);
                    // Wound to face the player on either side of the middle
                    if (side > 0) { Corner(low, lowColor); Corner(lowEdge, clear); Corner(highEdge, clear); Corner(low, lowColor); Corner(highEdge, clear); Corner(high, highColor); }
                    else { Corner(low, lowColor); Corner(highEdge, clear); Corner(lowEdge, clear); Corner(low, lowColor); Corner(high, highColor); Corner(highEdge, clear); }
                }
            }
        }
        Rlgl.End();

        // The middle of a wisp, its half width and its color at t (0 at the coffee, 1 at the top)
        (Vector3, float, Color) Wisp(int w, float t)
        {
            float sway = MathF.Sin(t * 4.2f - time * 0.7f + w * 2.4f) * 0.16f + MathF.Sin(t * 9f - time * 1.1f + w) * 0.04f;
            Vector3 middle = coffee + new Vector3((w - 0.5f) * 0.26f * (1f - 0.4f * t) + sway * t, t * Height * (1f - 0.2f * w), (w - 0.5f) * 0.12f);
            float gaps = 0.55f + 0.45f * MathF.Sin(t * 5f - time * 0.9f + w * 3f);
            float strength = Strongest * MathF.Min(t * 6f, 1f) * MathF.Pow(1f - t, 1.4f) * gaps;
            return (middle, 0.05f + 0.13f * t, Raylib.Fade(Steam, strength));
        }

        static void Corner(Vector3 p, Color c)
        {
            Rlgl.Color4ub(c.R, c.G, c.B, c.A);
            Rlgl.Vertex3f(p.X, p.Y, p.Z);
        }
    }

    // ---------------- PERSONAL CLUTTER ----------------

    // A child's crayon drawing of a bird under a sun, lying on the table.
    // The marks are listed in paper space: X across, Z down the page (toward the camera), page is 2.8 x 2.
    private void DrawDrawing()
    {
        const float Yaw = -20f;
        Vector3 c = DrawingSpot;
        FlatRect(c + new Vector3(0, 0.01f, 0), new Vector2(2.8f, 2f), Yaw, Paper);

        Color orange = new Color(200, 100, 40, 255), blue = new Color(60, 95, 190, 255);
        Color yellow = new Color(215, 185, 50, 255), green = new Color(70, 150, 65, 255);

        CrayonLoop(c, Yaw, new Vector2(0.1f, 0.15f), new Vector2(0.5f, 0.33f), orange);     // body
        CrayonLoop(c, Yaw, new Vector2(0.6f, -0.25f), new Vector2(0.2f, 0.2f), orange);     // head
        Crayon(c, Yaw, new Vector2(0.78f, -0.3f), new Vector2(1.0f, -0.22f), blue);         // beak
        Crayon(c, Yaw, new Vector2(1.0f, -0.22f), new Vector2(0.78f, -0.16f), blue);
        Crayon(c, Yaw, new Vector2(0.0f, 0.47f), new Vector2(-0.05f, 0.72f), blue);         // legs
        Crayon(c, Yaw, new Vector2(0.25f, 0.47f), new Vector2(0.3f, 0.72f), blue);
        Crayon(c, Yaw, new Vector2(-0.4f, 0.05f), new Vector2(-0.75f, -0.1f), orange);      // tail
        CrayonLoop(c, Yaw, new Vector2(-1.0f, -0.62f), new Vector2(0.2f, 0.2f), yellow);    // sun
        Crayon(c, Yaw, new Vector2(-1.3f, 0.78f), new Vector2(1.3f, 0.74f), green);         // grass
    }

    // A tablet lying at an angle, its screen showing a few lines of a bird list.
    private void DrawTablet(UnitShapes shapes)
    {
        const float Yaw = 15f;
        Vector3 c = TabletSpot;
        shapes.Box(c + new Vector3(0, 0.06f, 0), new Vector3(3.2f, 0.12f, 2.2f), TabletBody, Vector3.UnitY, Yaw);
        FlatRect(c + new Vector3(0, 0.125f, 0), new Vector2(2.9f, 1.9f), Yaw, TabletScreen);
        for (int i = 0; i < 4; i++)
        {
            float lineWidth = i % 2 == 0 ? 1.8f : 1.2f;
            Vector3 offset = Turn(new Vector3(-1.2f + lineWidth / 2f, 0, -0.6f + i * 0.4f), Yaw);
            FlatRect(c + offset + new Vector3(0, 0.13f, 0), new Vector2(lineWidth, 0.12f), Yaw, TabletText);
        }
    }

    // Two books, the top one turned a little.
    private void DrawBooks(Backdrop backdrop)
    {
        DrawBook(backdrop, BooksSpot, 0f, new Color(110, 40, 35, 255));
        DrawBook(backdrop, BooksSpot + new Vector3(0, 0.46f, 0), 12f, new Color(40, 70, 100, 255));
    }

    // A block of paper pages between two cloth covers, with the spine on the left. bottom: middle of the book's underside.
    private void DrawBook(Backdrop backdrop, Vector3 bottom, float yaw, Color cover)
    {
        UnitShapes shapes = backdrop.Shapes;
        backdrop.SetMaterial(RoomMaterial.Cloth);
            shapes.Box(bottom + new Vector3(0, 0.03f, 0), new Vector3(3f, 0.06f, 2.2f), cover, Vector3.UnitY, yaw);
            shapes.Box(bottom + new Vector3(0, 0.43f, 0), new Vector3(3f, 0.06f, 2.2f), cover, Vector3.UnitY, yaw);
            shapes.Box(bottom + new Vector3(0, 0.23f, 0) + Turn(new Vector3(-1.47f, 0, 0), yaw), new Vector3(0.06f, 0.46f, 2.2f), cover, Vector3.UnitY, yaw);
        backdrop.SetMaterial(RoomMaterial.Paint);
            shapes.Box(bottom + new Vector3(0, 0.23f, 0) + Turn(new Vector3(0.05f, 0, 0), yaw), new Vector3(2.85f, 0.34f, 2.05f), Pages, Vector3.UnitY, yaw);
    }

    // ---------------- MEDIEVAL-REVIVAL DECOR ----------------

    // A printed brass candle holder: base, stem with a knob, drip pan, a wax candle, and an LED flame.
    private const float CandleTop = 3.32f;    // height of the candle's top above the table

    private void DrawCandleHolder(Backdrop backdrop, float time)
    {
        UnitShapes shapes = backdrop.Shapes;
        Vector3 c = CandleSpot;
        backdrop.SetMaterial(RoomMaterial.Brass);
            shapes.Cylinder(c, 0.85f, 0.2f, Palette.MetalBrass);
            shapes.Cylinder(c + new Vector3(0, 0.2f, 0), 0.2f, 1.5f, Palette.MetalBrass);
            shapes.Ball(c + new Vector3(0, 0.9f, 0), new Vector3(0.32f, 0.32f, 0.32f), Palette.MetalBrass);
            shapes.Cylinder(c + new Vector3(0, 1.7f, 0), 0.7f, 0.12f, Palette.MetalBrass);
        backdrop.SetMaterial(RoomMaterial.Wax);
            shapes.Cylinder(c + new Vector3(0, 1.82f, 0), 0.32f, CandleTop - 1.82f, Wax);
        backdrop.SetMaterial(RoomMaterial.Paint);
            shapes.Box(c + new Vector3(0, CandleTop + 0.06f, 0), new Vector3(0.04f, 0.12f, 0.04f), new Color(40, 30, 25, 255));

        // The flame is unlit so it always looks bright. Its size wobbles a little, like a cheap LED candle.
        float flicker = 1f + 0.08f * MathF.Sin(time * 13f) + 0.05f * MathF.Sin(time * 7.3f);
        Vector3 flame = c + new Vector3(0, CandleTop + 0.3f, 0);
        Raylib.DrawSphereEx(flame, 0.12f * flicker, 8, 8, Flame);
        Raylib.DrawSphereEx(flame + new Vector3(0, 0.12f, 0), 0.08f * flicker, 8, 8, Flame);
    }

    private void DrawFlameHalo(float time)
    {
        float flicker = 1f + 0.08f * MathF.Sin(time * 13f);
        Vector3 flame = CandleSpot + new Vector3(0, CandleTop + 0.3f, 0);
        Raylib.BeginBlendMode(BlendMode.Additive);
            Raylib.DrawSphere(flame, 0.45f * flicker, Raylib.Fade(Flame, 0.25f));
        Raylib.EndBlendMode();
    }

    // ---------------- FLAT SHAPES ----------------

    // Turns an offset around the up axis by yaw degrees, the same way UnitShapes turns a box.
    private static Vector3 Turn(Vector3 offset, float yawDegrees)
    {
        return Vector3.Transform(offset, Matrix4x4.CreateRotationY(yawDegrees * Raylib.DEG2RAD));
    }

    // An unlit flat rectangle lying face up, turned by yaw degrees. Used for screens and paper.
    private static void FlatRect(Vector3 center, Vector2 size, float yawDegrees, Color color)
    {
        Vector3 a = center + Turn(new Vector3(-size.X / 2f, 0, -size.Y / 2f), yawDegrees);
        Vector3 b = center + Turn(new Vector3(-size.X / 2f, 0, size.Y / 2f), yawDegrees);
        Vector3 c = center + Turn(new Vector3(size.X / 2f, 0, size.Y / 2f), yawDegrees);
        Vector3 d = center + Turn(new Vector3(size.X / 2f, 0, -size.Y / 2f), yawDegrees);

        Rlgl.Begin(DrawMode.Quads);
            Rlgl.Color4ub(color.R, color.G, color.B, color.A);
            Rlgl.Vertex3f(a.X, a.Y, a.Z);
            Rlgl.Vertex3f(b.X, b.Y, b.Z);
            Rlgl.Vertex3f(c.X, c.Y, c.Z);
            Rlgl.Vertex3f(d.X, d.Y, d.Z);
        Rlgl.End();
    }

    // One crayon stroke on the drawing, from a to b in paper space.
    private static void Crayon(Vector3 paperCenter, float yaw, Vector2 a, Vector2 b, Color color)
    {
        Vector2 middle = (a + b) / 2f;
        Vector2 along = b - a;
        float angle = -MathF.Atan2(along.Y, along.X) * Raylib.RAD2DEG;    // turn the stroke to point from a to b
        Vector3 center = paperCenter + Turn(new Vector3(middle.X, 0, middle.Y), yaw) + new Vector3(0, 0.015f, 0);
        FlatRect(center, new Vector2(along.Length() + 0.05f, 0.05f), yaw + angle, color);
    }

    // A wobbly crayon oval made of short strokes.
    private static void CrayonLoop(Vector3 paperCenter, float yaw, Vector2 middle, Vector2 radii, Color color)
    {
        const int Steps = 10;
        for (int i = 0; i < Steps; i++)
        {
            float a0 = i * MathF.PI * 2f / Steps, a1 = (i + 1) * MathF.PI * 2f / Steps;
            Vector2 p0 = middle + new Vector2(MathF.Cos(a0) * radii.X, MathF.Sin(a0) * radii.Y);
            Vector2 p1 = middle + new Vector2(MathF.Cos(a1) * radii.X, MathF.Sin(a1) * radii.Y);
            Crayon(paperCenter, yaw, p0, p1, color);
        }
    }
}
