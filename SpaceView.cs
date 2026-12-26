using System.Numerics;
using BirbEngine;
using Raylib_cs;

// The space outside the cabin window: a painted sky that all but stands still, and this start's planet (PlanetLook),
// turning in place, with its small moons. The planet's and the moons' surfaces and the band of far stars are painted
// once (planet-paint.fs, sky-paint.fs); every frame only wraps the finished pictures (planet.fs, sky.fs), so it is cheap.
// Backdrop draws it, just behind the window's frame.
public class SpaceView
{
    // One turn of the planet, by kind (gas, rock, ice, haze). Real ones take 9.9 hours (Jupiter), 24.6 hours (Mars),
    // 85 hours (Europa) and about 4 days (the cloud tops of Venus): the order is kept, squeezed so that all of them show.
    private static readonly double[] TurnSeconds = { 360.0, 720.0, 1200.0, 1200.0 };
    private const float UsualRadius = 3f;        // a bigger, closer planet takes longer, so its middle doesn't rush past
    private const float BandSlide = 0.05f;       // how far the bands of a misty or gas world slide past each other, in turns...
    private const double SlideSeconds = 90.0;    // ...over this long
    private const double MoonTurnSeconds = 900.0;
    private const float SkyPeriod = 76.8f;       // the sky repeats after this many room units; sky.fs and sky-paint.fs hold the same number
    // How long the stars take to go all the way round, at real speed (owner, 2026-12-25). The planets hang about 13 of their
    // own radii away, where an orbit round a world like Jupiter takes about 6 days: about a pixel a minute. The turning
    // planet is what moves out there.
    private const double SkyTurnSeconds = 145.0 * 3600.0;
    private const double UnitsPerRadian = 40.0;    // room units of glass that one radian of sky covers, seen from the chair
    private const float SkyStart = 6.75f;          // which stretch of the sky the window shows
    private const float GlowReach = 1.25f;       // the picture around a planet reaches this many radii, for its glow

    private static readonly PlanetColors MoonColors = PlanetLook.ColorSets[(int)PlanetKind.Rock][0];

    private Shader paint, ball, sky, skyPaint;
    private RenderTexture2D surface, moonSurface, band;
    private Texture2D blank;
    public PlanetLook Look { get; private set; } = null!;
    public string? LastTime { get; set; }    // the planet of the start before this one, from the settings file
    private readonly Dictionary<(uint Shader, string Name), int> places = new();    // where each shader keeps each value

    // Loads the shaders and paints the sky, the moons and this planet.
    public void Load(PlanetLook look)
    {
        string plain = Assets.PathTo("shaders/sky.vs");
        paint = Raylib.LoadShader(plain, Assets.PathTo("shaders/planet-paint.fs"));
        ball = Raylib.LoadShader(plain, Assets.PathTo("shaders/planet.fs"));
        sky = Raylib.LoadShader(plain, Assets.PathTo("shaders/sky.fs"));
        skyPaint = Raylib.LoadShader(plain, Assets.PathTo("shaders/sky-paint.fs"));
        Image white = Raylib.GenImageColor(1, 1, Color.White);
        blank = Raylib.LoadTextureFromImage(white);
        Raylib.UnloadImage(white);

        surface = Raylib.LoadRenderTexture(2048, 1024);
        moonSurface = Raylib.LoadRenderTexture(512, 256);
        band = Raylib.LoadRenderTexture(1536, 720);
        PaintInto(band, skyPaint);
        PaintSurface(moonSurface, PlanetKind.Rock, MoonColors, 7f);
        Show(look);
    }

    public void Unload()
    {
        foreach (Shader shader in new[] { paint, ball, sky, skyPaint }) Raylib.UnloadShader(shader);
        foreach (RenderTexture2D picture in new[] { surface, moonSurface, band }) Raylib.UnloadRenderTexture(picture);
        Raylib.UnloadTexture(blank);
    }

    // Hangs a new planet in the window, not the one from the start before.
    public void Arrive() => Show(PlanetLook.RollNew(Random.Shared, LastTime));

    // Puts this planet in the window.
    public void Show(PlanetLook look)
    {
        Look = look;
        PaintSurface(surface, look.Kind, look.Colors, look.Seed, look.HasRing);
    }

    // ---------------- PAINTED ONCE ----------------

    private void PaintSurface(RenderTexture2D target, PlanetKind kind, PlanetColors colors, float seed, bool ringed = false)
    {
        Set(paint, "kind", (int)kind);
        Set(paint, "seed", seed);
        Set(paint, "softer", ringed ? 1f : 0f);
        SetColors(paint, colors);
        PaintInto(target, paint);
    }

    // Fills a picture with what a shader paints, transparency included, and readies it for being seen small.
    private void PaintInto(RenderTexture2D target, Shader shader)
    {
        int width = target.Texture.Width, height = target.Texture.Height;
        Set(shader, "size", new Vector2(width, height));
        Raylib.BeginTextureMode(target);
        Raylib.ClearBackground(Color.Blank);
        Rlgl.DisableColorBlend();
        Raylib.BeginShaderMode(shader);
        Raylib.DrawTexturePro(blank, new Rectangle(0, 0, 1, 1), new Rectangle(0, 0, width, height), Vector2.Zero, 0f, Color.White);
        Raylib.EndShaderMode();
        Rlgl.EnableColorBlend();
        Raylib.EndTextureMode();
        Raylib.GenTextureMipmaps(ref target.Texture);
        Raylib.SetTextureFilter(target.Texture, TextureFilter.Trilinear);
        Raylib.SetTextureWrap(target.Texture, TextureWrap.Repeat);
    }

