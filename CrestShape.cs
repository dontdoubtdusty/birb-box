using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using Raylib_cs;

// The Birb Cube's mark: a crested cardinal standing in a ring that is open at the top, like the sign on a power button.
// One file, resources/crest.svg, holds the shape for every place that shows it: the brass crest on the cabin wall
// (Backdrop), the light on the power button (ControlDeck), the mug (TableProps) and the inlay on the puck (Pedestal).
// To change the mark, replace that file (tools/make_crest.py makes it from a traced drawing).
public static class CrestShape
{
    private const int TextureSize = 512;
    private const int Samples = 4;    // spots tested along each side of a pixel, for soft edges
    private static Vector2[][]? outlines;

    // The separate pieces (the ring and the bird), each one closed outline with no holes. The whole mark is 1 tall or wide,
    // centered on (0, 0), with y up.
    public static Vector2[][] Outlines => outlines ??= Read();

    // The file's one path: points in a 100 x 100 box with y down, "M" starting each piece.
    private static Vector2[][] Read()
    {
        string svg = File.ReadAllText(Assets.PathTo("crest.svg"));
        string path = Regex.Match(svg, "\\sd=\"([^\"]+)\"").Groups[1].Value;
        return path.Split('M', StringSplitOptions.RemoveEmptyEntries).Select(piece =>
        {
            float[] n = Regex.Matches(piece, @"-?\d+(\.\d+)?").Select(m => float.Parse(m.Value, CultureInfo.InvariantCulture)).ToArray();
            return Enumerable.Range(0, n.Length / 2).Select(i => new Vector2(n[i * 2] / 100f - 0.5f, 0.5f - n[i * 2 + 1] / 100f)).ToArray();
        }).ToArray();
    }

    // The mark as a square white picture on clear, for printing it flat; tint it when drawing. The caller unloads it.
    public static Texture2D MakeTexture() => MakePicture(1f, 0);

    // The same blurred into a soft glow, to add over the mark. The mark fills 1 / GlowGrow of it, so draw it that much bigger.
    public const float GlowGrow = 1.5f;
    public static Texture2D MakeGlow() => MakePicture(1f / GlowGrow, 18);

    private static Texture2D MakePicture(float share, int blur)
    {
        Image image = MakeImage(share);
        if (blur > 0) Raylib.ImageBlurGaussian(ref image, blur);
        Texture2D texture = Raylib.LoadTextureFromImage(image);
        Raylib.UnloadImage(image);
        Raylib.GenTextureMipmaps(ref texture);
        Raylib.SetTextureFilter(texture, TextureFilter.Trilinear);
        return texture;
    }

    // The mark as a white picture on clear, still in the PC's memory, filling this share of it. The caller unloads it.
    public static Image MakeImage(float share)
    {
        Image image = Raylib.GenImageColor(TextureSize, TextureSize, new Color(255, 255, 255, 0));
        int[] hits = new int[TextureSize];
        List<float> crossings = new();
        for (int y = 0; y < TextureSize; y++)
        {
            Array.Clear(hits);
            for (int s = 0; s < Samples; s++)
            {
                // Where this line crosses the outlines, left to right; every other gap between crossings is inside
                float v = (0.5f - (y + (s + 0.5f) / Samples) / TextureSize) / share;
                crossings.Clear();
                foreach (Vector2[] piece in Outlines)
                    for (int i = 0; i < piece.Length; i++)
                    {
                        Vector2 a = piece[i], b = piece[(i + 1) % piece.Length];
                        if (a.Y > v != b.Y > v) crossings.Add((a.X + (v - a.Y) / (b.Y - a.Y) * (b.X - a.X)) * share * TextureSize * Samples + 0.5f * TextureSize * Samples);
                    }
                crossings.Sort();
                for (int c = 0; c + 1 < crossings.Count; c += 2)
                    for (int x = Math.Max(0, (int)MathF.Ceiling(crossings[c] - 0.5f)); x + 0.5f < crossings[c + 1] && x < TextureSize * Samples; x++) hits[x / Samples]++;
            }
            for (int x = 0; x < TextureSize; x++)
                if (hits[x] > 0) Raylib.ImageDrawPixel(ref image, x, y, new Color(255, 255, 255, 255 * hits[x] / (Samples * Samples)));
        }
        return image;
    }

    // The mark as solid pieces standing out from a wall: size across, depth thick, the front edges beveled.
    // Drawn with Standing as its turn, it faces +Z.
    public static Model[] MakeRelief(float size, float depth, float bevel, Shader shader)
    {
        return Outlines.Select(piece => DeckMesh.Slab(piece.Select(p => p * size).ToArray(), Vector3.Zero, depth / 2f, bevel, shader, tidy: true)).ToArray();
    }

    public static readonly Quaternion Standing = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2f);    // DeckMesh.Slab is thick along x; this turns that to z
}
