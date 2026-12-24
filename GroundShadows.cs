using System.Numerics;
using Raylib_cs;

// The soft shadows birds, rocks and feeders cast on the ground, drawn from straight above into a texture that covers the
// patch in view. The floor reads it once per pixel (hologram.fs), so a crowded garden costs hardly more than an empty one.
// Red: the contact patch right under a thing. Green: the longer shadow on the side away from the sun or moon.
public class GroundShadows
{
    // TUNING
    public const float ContactDark = 0.68f;  // how dark the contact patches get, 0 to 1...
    public const float SunDark = 0.85f;      // ...and how much of the sun's light its shadows take
    private const float MostStretch = 2.6f;  // a low sun's shadows are at most this many times a thing's height
    private const float LiftFade = 1.4f;     // a bird this far off the ground (world units) has no contact patch left

    private const int Size = 1024, Blob = 64;    // pixels across the map, and across each soft shape stamped on it
    private const float RockReach = 1.7f;    // a rock's shape covers this many radii each way

    private RenderTexture2D map;
    private Texture2D disc, square;
    private readonly Dictionary<string, Texture2D> rocks = new();
    private Vector2 center;
    private float span;                  // world units from the middle of the map to its side
    private Vector2 away;                // which way sun shadows fall, and how long they are for each unit of height
    private float sunShare;              // 1 in the open, 0 under full cloud
    public Texture2D Texture => map.Texture;
    public float Span => span;

    public void Load()
    {
        map = Raylib.LoadRenderTexture(Size, Size);
        Raylib.SetTextureFilter(map.Texture, TextureFilter.Bilinear);
        Raylib.SetTextureWrap(map.Texture, TextureWrap.Clamp);
        disc = Make((x, y) => 1f - MathEx.Smooth(0.1f, 1f, MathF.Sqrt(x * x + y * y)));
        square = Make((x, y) =>
        {
            float dx = MathF.Max(MathF.Abs(x) - 0.45f, 0f), dy = MathF.Max(MathF.Abs(y) - 0.45f, 0f);
            return 1f - MathEx.Smooth(0f, 0.5f, MathF.Sqrt(dx * dx + dy * dy));
        });
        foreach (RockShape shape in RockShape.All) rocks[shape.Name] = MakeRock(shape);
    }

    // The rock's own outline, blurred outward.
    private static Texture2D MakeRock(RockShape shape)
    {
        float[,] stone = new float[Blob, Blob];
        for (int x = 0; x < Blob; x++) for (int y = 0; y < Blob; y++)
            stone[x, y] = shape.HeightAt(new Vector2((x + 0.5f) / Blob * 2f - 1f, (y + 0.5f) / Blob * 2f - 1f) * RockReach) > 0.04f ? 1f : 0f;
        const int R = 9;
        return Make((fx, fy) =>
        {
            int cx = (int)((fx + 1f) / 2f * Blob), cy = (int)((fy + 1f) / 2f * Blob);
            float sum = 0f, weight = 0f;
            for (int dx = -R; dx <= R; dx++) for (int dy = -R; dy <= R; dy++)
            {
                float w = MathF.Max(0f, 1f - MathF.Sqrt(dx * dx + dy * dy) / R);
                weight += w;
                int x = cx + dx, y = cy + dy;
                if (x >= 0 && y >= 0 && x < Blob && y < Blob) sum += stone[x, y] * w;
            }
            return MathF.Min(1f, sum / weight * 1.7f);
        });
    }

    // One soft shape, from how dark it is at each spot (-1 to 1 each way).
    private static Texture2D Make(Func<float, float, float> shade)
    {
        Image image = Raylib.GenImageColor(Blob, Blob, Color.Black);
        for (int x = 0; x < Blob; x++) for (int y = 0; y < Blob; y++)
        {
            byte v = (byte)(255f * Math.Clamp(shade((x + 0.5f) / Blob * 2f - 1f, (y + 0.5f) / Blob * 2f - 1f), 0f, 1f));
            Raylib.ImageDrawPixel(ref image, x, y, new Color(v, v, v, (byte)255));
        }
        Texture2D texture = Raylib.LoadTextureFromImage(image);
        Raylib.UnloadImage(image);
        Raylib.SetTextureFilter(texture, TextureFilter.Bilinear);
        Raylib.SetTextureWrap(texture, TextureWrap.Clamp);
        return texture;
    }