    // ---------------- EVERY FRAME ----------------

    // glass: the window's left, bottom, right and top. look: how far the camera has slid the sky, in room units.
    public void Draw(Vector4 glass, float z, Vector2 slid, double time)
    {
        Set(sky, "time", (float)(time % 3600.0));
        Set(sky, "slid", new Vector2((float)((SkyStart + time * Math.Tau / SkyTurnSeconds * UnitsPerRadian) % SkyPeriod), 0f) + slid);
        Raylib.BeginShaderMode(sky);
            Quad(band.Texture, glass, glass, z);
        Raylib.EndShaderMode();

        Raylib.BeginBlendMode(BlendMode.AlphaPremultiply);
            Set(ball, "light", Look.Light);
            Set(ball, "slide", 0f);
            foreach (var moon in Look.Moons)
                DrawBall(moonSurface.Texture, glass, z + 0.01f, moon.Center, moon.Radius, 0.2f, false, 0f, MoonColors, moon.Turned + time / MoonTurnSeconds);
            bool windy = Look.Kind is PlanetKind.Gas or PlanetKind.Haze;
            Set(ball, "slideTime", (float)(time / SlideSeconds % 1.0));
            float glow = Look.Kind switch { PlanetKind.Haze => 0.55f, PlanetKind.Gas => 0.28f, _ => 0f };
            Set(ball, "slide", windy ? BandSlide : 0f);
            DrawBall(surface.Texture, glass, z + 0.01f, Look.Center, Look.Radius, Look.Tilt, Look.HasRing, glow, Look.Colors, time / (TurnSeconds[(int)Look.Kind] * Math.Clamp(Look.Radius / UsualRadius, 0.8f, 2.5f)));
        Raylib.EndBlendMode();
    }

    private void DrawBall(Texture2D picture, Vector4 glass, float z, Vector2 center, float radius, float tilt, bool ring, float glow, PlanetColors colors, double turns)
    {
        Set(ball, "center", center);
        Set(ball, "radius", radius);
        Set(ball, "tilt", tilt);
        Set(ball, "ring", ring ? 1f : 0f);
        Set(ball, "glow", glow);
        Set(ball, "turn", (float)(turns % 1.0));
        SetColors(ball, colors);
        float reach = radius * (ring ? PlanetLook.RingReach + 0.05f : GlowReach);
        Vector4 around = new(MathF.Max(glass.X, center.X - reach), MathF.Max(glass.Y, center.Y - reach), MathF.Min(glass.Z, center.X + reach), MathF.Min(glass.W, center.Y + reach));
        if (around.X >= around.Z || around.Y >= around.W) return;
        Raylib.BeginShaderMode(ball);
            Quad(picture, around, around, z);
        Raylib.EndShaderMode();
    }

    // One upright rectangle (left, bottom, right, top), handing the shader its spot on the window in room units.
    private static void Quad(Texture2D texture, Vector4 at, Vector4 spots, float z)
    {
        Rlgl.SetTexture(texture.Id);
        Rlgl.Begin(DrawMode.Quads);
            Rlgl.Color4ub(255, 255, 255, 255);
            Rlgl.TexCoord2f(spots.X, spots.W); Rlgl.Vertex3f(at.X, at.W, z);
            Rlgl.TexCoord2f(spots.X, spots.Y); Rlgl.Vertex3f(at.X, at.Y, z);
            Rlgl.TexCoord2f(spots.Z, spots.Y); Rlgl.Vertex3f(at.Z, at.Y, z);
            Rlgl.TexCoord2f(spots.Z, spots.W); Rlgl.Vertex3f(at.Z, at.W, z);
        Rlgl.End();
        Rlgl.SetTexture(0);
    }

    private void SetColors(Shader shader, PlanetColors colors)
    {
        Set(shader, "colorA", colors.A);
        Set(shader, "colorB", colors.B);
        Set(shader, "colorC", colors.C);
        Set(shader, "colorD", colors.D);
    }

    private void Set(Shader shader, string name, int value) => Raylib.SetShaderValue(shader, Place(shader, name), value, ShaderUniformDataType.Int);
    private void Set(Shader shader, string name, float value) => Raylib.SetShaderValue(shader, Place(shader, name), value, ShaderUniformDataType.Float);
    private void Set(Shader shader, string name, Vector2 value) => Raylib.SetShaderValue(shader, Place(shader, name), value, ShaderUniformDataType.Vec2);
    private void Set(Shader shader, string name, Vector3 value) => Raylib.SetShaderValue(shader, Place(shader, name), value, ShaderUniformDataType.Vec3);

    // Where a shader keeps a value; asked of the graphics driver once.
    private int Place(Shader shader, string name)
    {
        if (!places.TryGetValue((shader.Id, name), out int place)) places[(shader.Id, name)] = place = Raylib.GetShaderLocation(shader, name);
        return place;
    }
}
