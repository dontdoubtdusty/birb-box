using System.Numerics;
using Raylib_cs;

// Every natural skin tone, laid out as a wheel: from the lightest in the middle to the deepest at the rim, and round it by
// undertone (golden, olive, rosy, and in between). Fitted so all ten tones of the Monk Skin Tone scale are on it.
// Worked out in CIELAB, a way of writing colors where equal steps look equal to the eye.
public static class SkinTones
{
    private const float Lightest = 96.5f, Deepest = 10.5f;    // lightness in the middle and at the rim
    // How colorful skin is at each lightness: most in the middle tones, little at both ends
    private static readonly (float Light, float Color)[] Strength =
    {
        (10f, 3.5f), (15f, 4.5f), (21f, 8.5f), (30f, 17f), (42f, 22f), (55f, 26f), (68f, 25f), (78f, 22f), (88f, 14f), (93f, 8.5f), (97f, 5f),
    };

    // The tone at a place on the wheel: depth 0 lightest to 1 deepest, undertone 0 to 1 once round.
    public static Color At(float depth, float undertone)
    {
        (float sin, float cos) = MathF.SinCos(undertone * MathF.Tau);
        float light = Lightest + (Deepest - Lightest) * Math.Clamp(depth, 0f, 1f);
        float strength = StrengthAt(light) * (1f + 0.34f * sin);
        float hue = (66f + 23f * cos) * MathF.PI / 180f;
        return FromLab(light, strength * MathF.Cos(hue), strength * MathF.Sin(hue));
    }

    private static float StrengthAt(float light)
    {
        for (int i = 1; i < Strength.Length; i++)
            if (light <= Strength[i].Light)
                return float.Lerp(Strength[i - 1].Color, Strength[i].Color, (light - Strength[i - 1].Light) / (Strength[i].Light - Strength[i - 1].Light));
        return Strength[^1].Color;
    }

    private static Color FromLab(float light, float a, float b)
    {
        static float Undo(float f) => f > 0.20690f ? f * f * f : (f - 16f / 116f) / 7.787f;
        static byte Channel(float v) => (byte)MathF.Round(255f * Math.Clamp(v <= 0.0031308f ? v * 12.92f : 1.055f * MathF.Pow(v, 1f / 2.4f) - 0.055f, 0f, 1f));
        float fy = (light + 16f) / 116f;
        float x = 0.95047f * Undo(fy + a / 500f), y = Undo(fy), z = 1.08883f * Undo(fy - b / 200f);
        return new Color(Channel(3.24045f * x - 1.53714f * y - 0.49853f * z), Channel(-0.96927f * x + 1.87601f * y + 0.04156f * z),
                         Channel(0.05564f * x - 0.20403f * y + 1.05723f * z), (byte)255);
    }

    // ---------------- THE WHEEL ----------------

    private static Texture2D wheel;
    private const int Pixels = 320;

    // Where a tone sits on a wheel drawn here, and back again. Golden is at the top.
    public static Vector2 Spot(Vector2 center, float radius, float depth, float undertone)
    {
        float angle = undertone * MathF.Tau - MathF.PI / 2f;
        return center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * depth * radius;
    }

    public static (float Depth, float Undertone) Read(Vector2 center, float radius, Vector2 spot)
    {
        Vector2 from = spot - center;
        float round = (MathF.Atan2(from.Y, from.X) + MathF.PI / 2f) / MathF.Tau;
        return (Math.Clamp(from.Length() / radius, 0f, 1f), round - MathF.Floor(round));
    }

    // Draws the wheel, painting its picture the first time.
    public static void Draw(Vector2 center, float radius)
    {
        if (wheel.Id == 0)
        {
            Image image = Raylib.GenImageColor(Pixels, Pixels, Color.Blank);
            for (int y = 0; y < Pixels; y++)
            {
                for (int x = 0; x < Pixels; x++)
                {
                    Vector2 middle = new Vector2(Pixels / 2f), spot = new Vector2(x + 0.5f, y + 0.5f);
                    (float depth, float undertone) = Read(middle, Pixels / 2f - 1f, spot);
                    Color tone = At(depth, undertone);
                    tone.A = (byte)(255f * Math.Clamp(Pixels / 2f - Vector2.Distance(spot, middle), 0f, 1f));    // a soft edge
                    Raylib.ImageDrawPixel(ref image, x, y, tone);
                }
            }
            wheel = Raylib.LoadTextureFromImage(image);
            Raylib.SetTextureFilter(wheel, TextureFilter.Bilinear);
            Raylib.UnloadImage(image);
        }
        Raylib.DrawTexturePro(wheel, new Rectangle(0, 0, Pixels, Pixels), new Rectangle(center.X - radius, center.Y - radius, radius * 2f, radius * 2f), Vector2.Zero, 0f, Color.White);
    }

    public static void Unload()
    {
        if (wheel.Id != 0) Raylib.UnloadTexture(wheel);
        wheel = default;
    }
}