    // Draws this frame's map. Must run before the scene texture is begun. cloud: how overcast it is, 0 to 1.
    public void Refresh(ViewWindow view, DayLight light, float cloud)
    {
        center = view.Center;
        span = view.WorldHalfWidth * view.ShownReach + 1.5f;
        Vector2 flat = MathEx.Flat(light.Direction);
        float up = MathF.Max(light.Direction.Y, 0.05f);
        away = flat.Length() < 0.001f ? Vector2.Zero : -Vector2.Normalize(flat) * MathF.Min(flat.Length() / up, MostStretch);
        sunShare = 1f - cloud;

        Raylib.BeginTextureMode(map);
        Raylib.ClearBackground(Color.Black);
        Rlgl.SetBlendFactors(1, 0x0301, 0x8006);    // "screen": GL_ONE, GL_ONE_MINUS_SRC_COLOR, add. Overlapping shadows never add up past full
        Raylib.BeginBlendMode(BlendMode.Custom);
        foreach (Rock rock in World.Instance.GetAllEntities<Rock>()) if (view.IsShown(rock.Position, rock.Radius + 2f)) DrawRock(rock);
        foreach (Feeder feeder in World.Instance.GetAllEntities<Feeder>()) if (view.IsShown(feeder.Position, 3f)) DrawFeeder(feeder);
        foreach (Bird bird in World.Instance.GetAllEntities<Bird>()) if (view.IsShown(bird.Position, 1.5f)) DrawBird(bird);
        Raylib.EndBlendMode();
        Raylib.EndTextureMode();
    }

    private void DrawRock(Rock rock)
    {
        Stamp(rocks[rock.Shape.Name], rock.Flat, new Vector2(rock.Radius * RockReach), -rock.Turn, 0.9f, 0f);
        Cast(rock.Flat, rock.Radius * 0.95f, 0f, rock.Height * 0.8f, 0.85f);
    }

    // Sizes are the feeder model's own (FeederModel.cs): the tray's board and legs, the tube's post, dish and roof.
    private void DrawFeeder(Feeder feeder)
    {
        const float K = Feeders.WorldScale;
        Vector2 at = MathEx.Flat(feeder.Position);
        if (feeder.Style == FeederStyle.Tray)
        {
            Stamp(square, at, new Vector2(0.46f * K), 0f, 0.6f, 0f);
            for (int leg = 0; leg < 4; leg++)
                Stamp(disc, at + new Vector2(leg % 2 == 0 ? -0.28f : 0.28f, leg < 2 ? -0.28f : 0.28f) * K, new Vector2(0.085f * K), 0f, 0.8f, 0f);
            Stamp(square, at + away * 0.2f * K, new Vector2(0.42f * K), 0f, 0f, 0.8f);
        }
        else
        {
            Stamp(disc, at, new Vector2(0.17f * K), 0f, 0.9f, 0f);
            Stamp(disc, at, new Vector2(0.34f * K), 0f, 0.35f, 0f);
            Cast(at, 0.05f * K, 0f, 0.55f * K, 0.7f);
            Cast(at, 0.14f * K, 0.52f * K, 1.0f * K, 0.8f);
        }
    }

    // A bird's patch fades as it leaves the ground; its sun shadow slides away and softens.
    private void DrawBird(Bird bird)
    {
        float feet = MathF.Max(0f, bird.Position.Y - bird.GroundY - Terrain.HeightAt(bird.Position));
        Vector2 at = MathEx.Flat(bird.Position);
        float r = bird.FootprintRadius;
        Stamp(disc, at, new Vector2(r * 1.15f, r * 1.5f) * (1f + feet * 0.4f), -bird.Heading, 0.95f * (1f - MathEx.Smooth(0f, LiftFade, feet)), 0f);
        Cast(at, r * 0.95f, feet, feet + bird.GroundY * 1.9f, 0.9f / (1f + feet * 0.35f));
    }

    // The sun shadow of something this wide, reaching from low to high above the ground.
    private void Cast(Vector2 at, float radius, float low, float high, float strength)
    {
        Vector2 from = at + away * low, to = at + away * high;
        float half = Vector2.Distance(from, to) / 2f;
        float turn = MathF.Atan2(-(to - from).X, (to - from).Y);
        Stamp(disc, (from + to) / 2f, new Vector2(radius * 1.35f, radius * 1.35f + half), half < 0.001f ? 0f : turn, 0f, strength);
    }

    // half: half the size across and along, in world units. turn: radians, on the map.
    private void Stamp(Texture2D texture, Vector2 at, Vector2 half, float turn, float contact, float sun)
    {
        sun *= sunShare;
        if (contact <= 0.004f && sun <= 0.004f) return;
        float k = Size / (2f * span);
        Vector2 p = (at - center) * k + new Vector2(Size / 2f), size = half * 2f * k;
        Raylib.DrawTexturePro(texture, new Rectangle(0, 0, Blob, Blob), new Rectangle(p.X, p.Y, size.X, size.Y), size / 2f, turn * Raylib.RAD2DEG,
                              new Color((byte)(255 * contact), (byte)(255 * sun), (byte)0, (byte)255));
    }

    public void Unload()
    {
        Raylib.UnloadRenderTexture(map);
        Raylib.UnloadTexture(disc);
        Raylib.UnloadTexture(square);
        foreach (Texture2D t in rocks.Values) Raylib.UnloadTexture(t);
    }
}
